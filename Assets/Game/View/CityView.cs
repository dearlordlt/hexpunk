using System.Collections.Generic;
using Hexpunk.Core;
using UnityEngine;

namespace Hexpunk.View
{
    /// The tiles on the table: drops new ones in, rebuilds them when districts grow, shows where a card fits.
    public sealed class CityView : MonoBehaviour
    {
        sealed class Piece
        {
            public Transform Root;
            public MeshFilter Solid, Holo, Rim;
            public MeshRenderer SolidR, HoloR, RimR;
            public Tile Tile;
            public readonly byte[] Built = new byte[Edges.DistrictTypes];
            public Vector4 State;
            public float Mood = 0.6f, TargetMood = 0.6f, Power = 1f, TargetPower = 1f, Glow, TargetGlow, Drop = -1f;
        }

        public Material City, HoloMat;
        TileMesher mesher;
        readonly Dictionary<Hex, Piece> pieces = new Dictionary<Hex, Piece>();
        readonly Queue<Piece> rebuild = new Queue<Piece>();
        readonly List<MeshRenderer> sockets = new List<MeshRenderer>();
        Mesh socketGood, socketDim, socketGold;
        MaterialPropertyBlock block;
        Piece ghost;
        Card ghostCard; int ghostRot = -1; float ghostYaw, ghostTurn;
        static readonly int StateId = Shader.PropertyToID("_State"), GhostId = Shader.PropertyToID("_Ghost");

        public Bounds Extent { get; private set; }
        public System.Action<Vector3> Landed;

        public void Setup(TileMesher m, Material city, Material holo)
        {
            mesher = m; City = city; HoloMat = holo;
            block = new MaterialPropertyBlock();
            socketGood = mesher.Socket(new Color(0.15f, 1f, 0.8f));
            socketGold = mesher.Socket(new Color(1f, 0.62f, 0.08f));
            socketDim = mesher.Socket(new Color(0.10f, 0.08f, 0.2f));
        }

        Piece NewPiece(string name, Transform parent)
        {
            var p = new Piece { Root = new GameObject(name).transform };
            p.Root.SetParent(parent, false);
            (MeshFilter, MeshRenderer) Child(string n, Material mat, bool shadow)
            {
                var go = new GameObject(n);
                go.transform.SetParent(p.Root, false);
                var f = go.AddComponent<MeshFilter>();
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                return (f, r);
            }
            (p.Solid, p.SolidR) = Child("Solid", City, true);
            (p.Holo, p.HoloR) = Child("Holo", HoloMat, false);
            (p.Rim, p.RimR) = Child("Rims", City, false);
            return p;
        }

        void Push(Piece p, Vector4 ghostTint = default)
        {
            p.State.x = p.Mood; p.State.y = p.Power; p.State.w = p.Glow;
            block.SetVector(StateId, p.State);
            block.SetVector(GhostId, ghostTint);
            p.SolidR.SetPropertyBlock(block); p.HoloR.SetPropertyBlock(block); p.RimR.SetPropertyBlock(block);
        }

        static int SeedOf(Hex h) => h.Q * 31 + h.R * 57 + 1000;

        void MakeMeshes(Piece p)
        {
            System.Array.Copy(p.Tile.Level, p.Built, p.Built.Length);
            var (a, b) = mesher.Build(p.Tile.Card, p.Tile.Rot, p.Built, SeedOf(p.Tile.Pos), p.Solid.sharedMesh, p.Holo.sharedMesh);
            p.Solid.sharedMesh = a;
            if (b != null) p.Holo.sharedMesh = b;
        }

        // ------------------------------------------------------------ board

        public void Clear()
        {
            foreach (var p in pieces.Values)
            {
                Destroy(p.Solid.sharedMesh); Destroy(p.Holo.sharedMesh); Destroy(p.Rim.sharedMesh);
                Destroy(p.Root.gameObject);
            }
            pieces.Clear(); rebuild.Clear();
            Extent = new Bounds();
        }

        public void ShowAll(Game g)
        {
            Clear();
            foreach (var t in g.Board.Tiles) Add(g, t, false);
            Refresh(g);
            foreach (var p in pieces.Values) { p.Mood = p.TargetMood; p.Power = p.TargetPower; Push(p); }
        }

        public void Add(Game g, Tile t, bool drop)
        {
            var p = NewPiece("Tile " + t.Pos, transform);
            p.Tile = t;
            p.Root.localPosition = Layout.World(t.Pos);
            p.State.z = drop ? Main.Clock + 0.22f : -100f;
            p.Drop = drop ? 0f : -1f;
            if (drop) p.Root.localPosition += Vector3.up * 7f;
            MakeMeshes(p);
            p.Rim.sharedMesh = mesher.Rims(g.Board, t, p.Rim.sharedMesh);
            pieces[t.Pos] = p;
            for (int d = 0; d < 6; d++)
                if (pieces.TryGetValue(t.Pos.Neighbor(d), out var n)) n.Rim.sharedMesh = mesher.Rims(g.Board, n.Tile, n.Rim.sharedMesh);
            var b = Extent; b.Encapsulate(Layout.World(t.Pos)); Extent = b;
            Push(p);
        }

        /// Takes over moods, blackouts and building levels from the latest report.
        public void Refresh(Game g)
        {
            var r = g.Report;
            foreach (var p in pieces.Values)
            {
                float mood = r.Mood, power = 1f;
                for (int k = 0; k < Edges.DistrictTypes; k++)
                {
                    var d = r.ByTile[p.Tile.Index, k];
                    if (d == null) continue;
                    if (k == 0) mood = Mathf.Lerp(r.Mood, d.Happiness, 0.75f);
                    if (d.Dark) power = 0.04f;
                    if (p.Built[k] != p.Tile.Level[k] && !rebuild.Contains(p)) rebuild.Enqueue(p);
                }
                p.TargetMood = mood; p.TargetPower = power;
            }
        }

        public void Highlight(ICollection<Tile> tiles)
        {
            foreach (var p in pieces.Values) p.TargetGlow = tiles != null && tiles.Contains(p.Tile) ? 0.55f : 0f;
        }

        // ------------------------------------------------------------ choosing a place

        public void ShowSockets(Board board, Card card)
        {
            int n = 0;
            if (card != null)
                foreach (var h in board.Frontier)
                {
                    var fit = board.Best(card, h, out _);
                    if (n == sockets.Count)
                    {
                        var go = new GameObject("Socket");
                        go.transform.SetParent(transform, false);
                        go.AddComponent<MeshFilter>();
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = City;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        sockets.Add(mr);
                    }
                    var s = sockets[n++];
                    s.transform.localPosition = Layout.World(h) + Vector3.down * 0.35f;
                    s.GetComponent<MeshFilter>().sharedMesh = !fit.Legal ? socketDim : fit.Perfect && Game.PerfectTiles(fit.Neighbors) > 0 ? socketGold : socketGood;
                    s.gameObject.SetActive(true);
                }
            for (; n < sockets.Count; n++) sockets[n].gameObject.SetActive(false);
        }

        /// Shows the card floating over a hex; null hides it.
        public void ShowGhost(Card card, Hex at, int rot, bool legal, bool perfect)
        {
            if (card == null) { if (ghost != null) ghost.Root.gameObject.SetActive(false); ghostCard = null; return; }
            if (ghost == null) ghost = NewPiece("Ghost", transform);
            bool fresh = !ghost.Root.gameObject.activeSelf || ghostCard != card;
            if (ghostCard != card)
            {
                ghostCard = card;
                var (a, b) = mesher.Build(card, 0, new byte[Edges.DistrictTypes], 77, ghost.Solid.sharedMesh, ghost.Holo.sharedMesh);
                ghost.Solid.sharedMesh = a;
                if (b != null) ghost.Holo.sharedMesh = b;
                ghost.Rim.sharedMesh = mesher.AllRims(card, 0, ghost.Rim.sharedMesh);
                ghost.State.z = -100f;
            }
            if (ghostRot != rot)
            {
                // Always turn the short way, one step at a time feels like a dial.
                float to = rot * 60f;
                ghostTurn = ghostYaw + Mathf.DeltaAngle(ghostYaw, to);
                ghostRot = rot;
            }
            var want = Layout.World(at) + Vector3.up * (legal ? 0.55f : 1.3f);
            ghost.Root.gameObject.SetActive(true);
            if (fresh) { ghost.Root.localPosition = want; ghostYaw = ghostTurn = rot * 60f; }
            ghost.Root.localPosition = Vector3.Lerp(ghost.Root.localPosition, want, 1f - Mathf.Exp(-22f * Time.deltaTime));
            ghostYaw = Mathf.Lerp(ghostYaw, ghostTurn, 1f - Mathf.Exp(-20f * Time.deltaTime));
            ghost.Root.localRotation = Quaternion.Euler(0, ghostYaw, 0);
            ghost.Mood = 0.8f; ghost.Glow = perfect ? 0.5f : 0f;
            Push(ghost, legal ? (perfect ? new Vector4(0.9f, 0.75f, 0.2f, 0.16f) : new Vector4(0.1f, 0.9f, 0.8f, 0.12f)) : new Vector4(1f, 0.08f, 0.12f, 0.55f));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var p in pieces.Values)
            {
                if (p.Drop >= 0f)
                {
                    p.Drop += dt;
                    float t = Mathf.Clamp01(p.Drop / 0.26f);
                    var at = Layout.World(p.Tile.Pos);
                    if (t < 1f) at.y = 7f * (1f - t * t);
                    else
                    {
                        if (p.Drop - dt < 0.26f) Landed?.Invoke(at);
                        float s = p.Drop - 0.26f;
                        at.y = -0.28f * Mathf.Exp(-9f * s) * Mathf.Cos(s * 26f);
                        if (s > 0.6f) { at.y = 0f; p.Drop = -1f; }
                    }
                    p.Root.localPosition = at;
                }
                bool moving = Mathf.Abs(p.Mood - p.TargetMood) > 0.002f || Mathf.Abs(p.Power - p.TargetPower) > 0.002f || Mathf.Abs(p.Glow - p.TargetGlow) > 0.002f;
                if (!moving) continue;
                p.Mood = Mathf.MoveTowards(p.Mood, p.TargetMood, dt * 0.35f);
                p.Power = Mathf.MoveTowards(p.Power, p.TargetPower, dt * 1.5f);
                p.Glow = Mathf.MoveTowards(p.Glow, p.TargetGlow, dt * 5f);
                Push(p);
            }
            // Rebuilding is not free, so a growing district rises over a few frames.
            for (int i = 0; i < 2 && rebuild.Count > 0; i++)
            {
                var p = rebuild.Dequeue();
                if (p.Root == null) continue;
                MakeMeshes(p);
                p.State.z = Main.Clock;
                Push(p);
            }
        }
    }
}

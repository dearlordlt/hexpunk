using System.Collections.Generic;
using Hexpunk.Core;
using UnityEngine;

namespace Hexpunk.View
{
    /// Turns a card (edges, rotation, building levels) into meshes.
    public sealed class TileMesher
    {
        public const float TrackHeight = 1.85f, RoadHalf = 0.62f;
        readonly TileKit kit;
        readonly MeshSink solid = new MeshSink(), holo = new MeshSink();

        public TileMesher(TileKit kit) { this.kit = kit; }

        static Color32 Col(Color c, float smooth = 0.5f) => new Color(c.r, c.g, c.b, smooth);

        /// levels: building level per district type. Returns the solid mesh and the see-through one (or null).
        public (Mesh solid, Mesh holo) Build(Card card, int rot, byte[] levels, int seed, Mesh reuseSolid = null, Mesh reuseHolo = null)
        {
            solid.Clear(); holo.Clear();
            var rng = new System.Random(seed * 7919 + 17);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            var e = new Edge[6];
            for (int d = 0; d < 6; d++) e[d] = card.At(d, rot);
            // Ground under roads takes the colour of the district beside it.
            var ground = new Edge[6];
            for (int d = 0; d < 6; d++)
            {
                ground[d] = e[d];
                for (int k = 1; k < 6 && Edges.IsTransport(ground[d]); k++) ground[d] = e[(d + k) % 6];
            }

            Slab(ground, seed);
            Lines(e);

            if (card.Landmark != Landmark.None)
                Put("Landmark_" + card.Landmark, Vector3.zero, 0f, 1f, 0f);
            else
            {
                Districts(e, levels, rng);
                for (int d = 0; d < 6; d++) Props(e, d, rng);
            }

            var a = solid.Build("Tile", reuseSolid);
            Mesh b = null;
            if (!holo.Empty) b = holo.Build("Tile holo", reuseHolo);
            else if (reuseHolo != null) reuseHolo.Clear();
            return (a, b);

            void Put(string name, Vector3 at, float yaw, float scale, float s) => Place(kit.Get(name), at, yaw, scale, s);

            void Districts(Edge[] edges, byte[] lv, System.Random _)
            {
                var done = new bool[6];
                int same = 1;
                while (same < 6 && edges[same] == edges[0]) same++;
                if (same == 6)
                {
                    // One district fills the hex: a big centre with a ring around it.
                    int level = lv[(int)edges[0]];
                    Place(kit.Building(edges[0], level, rng.Next(9)), Vector3.zero, R(0, 360), 1.08f, R(0, 1));
                    for (int d = 0; d < 6; d++)
                        Place(kit.Building(edges[0], Mathf.Max(0, level - (d % 2)), rng.Next(9)), Layout.Dir(d) * R(2.85f, 3.0f), Facing(d, rng), R(0.8f, 0.92f), R(0, 1));
                    return;
                }
                for (int start = 0; start < 6; start++)
                {
                    if (done[start] || !Edges.IsDistrict(edges[start]) || edges[(start + 5) % 6] == edges[start]) continue;
                    int n = 0;
                    while (n < 6 && edges[(start + n) % 6] == edges[start]) { done[(start + n) % 6] = true; n++; }
                    int level = lv[(int)edges[start]], main = (n - 1) / 2;
                    for (int i = 0; i < n; i++)
                    {
                        int d = (start + i) % 6;
                        // The middle of a run gets the tallest building, its neighbours step down.
                        int l = i == main ? level : Mathf.Max(0, level - (rng.NextDouble() < 0.6 ? 1 : 0));
                        var at = Layout.Dir(d + R(-0.05f, 0.05f)) * R(2.6f, 2.85f);
                        Place(kit.Building(edges[d], l, rng.Next(9)), at, Facing(d, rng), i == main ? 1f : R(0.84f, 0.95f), R(0, 1));
                        if (edges[d] == Edge.Habitat && level == 2 && i > 0)
                        {
                            Vector3 p = Layout.Dir(d - 1) * 2.7f, q = Layout.Dir(d) * 2.7f;
                            var m = Matrix4x4.TRS((p + q) * 0.5f + Vector3.up * R(2f, 2.8f), Quaternion.LookRotation(q - p), new Vector3(1, 1, (q - p).magnitude * 0.72f));
                            Raw(kit.Get("Prop_Bridge"), m, 0.3f);
                        }
                    }
                }
            }

            void Props(Edge[] edges, int d, System.Random _)
            {
                if (edges[d] == Edge.Road)
                {
                    foreach (float s in new[] { -1f, 1f })
                    {
                        var side = Quaternion.Euler(0, 90f, 0) * Layout.Dir(d) * s;
                        Put("Prop_Lamp", Layout.Dir(d) * 3.3f + side * 0.92f, Yaw(side), 1f, R(0, 1));
                        if (rng.NextDouble() < 0.6) Put(rng.NextDouble() < 0.5 ? "Prop_Vending" : "Prop_TreeB", Layout.Dir(d) * R(1.9f, 2.5f) + side * 1.0f, Yaw(side), 0.8f, R(0, 1));
                    }
                    return;
                }
                if (edges[d] == Edge.Maglev)
                {
                    Put("Prop_Pylon", Layout.Dir(d) * 2.6f, -d * 60f, 1f, 0f);
                    foreach (float s in new[] { -1f, 1f })
                        if (rng.NextDouble() < 0.7) Put(rng.NextDouble() < 0.5 ? "Prop_Bush" : "Prop_Crates", Layout.Dir(d) * R(2f, 3.8f) + Quaternion.Euler(0, 90f, 0) * Layout.Dir(d) * s * R(0.7f, 1f), R(0, 360), 1f, R(0, 1));
                    return;
                }
                string[] pool = Pools[(int)edges[d]];
                for (int i = 0; i < 3; i++)
                {
                    float a2 = d + (i - 1) * 0.36f + R(-0.05f, 0.05f);
                    Put(pool[rng.Next(pool.Length)], Layout.Dir(a2) * R(i == 1 ? 4.0f : 3.95f, i == 1 ? 4.1f : 4.2f), R(0, 360), R(0.85f, 1.15f), R(0, 1));
                }
            }
        }

        static readonly string[][] Pools =
        {
            new[] { "Prop_Vending", "Prop_TreeB", "Prop_Lamp", "Prop_Bush" }, new[] { "Prop_Crates", "Prop_Tank", "Prop_Tank", "Prop_Lamp" },
            new[] { "Prop_Stall", "Prop_Vending", "Prop_Lamp" }, new[] { "Prop_Bush", "Prop_Crates", "Prop_Bush", "Prop_Tank" },
            new[] { "Prop_Stall", "Prop_Lamp", "Prop_Vending", "Prop_TreeB" }, new[] { "Prop_TreeA", "Prop_TreeB", "Prop_Bush", "Prop_TreeA" },
            new[] { "Prop_Antenna", "Prop_Lamp", "Prop_Bush" },
        };

        static float Yaw(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        /// Fronts look out of the tile, now and then sideways.
        static float Facing(int d, System.Random rng) => Yaw(Layout.Dir(d)) + (rng.NextDouble() < 0.3 ? 90f : 0f);

        void Place(TileKit.Entry e, Vector3 at, float yaw, float scale, float seed) =>
            Raw(e, Matrix4x4.TRS(at, Quaternion.Euler(0, yaw, 0), Vector3.one * scale), seed);

        void Raw(TileKit.Entry e, Matrix4x4 m, float seed)
        {
            if (e == null) return;
            solid.Add(e.Solid, m, seed);
            holo.Add(e.Holo, m, seed);
        }

        void Slab(Edge[] ground, int seed)
        {
            for (int d = 0; d < 6; d++)
            {
                Vector3 a = Layout.Corner(d - 1), b = Layout.Corner(d);
                int type = ground[d] == Edge.Any ? (int)Edge.Commerce : (int)ground[d];
                solid.Tri(Vector3.zero, a, b, Col(Palette.Main[(int)ground[d]]), (int)Surface.Ground + type, seed * 0.13f % 1f);
                // The side of the slab, seen where the city meets the sea.
                Vector3 low = Vector3.down * 1.4f;
                solid.Quad(b, a, a + low, b + low, new Color(0.045f, 0.045f, 0.075f, 0.6f), Surface.Solid, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                Vector3 o = Layout.Dir(d) * 0.03f, y0 = Vector3.down * 0.62f, y1 = Vector3.down * 0.7f;
                solid.Quad(b + o + y0, a + o + y0, a + o + y1, b + o + y1, Col(Palette.Main[(int)ground[d]]), Surface.Neon, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, 0.2f);
            }
        }

        // ------------------------------------------------------------ roads and maglev

        /// Point on the way from side `a` to side `b` of a hex, t from 0 to 1.
        public static Vector3 Along(int a, int b, float t)
        {
            Vector3 p = Layout.Dir(a) * Layout.Inner, q = Layout.Dir(b) * Layout.Inner;
            if (a == b) return Vector3.Lerp(p, Vector3.zero, 1f - Mathf.Abs(t * 2f - 1f));
            return Vector3.Lerp(Vector3.Lerp(p, Vector3.zero, t), Vector3.Lerp(Vector3.zero, q, t), t);
        }

        void Lines(Edge[] e)
        {
            var road = new List<int>(); var mag = new List<int>();
            for (int d = 0; d < 6; d++) { if (e[d] == Edge.Road) road.Add(d); if (e[d] == Edge.Maglev) mag.Add(d); }
            // A road that just passes is a smooth ribbon; everything else meets at a roundabout.
            bool station = road.Count > 0 && mag.Count > 0;
            if (road.Count == 2 && !station) Ribbon(road[0], road[1], RoadHalf, 0.03f, Palette.Main[(int)Edge.Road], Surface.Road);
            else if (road.Count > 0)
            {
                foreach (int d in road) Arm(d, RoadHalf, 0.03f);
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f, b = (i + 1) * Mathf.PI / 8f;
                    Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Circle, q = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * Circle, up = Vector3.up * 0.04f;
                    solid.Quad(up, q + up, p + up, up, Col(Palette.Main[(int)Edge.Road]), Surface.Road, Vector2.zero, new Vector2(0.95f, b * 2), new Vector2(0.95f, a * 2), Vector2.zero);
                }
            }
            if (mag.Count == 2) Ribbon(mag[0], mag[1], 0.36f, TrackHeight, Palette.Main[(int)Edge.Maglev], Surface.Track);
            else foreach (int d in mag) Ribbon(d, d, 0.36f, TrackHeight, Palette.Main[(int)Edge.Maglev], Surface.Track);
            if (mag.Count > 0 && (station || mag.Count != 2)) Place(kit.Get("Prop_Station"), Vector3.zero, mag[0] * -60f, 1f, 0.3f);
        }

        const float Circle = 1.2f;
        /// True where cars drive around the middle instead of across it.
        public static bool Roundabout(Card c) => c.Count(Edge.Road) != 2 || c.Count(Edge.Maglev) > 0;

        void Arm(int d, float half, float y)
        {
            Vector3 p = Layout.Dir(d) * Layout.Inner, side = Vector3.Cross(Vector3.up, Layout.Dir(d)) * half, up = Vector3.up * y, q = Layout.Dir(d) * 0.85f;
            solid.Quad(q - side + up, p - side + up, p + side + up, q + side + up, Col(Palette.Main[(int)Edge.Road]), Surface.Road,
                new Vector2(-1, 0.75f), new Vector2(-1, Layout.Inner), new Vector2(1, Layout.Inner), new Vector2(1, 0.75f));
        }

        void Ribbon(int a, int b, float half, float y, Color color, Surface kind)
        {
            // Both ends on the same side: a line that ends in the middle of the hex.
            int Steps = a == b ? 7 : 14;
            float span = a == b ? 0.5f : 1f, run = 0;
            Vector3 prev = Along(a, b, 0), up = Vector3.up * y;
            Vector3 Side(float t)
            {
                Vector3 f = Along(a, b, Mathf.Min(span, t + 0.01f)) - Along(a, b, Mathf.Max(0, t - 0.01f));
                return Vector3.Cross(Vector3.up, f.normalized) * half;
            }
            for (int i = 0; i < Steps; i++)
            {
                float t0 = span * i / Steps, t1 = span * (i + 1) / Steps;
                Vector3 next = Along(a, b, t1), s0 = Side(t0), s1 = Side(t1);
                float len = (next - prev).magnitude;
                solid.Quad(prev - s0 + up, next - s1 + up, next + s1 + up, prev + s0 + up, Col(color), kind,
                    new Vector2(-1, run), new Vector2(-1, run + len), new Vector2(1, run + len), new Vector2(1, run));
                if (kind == Surface.Track)
                {
                    // Body of the elevated track: sides and underside.
                    Vector3 low = up + Vector3.down * 0.2f;
                    Color32 dark = new Color(0.06f, 0.065f, 0.1f, 0.6f);
                    solid.Quad(prev + s0 + up, next + s1 + up, next + s1 + low, prev + s0 + low, dark, Surface.Solid, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                    solid.Quad(next - s1 + up, prev - s0 + up, prev - s0 + low, next - s1 + low, dark, Surface.Solid, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                    solid.Quad(prev - s0 + low, prev + s0 + low, next + s1 + low, next - s1 + low, Col(color), Surface.Neon, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, 0.5f);
                }
                run += len; prev = next;
            }
        }

        // ------------------------------------------------------------ borders

        /// Glowing borders on every side that is open or does not match; matched sides melt together.
        public Mesh Rims(Board board, Tile tile, Mesh reuse = null)
        {
            solid.Clear();
            for (int d = 0; d < 6; d++)
            {
                var other = board?.Get(tile.Pos.Neighbor(d));
                var mine = tile.At(d);
                if (other != null && Edges.Matches(mine, other.At((d + 3) % 6))) continue;
                Rim(d, Palette.Main[(int)mine]);
            }
            return solid.Build("Rims", reuse);
        }

        public Mesh AllRims(Card card, int rot, Mesh reuse = null)
        {
            solid.Clear();
            for (int d = 0; d < 6; d++) Rim(d, Palette.Main[(int)card.At(d, rot)]);
            return solid.Build("Rims", reuse);
        }

        /// A ring in one colour, for empty places on the board.
        public Mesh Socket(Color color)
        {
            solid.Clear();
            for (int d = 0; d < 6; d++) Rim(d, color, 0.93f, 0.05f);
            return solid.Build("Socket");
        }

        void Rim(int d, Color color, float outer = 0.985f, float width = 0.034f)
        {
            Vector3 a = Layout.Corner(d - 1), b = Layout.Corner(d), up = Vector3.up * 0.05f;
            solid.Quad(a * outer + up, b * outer + up, b * (outer - width) + up, a * (outer - width) + up, Col(color), Surface.Rim, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, 0.1f);
        }
    }
}

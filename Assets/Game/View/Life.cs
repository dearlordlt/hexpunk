using System.Collections.Generic;
using Hexpunk.Core;
using UnityEngine;

namespace Hexpunk.View
{
    /// Everything that moves: cars, maglev trains, people, sky cars, drones, police and festival balloons.
    public sealed class Life : MonoBehaviour
    {
        sealed class Batch
        {
            public TileKit.Entry Model;
            public readonly List<Matrix4x4> At = new List<Matrix4x4>();
        }

        struct Leg { public Tile Tile; public int From, To; }

        sealed class Rider
        {
            public readonly List<Leg> Path = new List<Leg>();
            public float Travelled, Speed, Age;      // in legs; every leg is about one hex long
            public int Cars, Model;
            public bool Ends;
        }

        struct Walker { public Vector3 Center; public float Radius, Phase, Speed; }
        sealed class Flyer { public Vector3 From, To; public float T, Speed, Height, Phase; }

        Material city, holo;
        readonly Batch carA = new Batch(), carB = new Batch(), sky = new Batch(), train = new Batch(), person = new Batch(), drone = new Batch(), police = new Batch(), balloon = new Batch();
        Batch[] all;
        readonly List<Rider> cars = new List<Rider>(), trains = new List<Rider>();
        readonly List<Walker> walkers = new List<Walker>();
        readonly List<Flyer> flyers = new List<Flyer>(), drones = new List<Flyer>(), cops = new List<Flyer>();
        readonly List<Vector4> balloons = new List<Vector4>();
        readonly List<Tile> roads = new List<Tile>(), rails = new List<Tile>();
        System.Random rng = new System.Random(5);
        Game game;
        RenderParams solidParams, holoParams;

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        public void Setup(TileKit kit, Material cityMat, Material holoMat)
        {
            city = new Material(cityMat) { enableInstancing = true };
            holo = new Material(holoMat) { enableInstancing = true };
            carA.Model = kit.Get("Prop_CarA"); carB.Model = kit.Get("Prop_CarB"); sky.Model = kit.Get("Prop_SkyCar"); train.Model = kit.Get("Prop_Train");
            person.Model = kit.Get("Prop_Person"); drone.Model = kit.Get("Prop_Drone"); police.Model = kit.Get("Prop_Police"); balloon.Model = kit.Get("Prop_Balloon");
            all = new[] { carA, carB, sky, train, person, drone, police, balloon };
            var world = new Bounds(Vector3.zero, Vector3.one * 2000f);
            solidParams = new RenderParams(city) { worldBounds = world, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On, receiveShadows = true };
            holoParams = new RenderParams(holo) { worldBounds = world };
        }

        public string Count() => $"cars {cars.Count} drawn {carA.At.Count + carB.At.Count}, train cars {train.At.Count}, people {person.At.Count}, sky cars {sky.At.Count}, drones {drone.At.Count}, police {police.At.Count}, balloons {balloon.At.Count}";

        public void Clear()
        {
            game = null;
            cars.Clear(); trains.Clear(); walkers.Clear(); flyers.Clear(); drones.Clear(); cops.Clear(); balloons.Clear(); roads.Clear(); rails.Clear();
        }

        /// Adjusts the crowd to the size and mood of the city.
        public void Refresh(Game g)
        {
            game = g;
            roads.Clear(); rails.Clear(); walkers.Clear();
            var r = g.Report;
            foreach (var t in g.Board.Tiles)
            {
                if (t.Card.Count(Edge.Road) > 0) roads.Add(t);
                if (t.Card.Count(Edge.Maglev) > 0) rails.Add(t);
                // Residents near home, visitors wherever there is something to do. Same seed, same places.
                int visitors = t.Card.Landmark != Landmark.None ? 12 : (int)((t.Card.Count(Edge.Fun) * 1.3f + t.Card.Count(Edge.Park) + t.Card.Count(Edge.Commerce) * 0.8f) * r.Mood);
                int n = Mathf.Min(16, Mathf.CeilToInt(t.Pop / 7f) + (r.Pop > 25 ? visitors : 0));
                var own = new System.Random(t.Index * 91 + 3);
                for (int i = 0; i < n; i++)
                    walkers.Add(new Walker
                    {
                        Center = Layout.World(t.Pos), Radius = own.NextDouble() < 0.7 ? 3.72f + (float)own.NextDouble() * 0.35f : 1.35f + (float)own.NextDouble() * 0.3f,
                        Phase = (float)own.NextDouble() * 6.28f, Speed = (0.05f + (float)own.NextDouble() * 0.06f) * (own.Next(2) == 0 ? 1 : -1),
                    });
            }
            float busy = Mathf.Clamp01(r.Pop / 900f);
            Fit(cars, roads.Count == 0 ? 0 : Mathf.Min(420, Mathf.CeilToInt(roads.Count * Mathf.Lerp(1.6f, 4.2f, busy))), () => NewRider(roads, Edge.Road, 1, R(0.17f, 0.25f)));
            Fit(trains, rails.Count == 0 ? 0 : Mathf.CeilToInt(rails.Count / 1.8f), () => NewRider(rails, Edge.Maglev, 3, R(0.5f, 0.62f)));
            Fit(flyers, Mathf.Min(70, 3 + g.Board.Tiles.Count / 4), () => NewFlyer(7.5f, 15f, 0.05f));
            Fit(drones, Mathf.Min(60, g.Board.Tiles.Count / 3), () => NewFlyer(3f, 6f, 0.1f));
            int bad = 0;
            foreach (var d in r.Districts) if (d.Type == Edge.Habitat && d.Happiness < 0.5f && d.Size > 2) bad++;
            Fit(cops, Mathf.Min(14, bad * 2 + (r.Mood < 0.5f ? 3 : 0)), () => NewFlyer(3.6f, 4.6f, 0.05f));
            int joy = r.Mood > 0.72f ? Mathf.Min(40, (int)((r.Mood - 0.7f) * 1.3f * g.Board.Tiles.Count)) : 0;
            while (balloons.Count > joy) balloons.RemoveAt(balloons.Count - 1);
            while (balloons.Count < joy) { var p = Somewhere(); balloons.Add(new Vector4(p.x, R(8f, 13f), p.z, R(0, 6.28f))); }
        }

        static void Fit<T>(List<T> list, int count, System.Func<T> make) where T : class
        {
            while (list.Count > count) list.RemoveAt(list.Count - 1);
            while (list.Count < count) { var x = make(); if (x == null) break; list.Add(x); }
        }

        Vector3 Somewhere() => Layout.World(game.Board.Tiles[rng.Next(game.Board.Tiles.Count)].Pos) + new Vector3(R(-3, 3), 0, R(-3, 3));

        Flyer NewFlyer(float low, float high, float speed)
        {
            var f = new Flyer { From = Somewhere(), To = Somewhere(), T = R(0, 1), Height = R(low, high), Phase = R(0, 6.28f), Speed = speed * R(0.8f, 1.3f) };
            return f;
        }

        // ------------------------------------------------------------ riding the network

        static List<int> Sides(Tile t, Edge kind)
        {
            var l = new List<int>();
            for (int d = 0; d < 6; d++) if (t.At(d) == kind) l.Add(d);
            return l;
        }

        /// Starts at an open end if there is one, so nothing pops up in the middle of the street.
        Rider NewRider(List<Tile> net, Edge kind, int length, float speed)
        {
            Tile tile = null; int from = -1;
            // Cars may start anywhere and fade in; trains come from the end of a line.
            bool anywhere = kind == Edge.Road;
            for (int tries = 0; tries < 24; tries++)
            {
                tile = net[rng.Next(net.Count)];
                var s = Sides(tile, kind);
                from = s[rng.Next(s.Count)];
                var n = game.Board.Get(tile.Pos.Neighbor(from));
                if (n == null || n.At((from + 3) % 6) != kind || tries > 14 || anywhere) break;
            }
            var r = new Rider { Speed = speed, Cars = length, Model = rng.Next(4), Travelled = anywhere ? R(0.05f, 0.9f) : -R(0f, 2f) };
            r.Path.Add(new Leg { Tile = tile, From = from, To = Exit(tile, from, kind) });
            return r;
        }

        int Exit(Tile t, int from, Edge kind)
        {
            var s = Sides(t, kind);
            s.Remove(from);
            return s.Count == 0 ? from : s[rng.Next(s.Count)];
        }

        /// 1 on a free road, 0 right behind another car that leaves the tile the same way.
        static float Room(List<Rider> riders, int me)
        {
            var a = riders[me];
            if (a.Travelled <= 0f) return 1f;
            int ka = Mathf.Min((int)a.Travelled, a.Path.Count - 1);
            var la = a.Path[ka];
            float ta = a.Travelled - ka, gap = 1f;
            for (int i = 0; i < riders.Count; i++)
            {
                if (i == me) continue;
                var b = riders[i];
                if (b.Travelled <= 0f) continue;
                int kb = Mathf.Min((int)b.Travelled, b.Path.Count - 1);
                var lb = b.Path[kb];
                float ahead;
                if (lb.Tile == la.Tile && (lb.To == la.To || (lb.From == la.From && ta < 0.45f))) ahead = b.Travelled - kb - ta;
                else if (lb.From == (la.To + 3) % 6 && lb.Tile.Pos.Equals(la.Tile.Pos.Neighbor(la.To))) ahead = b.Travelled - kb + 1f - ta;
                else continue;
                // Exactly level: the one with the lower number goes first, so nobody waits forever.
                if (ahead < 0f || (ahead < 0.001f && i > me)) continue;
                if (ahead < gap) gap = ahead;
            }
            return Mathf.Clamp01((gap - 0.17f) / 0.12f);
        }

        void Ride(List<Rider> riders, List<Tile> net, Edge kind, float dt)
        {
            for (int i = riders.Count - 1; i >= 0; i--)
            {
                var r = riders[i];
                r.Age += dt;
                r.Travelled += r.Speed * dt * (kind == Edge.Road ? Room(riders, i) : 1f);
                while (!r.Ends && r.Travelled >= r.Path.Count - 0.02f)
                {
                    var last = r.Path[r.Path.Count - 1];
                    var next = game.Board.Get(last.Tile.Pos.Neighbor(last.To));
                    int side = (last.To + 3) % 6;
                    if (next == null || next.At(side) != kind) r.Ends = true;
                    else r.Path.Add(new Leg { Tile = next, From = side, To = Exit(next, side, kind) });
                }
                float tail = r.Travelled - (r.Cars - 1) * 0.235f;
                if (r.Ends && tail >= r.Path.Count) { riders[i] = NewRider(net, kind, r.Cars, r.Speed); continue; }
                // Forget old legs so long trips stay cheap.
                while (tail > 2f && r.Path.Count > 3) { r.Path.RemoveAt(0); r.Travelled -= 1f; tail -= 1f; }

                for (int c = 0; c < r.Cars; c++)
                {
                    float at = r.Travelled - c * 0.235f;
                    if (at <= 0f || at >= r.Path.Count) continue;
                    int k = (int)at; float t = at - k;
                    var leg = r.Path[k];
                    Vector3 p = TileMesher.Along(leg.From, leg.To, t);
                    Vector3 f = TileMesher.Along(leg.From, leg.To, Mathf.Min(1f, t + 0.02f)) - TileMesher.Along(leg.From, leg.To, Mathf.Max(0f, t - 0.02f));
                    if (f.sqrMagnitude < 1e-6f) continue;
                    var look = Quaternion.LookRotation(f);
                    float grow = Mathf.Clamp01(at * 5f) * (r.Ends ? Mathf.Clamp01((r.Path.Count - at) * 5f) : 1f) * Mathf.Clamp01(r.Age * 1.5f);
                    if (kind == Edge.Road)
                    {
                        p += look * Vector3.right * 0.28f;
                        // Around the roundabout, not through what stands in the middle.
                        if (TileMesher.Roundabout(leg.Tile.Card) && p.sqrMagnitude < 0.55f) p = (p.sqrMagnitude < 0.01f ? look * Vector3.right : p.normalized) * 0.742f;
                        p += Vector3.up * 0.04f;
                    }
                    p += Layout.World(leg.Tile.Pos);
                    if (kind == Edge.Road)
                    {
                        (r.Model == 0 ? carB : carA).At.Add(Matrix4x4.TRS(p, look, Vector3.one * grow * 1.15f));
                    }
                    else train.At.Add(Matrix4x4.TRS(p + Vector3.up * (TileMesher.TrackHeight + 0.06f), look, new Vector3(1, 1, 1) * grow));
                }
            }
        }

        void Fly(List<Flyer> list, Batch batch, float dt, float bob, float bank)
        {
            foreach (var f in list)
            {
                f.T += dt * f.Speed * 22f / Mathf.Max(14f, (f.To - f.From).magnitude);
                if (f.T >= 1f) { f.From = f.To; f.To = Somewhere(); f.T = 0f; }
                float e = f.T * f.T * (3 - 2 * f.T);
                Vector3 side = Vector3.Cross(Vector3.up, f.To - f.From) * 0.18f * Mathf.Sin(e * Mathf.PI);
                Vector3 p = Vector3.Lerp(f.From, f.To, e) + side;
                p.y = f.Height + Mathf.Sin(Main.Clock * 1.3f + f.Phase) * bob;
                Vector3 dir = f.To - f.From + Vector3.Cross(Vector3.up, f.To - f.From) * 0.18f * Mathf.PI * Mathf.Cos(e * Mathf.PI);
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                batch.At.Add(Matrix4x4.TRS(p, Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, -bank * Mathf.Cos(e * Mathf.PI)), Vector3.one));
            }
        }

        void Update()
        {
            if (game == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f), now = Main.Clock;
            foreach (var b in all) b.At.Clear();
            if (roads.Count > 0) Ride(cars, roads, Edge.Road, dt);
            if (rails.Count > 0) Ride(trains, rails, Edge.Maglev, dt);
            Fly(flyers, sky, dt, 0.25f, 14f);
            Fly(drones, drone, dt, 0.15f, 6f);
            Fly(cops, police, dt, 0.1f, 3f);
            foreach (var w in walkers)
            {
                float a = w.Phase + now * w.Speed;
                var p = w.Center + new Vector3(Mathf.Cos(a) * w.Radius, 0.02f + Mathf.Abs(Mathf.Sin(now * 7f + w.Phase * 9f)) * 0.02f, Mathf.Sin(a) * w.Radius);
                person.At.Add(Matrix4x4.TRS(p, Quaternion.Euler(0, -a * Mathf.Rad2Deg + (w.Speed > 0 ? 0 : 180), 0), Vector3.one * 1.25f));
            }
            foreach (var b in balloons)
                balloon.At.Add(Matrix4x4.TRS(new Vector3(b.x, b.y + Mathf.Sin(now * 0.5f + b.w) * 0.6f, b.z), Quaternion.Euler(0, now * 20f, 0), Vector3.one * 0.8f));
            foreach (var b in all)
            {
                if (b.At.Count == 0) continue;
                Draw(b.Model.Solid, b.At, solidParams);
                Draw(b.Model.Holo, b.At, holoParams);
            }
        }

        static void Draw(Mesh m, List<Matrix4x4> at, RenderParams rp)
        {
            if (m == null) return;
            for (int i = 0; i < at.Count; i += 500) Graphics.RenderMeshInstanced(rp, m, 0, at, Mathf.Min(500, at.Count - i), i);
        }
    }
}

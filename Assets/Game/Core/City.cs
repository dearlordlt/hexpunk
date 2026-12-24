using System;
using System.Collections.Generic;

namespace Hexpunk.Core
{
    public enum Need { Jobs, Food, Goods, Fun, Green, Transit }

    /// Every number worth tuning in one place.
    public static class Tuning
    {
        public const float HousingPerEdge = 10f;
        public const float PeoplePerUnit = 10f;      // one supply unit serves ten people
        public static readonly float[] LevelOutput = { 1f, 1.45f, 2.1f };
        public static readonly float[] LevelHousing = { 1f, 1.5f, 2.2f };
        public static readonly int[] LevelSize = { 0, 6, 12 };
        public static readonly float[] LevelMood = { 0f, 0.6f, 0.74f };

        // Habitat, Industry, Commerce, Food, Fun, Park, Science
        public static readonly float[] JobsPerEdge = { 0f, 1.15f, 0.75f, 0.35f, 0.4f, 0f, 1.0f };
        public const float FoodPerEdge = 2.6f, FunPerEdge = 2.6f, GreenPerEdge = 2.4f, GoodsPerEdge = 2.6f, MadePerEdge = 2.8f;
        public const float FreeUnits = 1.5f;         // street vendors and odd jobs that keep a young city going

        public static readonly float[] NeedWeight = { 0.20f, 0.20f, 0.13f, 0.17f, 0.15f, 0.15f };
        public static readonly int[] RoadReach = { 6, 5, 5, 5, 3 };
        public static readonly int[] MaglevReach = { 14, 12, 12, 12, 8 };
        public const float MaxSmog = 0.6f;
        /// Mood lost when everything around the homes clashes with them.
        public const float MaxClutter = 1.0f;
        /// Big cities expect more: demand doubles at this many people.
        public const float DemandDoubles = 11000f;
        public const int LandmarkRadius = 3;
    }

    /// What technologies, events and factions change about the rules right now.
    public sealed class Modifiers
    {
        public readonly float[] Output = { 1f, 1f, 1f, 1f, 1f, 1f, 1f };
        public float Smog = 1f, Housing = 1f, Reach = 1f, Mood;
        public int MaxLevel = 1;
        /// Patch key (tile * 9 + type) of a district that is blacked out or bought up; -1 for none.
        public int DarkPatch = -1, BoughtPatch = -1;
    }

    public sealed class District
    {
        public int Id;
        public Edge Type;
        public int Size;
        /// Size counted with card power.
        public float Strength;
        public int Level;
        public bool Dark, Bought;
        public readonly List<Tile> Tiles = new List<Tile>();
        /// Transport networks this district is on: (network id, tile).
        public readonly List<(int net, Tile tile)> Stops = new List<(int, Tile)>();
        public bool OnRoad, OnMaglev;

        // Homes only.
        public float Capacity, Pop, Happiness, Smog, Clutter;
        public readonly float[] Needs = new float[6];

        // Everything else: how much of the output somebody uses.
        public float Output, Used;
        public float Usage => Output > 0.01f ? Math.Min(1f, Used / Output) : 0f;
    }

    public sealed class CityReport
    {
        public readonly List<District> Districts = new List<District>();
        public District[,] ByTile;
        public float Pop, Capacity, Mood, Science;
        public readonly float[] Needs = new float[6];
        public int Largest(Edge type)
        {
            int best = 0;
            foreach (var d in Districts) if (d.Type == type && d.Size > best) best = d.Size;
            return best;
        }
    }

    public static class City
    {
        const int Types = 9;

        sealed class Provider
        {
            public District From;
            public float Left;
            public readonly List<int> Homes = new List<int>();
        }

        /// Pure: reads the board, changes nothing.
        public static CityReport Evaluate(Board board, Modifiers mods)
        {
            var tiles = board.Tiles;
            int n = tiles.Count;
            var root = new int[n * Types];
            for (int i = 0; i < root.Length; i++) root[i] = i;
            int Find(int x) { while (root[x] != x) x = root[x] = root[root[x]]; return x; }

            foreach (var t in tiles)
                for (int d = 0; d < 3; d++)
                {
                    var o = board.Get(t.Pos.Neighbor(d));
                    if (o == null) continue;
                    Edge a = t.At(d), b = o.At(d + 3);
                    if (a == Edge.Any && b == Edge.Any)
                    {
                        Join(t, o, Edge.Road); Join(t, o, Edge.Maglev);
                    }
                    else if (a == Edge.Any || b == Edge.Any)
                    {
                        // Landmarks are interchanges: lines continue through them.
                        Edge line = a == Edge.Any ? b : a;
                        if (Edges.IsTransport(line)) Join(t, o, line);
                    }
                    else if (a == b) Join(t, o, a);
                }
            void Join(Tile a, Tile b, Edge e)
            {
                int x = Find(a.Index * Types + (int)e), y = Find(b.Index * Types + (int)e);
                if (x != y) root[Math.Max(x, y)] = Math.Min(x, y);
            }

            var report = new CityReport { ByTile = new District[n, Edges.DistrictTypes] };
            var byRoot = new Dictionary<int, District>();
            int dark = mods.DarkPatch >= 0 && mods.DarkPatch < root.Length ? Find(mods.DarkPatch) : -1;
            int bought = mods.BoughtPatch >= 0 && mods.BoughtPatch < root.Length ? Find(mods.BoughtPatch) : -1;

            foreach (var t in tiles)
            {
                int road = t.Card.Count(Edge.Road) > 0 ? Find(t.Index * Types + (int)Edge.Road) : -1;
                int mag = t.Card.Count(Edge.Maglev) > 0 ? Find(t.Index * Types + (int)Edge.Maglev) : -1;
                for (int k = 0; k < Edges.DistrictTypes; k++)
                {
                    int size = t.Card.Count((Edge)k);
                    if (size == 0) continue;
                    int r = Find(t.Index * Types + k);
                    if (!byRoot.TryGetValue(r, out var d))
                    {
                        d = new District { Id = r, Type = (Edge)k, Dark = r == dark, Bought = r == bought };
                        byRoot.Add(r, d);
                        report.Districts.Add(d);
                    }
                    d.Size += size;
                    d.Strength += size * t.Card.Power;
                    d.Tiles.Add(t);
                    d.Level = Math.Max(d.Level, t.Level[k]);
                    if (k == 0) d.Pop += t.Pop;
                    if (road >= 0) { d.OnRoad = true; d.Stops.Add((road, t)); }
                    if (mag >= 0) { d.OnMaglev = true; d.Stops.Add((mag, t)); }
                    report.ByTile[t.Index, k] = d;
                }
            }

            // Stations: whoever can get to one by road also reaches the maglev from there, and the other way round.
            foreach (var t in tiles)
            {
                if (!t.Card.Station) continue;
                int road = Find(t.Index * Types + (int)Edge.Road), mag = Find(t.Index * Types + (int)Edge.Maglev);
                foreach (var d in report.Districts)
                {
                    bool byRoad = false, byMag = false;
                    foreach (var (net, at) in d.Stops)
                    {
                        if (net == road && at.Pos.Distance(t.Pos) <= Tuning.RoadReach[0]) byRoad = true;
                        if (net == mag && at.Pos.Distance(t.Pos) <= Tuning.MaglevReach[0]) byMag = true;
                    }
                    if (byRoad && !byMag) { d.Stops.Add((mag, t)); d.OnMaglev = true; }
                    if (byMag && !byRoad) { d.Stops.Add((road, t)); d.OnRoad = true; }
                }
            }

            var homes = new List<District>();
            foreach (var d in report.Districts) if (d.Type == Edge.Habitat) homes.Add(d);
            foreach (var h in homes)
            {
                h.Capacity = h.Strength * Tuning.HousingPerEdge * Tuning.LevelHousing[h.Level] * mods.Housing;
                report.Capacity += h.Capacity;
            }

            // Which homes each district serves, per kind of reach.
            float Output(District d, float perEdge) =>
                d.Dark ? 0f : d.Strength * perEdge * Tuning.LevelOutput[d.Level] * mods.Output[(int)d.Type] * (d.Bought ? 1.8f : 1f);

            float people = 0;
            foreach (var h in homes) people += h.Pop;
            float expectations = 1f + people / Tuning.DemandDoubles;

            var goods = Goods(report, board, mods, Output);
            for (int need = 0; need < 5; need++)
            {
                var providers = new List<Provider>();
                foreach (var d in report.Districts)
                {
                    float units = 0;
                    switch ((Need)need)
                    {
                        case Need.Jobs: units = Output(d, Tuning.JobsPerEdge[(int)d.Type]); break;
                        case Need.Food: if (d.Type == Edge.Food) units = Output(d, Tuning.FoodPerEdge); break;
                        case Need.Goods: goods.TryGetValue(d, out units); break;
                        case Need.Fun: if (d.Type == Edge.Fun) units = Output(d, Tuning.FunPerEdge); break;
                        case Need.Green: if (d.Type == Edge.Park) units = Output(d, Tuning.GreenPerEdge); break;
                    }
                    if (units <= 0) continue;
                    var p = new Provider { From = d, Left = units };
                    for (int i = 0; i < homes.Count; i++)
                        if (Reaches(board, report, homes[i], d, need, mods.Reach)) p.Homes.Add(i);
                    providers.Add(p);
                    // The output people see on a district is its main product, not its jobs.
                    if (need != (int)Need.Jobs || d.Type == Edge.Industry || d.Type == Edge.Science) d.Output += units;
                }
                foreach (var t in tiles)
                {
                    float units = LandmarkUnits(t.Card.Landmark, (Need)need);
                    if (units <= 0) continue;
                    var p = new Provider { Left = units };
                    for (int i = 0; i < homes.Count; i++) if (Near(homes[i], t, Tuning.LandmarkRadius)) p.Homes.Add(i);
                    providers.Add(p);
                }
                var free = new Provider { Left = Tuning.FreeUnits };
                for (int i = 0; i < homes.Count; i++) free.Homes.Add(i);
                providers.Add(free);

                Share(homes, providers, need, expectations);
            }

            foreach (var h in homes)
            {
                float transit = (h.OnRoad ? 0.65f : 0f) + (h.OnMaglev ? 0.65f : 0f);
                bool dome = false;
                foreach (var t in tiles)
                {
                    if (t.Card.Landmark == Landmark.GrandTerminal && Near(h, t, Tuning.LandmarkRadius + 1)) transit = 1f;
                    if (t.Card.Landmark == Landmark.Biodome && Near(h, t, Tuning.LandmarkRadius)) dome = true;
                }
                h.Needs[(int)Need.Transit] = Math.Min(1f, transit);
                h.Smog = dome ? 0f : SmogAt(board, h) * mods.Smog;

                h.Clutter = ClutterAt(board, h);
                float mood = mods.Mood - h.Smog - h.Clutter;
                for (int i = 0; i < 6; i++) mood += h.Needs[i] * Tuning.NeedWeight[i];
                foreach (var d in report.Districts)
                    if (d.Bought && Reaches(board, report, h, d, 0, mods.Reach)) { mood -= 0.06f; break; }
                h.Happiness = Clamp01(mood);
                report.Pop += h.Pop;
            }

            float weight = 0;
            foreach (var h in homes)
            {
                float w = h.Pop + 1f;
                weight += w;
                report.Mood += h.Happiness * w;
                for (int i = 0; i < 6; i++) report.Needs[i] += h.Needs[i] * w;
            }
            if (weight > 0)
            {
                report.Mood /= weight;
                for (int i = 0; i < 6; i++) report.Needs[i] /= weight;
            }
            foreach (var d in report.Districts) if (d.Type == Edge.Science) report.Science += Output(d, 1f);
            foreach (var t in tiles) if (t.Card.Landmark == Landmark.OracleCore) report.Science += 8f;
            return report;
        }

        /// Shops sell what factories they can reach make; a third comes in as imports.
        static Dictionary<District, float> Goods(CityReport report, Board board, Modifiers mods, Func<District, float, float> output)
        {
            var shops = new List<District>();
            foreach (var d in report.Districts) if (d.Type == Edge.Commerce) shops.Add(d);
            var stock = new float[shops.Count];
            var room = new float[shops.Count];
            for (int i = 0; i < shops.Count; i++)
            {
                room[i] = output(shops[i], Tuning.GoodsPerEdge);
                stock[i] = room[i] * 0.34f;
            }
            foreach (var f in report.Districts)
            {
                if (f.Type != Edge.Industry) continue;
                float made = output(f, Tuning.MadePerEdge), wanted = 0;
                var reach = new List<int>();
                for (int i = 0; i < shops.Count; i++)
                    if (Reaches(board, report, shops[i], f, (int)Need.Goods, mods.Reach)) { reach.Add(i); wanted += room[i] - stock[i]; }
                if (wanted <= 0.001f) continue;
                float share = Math.Min(1f, made / wanted);
                foreach (int i in reach) stock[i] += (room[i] - stock[i]) * share;
            }
            var result = new Dictionary<District, float>();
            for (int i = 0; i < shops.Count; i++) result[shops[i]] = stock[i];
            return result;
        }

        /// Hands out supply in a few rounds, always proportionally to what homes still miss.
        static void Share(List<District> homes, List<Provider> providers, int need, float expectations)
        {
            var demand = new float[homes.Count];
            var missing = new float[homes.Count];
            for (int i = 0; i < homes.Count; i++)
                missing[i] = demand[i] = Math.Max(0.5f, Math.Max(homes[i].Pop, homes[i].Capacity * 0.3f) * expectations / Tuning.PeoplePerUnit);
            for (int round = 0; round < 3; round++)
                foreach (var p in providers)
                {
                    float wanted = 0;
                    foreach (int i in p.Homes) wanted += missing[i];
                    if (wanted <= 0.001f || p.Left <= 0.001f) continue;
                    float share = Math.Min(1f, p.Left / wanted);
                    foreach (int i in p.Homes) missing[i] -= missing[i] * share;
                    p.Left -= wanted * share;
                    if (p.From != null && (need != (int)Need.Jobs || p.From.Type == Edge.Industry || p.From.Type == Edge.Science))
                        p.From.Used += wanted * share;
                }
            for (int i = 0; i < homes.Count; i++) homes[i].Needs[need] = 1f - missing[i] / demand[i];
        }

        /// On foot when the districts touch, otherwise along a shared road or maglev line.
        public static bool Reaches(Board board, CityReport report, District a, District b, int need, float reach)
        {
            var small = a.Tiles.Count <= b.Tiles.Count ? a : b;
            var other = small == a ? b : a;
            foreach (var t in small.Tiles)
            {
                if (report.ByTile[t.Index, (int)other.Type] == other) return true;
                for (int d = 0; d < 6; d++)
                {
                    var o = board.Get(t.Pos.Neighbor(d));
                    if (o != null && report.ByTile[o.Index, (int)other.Type] == other) return true;
                }
            }
            foreach (var (net, ta) in a.Stops)
            {
                int max = (int)((net % Types == (int)Edge.Maglev ? Tuning.MaglevReach : Tuning.RoadReach)[need] * reach);
                foreach (var (other2, tb) in b.Stops)
                    if (net == other2 && ta.Pos.Distance(tb.Pos) <= max) return true;
            }
            return false;
        }

        static bool Near(District h, Tile t, int radius)
        {
            foreach (var x in h.Tiles) if (x.Pos.Distance(t.Pos) <= radius) return true;
            return false;
        }

        static float SmogAt(Board board, District h)
        {
            var seen = new HashSet<int>();
            float dirt = 0, green = 0;
            foreach (var t in h.Tiles)
            {
                Count(t);
                for (int d = 0; d < 6; d++) { var o = board.Get(t.Pos.Neighbor(d)); if (o != null) Count(o); }
            }
            void Count(Tile t)
            {
                if (!seen.Add(t.Index)) return;
                dirt += t.Card.Count(Edge.Industry) * t.Card.Power;
                green += t.Card.Count(Edge.Park);
            }
            return Clamp01((dirt - green * 0.7f) / (h.Size + 7f)) * Tuning.MaxSmog;
        }

        /// Share of the homes' borders that face a different kind of district. Parks are always welcome.
        static float ClutterAt(Board board, District h)
        {
            int borders = 0, clash = 0;
            foreach (var t in h.Tiles)
                for (int d = 0; d < 6; d++)
                {
                    if (t.At(d) != Edge.Habitat) continue;
                    var o = board.Get(t.Pos.Neighbor(d));
                    if (o == null) continue;
                    borders++;
                    var e = o.At((d + 3) % 6);
                    if (!Edges.Matches(Edge.Habitat, e) && e != Edge.Park) clash++;
                }
            return Tuning.MaxClutter * clash / (borders + 5f);     // a single bad neighbour is no disaster
        }

        static float LandmarkUnits(Landmark l, Need need)
        {
            switch (l)
            {
                case Landmark.ZaibatsuSpire: return need == Need.Jobs ? 22f : need == Need.Goods ? 14f : 0f;
                case Landmark.NightMarket: return need == Need.Fun ? 18f : need == Need.Food ? 12f : 0f;
                case Landmark.Biodome: return need == Need.Green ? 24f : 0f;
                case Landmark.OracleCore: return need == Need.Jobs ? 12f : 0f;
                case Landmark.GrandTerminal: return need == Need.Goods ? 6f : 0f;
                default: return 0f;
            }
        }

        /// One turn passes: people move in or out and districts build up or run down.
        public static void Settle(CityReport report, Modifiers mods)
        {
            foreach (var d in report.Districts)
            {
                if (d.Type == Edge.Habitat)
                {
                    float target = d.Capacity * Clamp01(0.2f + d.Happiness);
                    float pop = d.Pop + (target - d.Pop) * 0.3f;
                    foreach (var t in d.Tiles) t.Pop = pop * t.Card.Count(Edge.Habitat) / d.Size;
                    d.Pop = pop;
                }
                float quality = d.Type == Edge.Habitat ? d.Happiness : d.Dark ? 0f : 0.35f + 0.6f * (d.Type == Edge.Park || d.Type == Edge.Science ? Math.Max(0.6f, d.Usage) : d.Usage);
                int level = 0;
                for (int l = 1; l <= mods.MaxLevel && l < Tuning.LevelSize.Length; l++)
                {
                    // Buildings go up as soon as things are good and only come down when they get clearly worse.
                    float bar = Tuning.LevelMood[l] - (d.Level >= l ? 0.15f : 0f);
                    if (d.Size >= Tuning.LevelSize[l] && quality >= bar) level = l;
                }
                d.Level = level;
                foreach (var t in d.Tiles) t.Level[(int)d.Type] = (byte)level;
            }
        }

        public static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
    }
}

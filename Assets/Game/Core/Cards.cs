using System;
using System.Collections.Generic;

namespace Hexpunk.Core
{
    public enum Edge { Habitat, Industry, Commerce, Food, Fun, Park, Science, Road, Maglev, Any }

    public enum Landmark { None, ZaibatsuSpire, NightMarket, Biodome, OracleCore, GrandTerminal }

    public enum Faction { Corps, Street, Green, Synth }

    public static class Edges
    {
        public const int DistrictTypes = 7;
        public static bool IsTransport(Edge e) => e == Edge.Road || e == Edge.Maglev;
        public static bool IsDistrict(Edge e) => (int)e < DistrictTypes;

        /// Transport has to continue into the same transport; landmarks accept everything.
        public static bool Allowed(Edge a, Edge b) =>
            a == Edge.Any || b == Edge.Any || a == b || (!IsTransport(a) && !IsTransport(b));

        public static bool Matches(Edge a, Edge b) => a == b || a == Edge.Any || b == Edge.Any;
    }

    /// A tile as it sits in the hand: six edges, before rotation.
    public sealed class Card
    {
        public readonly Edge[] E;
        public readonly Landmark Landmark;
        /// Output multiplier: 1 normally, more for faction and black-market cards.
        public readonly float Power;
        public readonly Faction? Brand;
        /// Cut for one particular gap in this city.
        public readonly bool Fitted;

        public Card(Edge[] e, float power = 1f, Faction? brand = null, Landmark landmark = Landmark.None, bool fitted = false)
        {
            E = e; Power = power; Brand = brand; Landmark = landmark; Fitted = fitted;
        }

        /// Road and maglev on one tile: people change between them here.
        public bool Station => Landmark != Landmark.None || (Count(Edge.Road) > 0 && Count(Edge.Maglev) > 0);

        public Edge At(int dir, int rot) => E[(dir - rot + 12) % 6];

        public int Count(Edge t)
        {
            int n = 0;
            foreach (var e in E) if (e == t) n++;
            return n;
        }

        /// The type with most edges; it decides what stands in the middle of the tile.
        public Edge Main
        {
            get
            {
                if (Landmark != Landmark.None) return Edge.Any;
                int best = -1; Edge main = E[0];
                for (int t = 0; t < Edges.DistrictTypes; t++)
                {
                    int c = Count((Edge)t);
                    if (c > best) { best = c; main = (Edge)t; }
                }
                return main;
            }
        }
    }

    public static class CardFactory
    {
        // Habitat, Industry, Commerce, Food, Fun, Park, Science
        public static readonly float[] BaseWeights = { 3.1f, 1.15f, 1.15f, 1.15f, 1.1f, 1.25f, 0.75f };

        static readonly int[][] Splits =
        {
            new[] { 6 }, new[] { 5, 1 }, new[] { 4, 2 }, new[] { 3, 3 }, new[] { 2, 2, 2 }, new[] { 3, 2, 1 },
        };
        static readonly float[] SplitWeights = { 0.9f, 1f, 2.2f, 2.4f, 1.1f, 1.5f };

        public static Card Start() =>
            new Card(new[] { Edge.Road, Edge.Habitat, Edge.Habitat, Edge.Road, Edge.Habitat, Edge.Park });

        public static Card Draw(Rng rng, float[] weights, float power = 1f, Faction? brand = null)
        {
            float roll = rng.Value();
            if (roll < 0.30f) return Lines(rng, weights, RoadShapes[rng.Weighted(RoadOdds)], power, brand);
            if (roll < 0.375f) return Lines(rng, weights, MaglevShapes[rng.Weighted(MaglevOdds)], power, brand);
            if (roll < 0.42f) return Lines(rng, weights, StationShapes[rng.Weighted(StationOdds)], power, brand);

            var split = Splits[rng.Weighted(SplitWeights)];
            var e = new Edge[6];
            int at = 0;
            var used = new List<int>();
            foreach (int n in split)
            {
                int t = Pick(rng, weights, used);
                used.Add(t);
                for (int i = 0; i < n; i++) e[at++] = (Edge)t;
            }
            return new Card(e, power, brand);
        }

        // One letter per side: r road, m maglev, dot for a district.
        static readonly string[] RoadShapes = { "r..r..", "r.r...", "rr....", "r.r.r.", "rr.r..", "r.rr..", "rr.rr.", "r....." };
        static readonly float[] RoadOdds = { 3f, 2.6f, 1.3f, 0.9f, 0.6f, 0.6f, 0.3f, 0.7f };
        static readonly string[] MaglevShapes = { "m..m..", "m.m...", "m.....", "m.m.m." };
        static readonly float[] MaglevOdds = { 3f, 1.6f, 0.6f, 0.4f };
        // Stations: the high line meets the street.
        static readonly string[] StationShapes = { "r..m..", "r.m...", "rm....", "rm.r..", "r.mr..", "rm.rm.", "m.rm.." };
        static readonly float[] StationOdds = { 2f, 1.2f, 1f, 1.2f, 1.2f, 1f, 1f };

        static Card Lines(Rng rng, float[] weights, string shape, float power, Faction? brand)
        {
            var e = new Edge[6];
            var used = new List<int>();
            int current = Pick(rng, weights, used);
            used.Add(current);
            for (int i = 0; i < 6; i++)
            {
                if (shape[i] == '.') { e[i] = (Edge)current; continue; }
                e[i] = shape[i] == 'r' ? Edge.Road : Edge.Maglev;
                // The other side of a line is often a different district.
                if (i > 0 && used.Count < 3 && rng.Value() < 0.7f) { current = Pick(rng, weights, used); used.Add(current); }
            }
            return new Card(e, power, brand);
        }

        /// A tile cut for one empty place: its lines connect there and most districts match.
        public static Card Fitted(Rng rng, float[] weights, Board board, Hex at)
        {
            var e = new Edge[6];
            var none = new List<int>();
            bool lines = false;
            int last = -1;
            for (int d = 0; d < 6; d++)
            {
                var n = board.Get(at.Neighbor(d));
                if (n == null) { e[d] = Edge.Any; continue; }
                var facing = n.At((d + 3) % 6);
                if (Edges.IsTransport(facing)) lines = true;
                e[d] = facing == Edge.Any ? (Edge)Pick(rng, weights, none) : facing;
                if (Edges.IsDistrict(e[d])) last = (int)e[d];
            }
            // Open sides carry on with what is already there, so the tile does not look like patchwork.
            for (int d = 0; d < 6; d++)
                if (e[d] == Edge.Any) { if (last < 0 || rng.Value() < 0.35f) last = Pick(rng, weights, none); e[d] = (Edge)last; }
            // A place without lines gets one side of its own; there it is only a help, not a gift.
            if (!lines) { int d = rng.Range(6); e[d] = (Edge)Pick(rng, weights, none); }
            int turn = rng.Range(6);
            var turned = new Edge[6];
            for (int d = 0; d < 6; d++) turned[(d + turn) % 6] = e[d];
            return new Card(turned, 1f, null, Landmark.None, true);
        }

        static int Pick(Rng rng, float[] weights, List<int> used)
        {
            var w = (float[])weights.Clone();
            foreach (int u in used) w[u] = 0;
            return rng.Weighted(w);
        }

        public static Card OfLandmark(Landmark l) =>
            new Card(new[] { Edge.Any, Edge.Any, Edge.Any, Edge.Any, Edge.Any, Edge.Any }, 1f, null, l);
    }
}

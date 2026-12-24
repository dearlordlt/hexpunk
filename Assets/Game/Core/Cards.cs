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

        public Card(Edge[] e, float power = 1f, Faction? brand = null, Landmark landmark = Landmark.None)
        {
            E = e; Power = power; Brand = brand; Landmark = landmark;
        }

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
            if (roll < 0.27f) return Transport(rng, weights, Edge.Road, power, brand);
            if (roll < 0.355f) return Transport(rng, weights, Edge.Maglev, power, brand);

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

        static Card Transport(Rng rng, float[] weights, Edge kind, float power, Faction? brand)
        {
            var e = new Edge[6];
            var isLine = new bool[6];
            isLine[0] = true;
            float shape = rng.Value();
            if (kind == Edge.Maglev || shape < 0.5f) isLine[3] = true;          // straight
            else if (shape < 0.85f) isLine[2] = true;                           // bend
            else { isLine[2] = true; isLine[4] = true; }                        // junction

            var used = new List<int>();
            int current = Pick(rng, weights, used);
            used.Add(current);
            for (int i = 0; i < 6; i++)
            {
                if (isLine[i])
                {
                    e[i] = kind;
                    // The other side of the line is often a different district.
                    if (i > 0 && used.Count < 3 && rng.Value() < 0.7f) { current = Pick(rng, weights, used); used.Add(current); }
                }
                else e[i] = (Edge)current;
            }
            return new Card(e, power, brand);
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

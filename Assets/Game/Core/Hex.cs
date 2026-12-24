using System;

namespace Hexpunk.Core
{
    /// Axial hex coordinate. Direction i and i+3 are opposite.
    public readonly struct Hex : IEquatable<Hex>
    {
        public readonly int Q, R;
        public Hex(int q, int r) { Q = q; R = r; }

        static readonly int[] DQ = { 1, 0, -1, -1, 0, 1 };
        static readonly int[] DR = { 0, 1, 1, 0, -1, -1 };

        public Hex Neighbor(int dir) => new Hex(Q + DQ[dir], R + DR[dir]);

        public int Distance(Hex o)
        {
            int dq = Q - o.Q, dr = R - o.R;
            return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
        }

        public bool Equals(Hex o) => Q == o.Q && R == o.R;
        public override bool Equals(object o) => o is Hex h && Equals(h);
        public override int GetHashCode() => (Q * 73856093) ^ (R * 19349663);
        public override string ToString() => $"({Q},{R})";
    }

    /// Small deterministic generator, so a save file is just the seed and the moves.
    public sealed class Rng
    {
        ulong s;
        public Rng(ulong seed) { s = seed * 0x9E3779B97F4A7C15UL + 0x1234567DEADBEEFUL; if (s == 0) s = 1; }

        /// The exact position in the sequence, for saves.
        public ulong State { get => s; set => s = value; }

        public ulong NextULong()
        {
            s ^= s << 13; s ^= s >> 7; s ^= s << 17;
            return s * 0x2545F4914F6CDD1DUL;
        }

        public int Range(int max) => (int)((NextULong() >> 33) % (ulong)max);
        public int Range(int min, int maxExclusive) => min + Range(maxExclusive - min);
        public float Value() => (NextULong() >> 40) / (float)(1 << 24);

        public int Weighted(float[] weights)
        {
            float sum = 0;
            foreach (var w in weights) sum += w;
            float x = Value() * sum;
            for (int i = 0; i < weights.Length; i++) { x -= weights[i]; if (x < 0) return i; }
            return weights.Length - 1;
        }
    }
}

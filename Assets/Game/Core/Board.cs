using System;
using System.Collections.Generic;

namespace Hexpunk.Core
{
    public sealed class Tile
    {
        public readonly Card Card;
        public readonly Hex Pos;
        public readonly int Rot;
        public readonly int Index;
        /// People living in this tile's homes.
        public float Pop;
        /// Highest building level reached here per district type.
        public readonly byte[] Level = new byte[Edges.DistrictTypes];

        public Tile(Card card, Hex pos, int rot, int index) { Card = card; Pos = pos; Rot = rot; Index = index; }
        public Edge At(int dir) => Card.At(dir, Rot);
    }

    public enum Refusal { None, Occupied, NotTouching, RoadBlocked, MaglevBlocked }

    public struct Fit
    {
        public Refusal Refusal;
        /// Side of the hex that causes the refusal.
        public int Side;
        public int Neighbors, Matches;
        public bool Legal => Refusal == Refusal.None;
        public bool Perfect => Legal && Neighbors >= 2 && Matches == Neighbors;
    }

    public sealed class Board
    {
        public readonly Dictionary<Hex, Tile> Map = new Dictionary<Hex, Tile>();
        public readonly List<Tile> Tiles = new List<Tile>();
        /// Empty hexes that touch the city, in a stable order.
        public readonly List<Hex> Frontier = new List<Hex>();

        public Tile Get(Hex h) => Map.TryGetValue(h, out var t) ? t : null;

        public Tile Add(Card card, Hex pos, int rot)
        {
            var t = new Tile(card, pos, rot, Tiles.Count);
            Map.Add(pos, t);
            Tiles.Add(t);
            Frontier.Remove(pos);
            for (int d = 0; d < 6; d++)
            {
                var n = pos.Neighbor(d);
                if (!Map.ContainsKey(n) && !Frontier.Contains(n)) Frontier.Add(n);
            }
            return t;
        }

        /// Takes back the last tile added; only used to preview a move.
        internal void RemoveLast(Tile t, List<Hex> frontierBefore)
        {
            Map.Remove(t.Pos);
            Tiles.RemoveAt(Tiles.Count - 1);
            Frontier.Clear();
            Frontier.AddRange(frontierBefore);
        }

        public Fit Check(Card card, Hex pos, int rot)
        {
            var f = new Fit();
            if (Map.ContainsKey(pos)) { f.Refusal = Refusal.Occupied; return f; }
            for (int d = 0; d < 6; d++)
            {
                var n = Get(pos.Neighbor(d));
                if (n == null) continue;
                f.Neighbors++;
                Edge mine = card.At(d, rot), theirs = n.At((d + 3) % 6);
                if (Edges.Matches(mine, theirs)) f.Matches++;
                if (f.Refusal == Refusal.None && !Edges.Allowed(mine, theirs))
                {
                    f.Refusal = mine == Edge.Road || (theirs == Edge.Road && mine != Edge.Maglev) ? Refusal.RoadBlocked : Refusal.MaglevBlocked;
                    f.Side = d;
                }
            }
            if (f.Neighbors == 0) f.Refusal = Refusal.NotTouching;
            return f;
        }

        /// The best this card can do at a place, over all rotations.
        public Fit Best(Card card, Hex pos, out int rot)
        {
            var best = new Fit { Refusal = Refusal.Occupied };
            rot = 0;
            for (int r = 0; r < 6; r++)
            {
                var f = Check(card, pos, r);
                if (!f.Legal) continue;
                if (!best.Legal || (f.Perfect && !best.Perfect) || (f.Perfect == best.Perfect && f.Matches > best.Matches)) { best = f; rot = r; }
            }
            return best;
        }

        /// True when all six neighbours exist and match.
        public bool Enclosed(Tile t)
        {
            for (int d = 0; d < 6; d++)
            {
                var n = Get(t.Pos.Neighbor(d));
                if (n == null || !Edges.Matches(t.At(d), n.At((d + 3) % 6))) return false;
            }
            return true;
        }

        public bool AnyLegalMove(IReadOnlyList<Card> hand)
        {
            foreach (var c in hand)
                foreach (var h in Frontier)
                    for (int r = 0; r < 6; r++)
                        if (Check(c, h, r).Legal) return true;
            return false;
        }
    }
}

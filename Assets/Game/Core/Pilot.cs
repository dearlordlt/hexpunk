using System;
using System.Collections.Generic;

namespace Hexpunk.Core
{
    /// Plays by itself: behind the title screen, and to test whole games.
    public sealed class Pilot
    {
        struct Option { public Move Move; public float Fit; }
        readonly Random r;
        /// 1 plans for the people, 0 drops cards anywhere.
        readonly float skill;

        public Pilot(int seed, float skill = 1f) { r = new Random(seed); this.skill = skill; }

        public Move Next(Game g)
        {
            if (g.ContractOffer != null) return Move.Pick(MoveKind.Contract, r.Next(g.ContractOffer.Length));
            if (g.TechOffer != null) return Move.Pick(MoveKind.Tech, r.Next(g.TechOffer.Length));
            if (g.Event != null && g.Event.Kind == Happening.BlackMarket && g.Turn >= g.Event.Starts)
                return Move.Pick(MoveKind.Market, g.Stack > 6 ? 1 : 0);

            var all = new List<Option>();
            for (int s = 0; s < g.Hand.Count; s++)
                foreach (var h in g.Board.Frontier)
                    for (int rot = 0; rot < 6; rot++)
                    {
                        var f = g.Board.Check(g.Hand[s], h, rot);
                        if (f.Legal) all.Add(new Option { Move = Move.Place(s, h, rot), Fit = f.Matches * 2 - (f.Neighbors - f.Matches) * 1.2f + (f.Perfect ? 2.5f : 0f) + (float)r.NextDouble() * 0.1f });
                    }
            if (all.Count == 0) return Move.Pick(MoveKind.Recycle, 0);
            if (r.NextDouble() > skill) return all[r.Next(all.Count)].Move;

            all.Sort((a, b) => b.Fit.CompareTo(a.Fit));
            float best = float.MinValue; Move pick = all[0].Move;
            for (int i = 0; i < all.Count && i < 24; i++)
            {
                var m = all[i].Move;
                var after = g.Preview(g.Hand[m.Choice], m.Pos, m.Rot);
                float v = all[i].Fit * 0.22f + (after.Mood - g.Mood) * 100f + (after.Capacity - g.Report.Capacity) * 0.012f;
                if (v > best) { best = v; pick = m; }
            }
            return pick;
        }
    }

    /// Explains numbers in words, so the player always knows what to try next.
    public static class Advisor
    {
        static readonly Edge[][] Sources =
        {
            new[] { Edge.Industry, Edge.Science, Edge.Commerce, Edge.Food, Edge.Fun }, new[] { Edge.Food }, new[] { Edge.Commerce }, new[] { Edge.Fun }, new[] { Edge.Park },
        };

        public static string Name(Edge e)
        {
            switch (e)
            {
                case Edge.Habitat: return "Homes";
                case Edge.Industry: return "Industry";
                case Edge.Commerce: return "Shops";
                case Edge.Food: return "Farms";
                case Edge.Fun: return "Nightlife";
                case Edge.Park: return "Parks";
                case Edge.Science: return "Labs";
                case Edge.Road: return "Road";
                case Edge.Maglev: return "Maglev";
                default: return "Landmark";
            }
        }

        /// Why one need of a home district is not met, or null when it is fine.
        public static string Why(Game g, District home, Need need)
        {
            float have = home.Needs[(int)need];
            if (have >= 0.75f) return null;
            if (need == Need.Transit)
                return !home.OnRoad && !home.OnMaglev ? "No road or maglev touches these homes" : home.OnRoad ? "Only roads here; a maglev line would help" : "Only maglev here; a road would help";
            bool any = false, reach = false, dark = false;
            foreach (var d in g.Report.Districts)
            {
                if (Array.IndexOf(Sources[(int)need], d.Type) < 0) continue;
                any = true;
                if (!City.Reaches(g.Board, g.Report, home, d, (int)need, g.Mods.Reach)) continue;
                reach = true;
                dark |= d.Dark;
            }
            string what = need == Need.Jobs ? "workplaces" : Name(Sources[(int)need][0]).ToLowerInvariant();
            if (!any) return "The city has no " + what + " yet";
            if (!reach) return "No " + what + " in reach: build next door, or link by road or maglev";
            if (dark) return "The blackout hit the " + what + " they use";
            if (need == Need.Goods) return "Shops lack stock: they need industry in reach, or more shops";
            return "Too many people share the " + what + " nearby";
        }
    }
}

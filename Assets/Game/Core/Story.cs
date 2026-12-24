using System;
using System.Collections.Generic;

namespace Hexpunk.Core
{
    // ------------------------------------------------------------------ contracts

    public enum Goal { District, People, Need, Perfects, Linked }

    public sealed class Contract
    {
        public Faction Faction;
        public Goal Goal;
        public Edge Type;
        public Need Need;
        public int Target, Cards, Expires, Baseline;

        public int Progress(Game g)
        {
            var r = g.Report;
            switch (Goal)
            {
                case Goal.District: return r.Largest(Type);
                case Goal.People: return (int)r.Pop;
                case Goal.Need: return (int)(r.Needs[(int)Need] * 100f + 0.5f);
                case Goal.Perfects: return g.Perfects - Baseline;
                default:
                    int n = 0;
                    foreach (var d in r.Districts) if (d.Type == Edge.Habitat && d.OnMaglev) n++;
                    return n;
            }
        }
    }

    public static class Factions
    {
        public const int Count = 4;
        public const int PackFavor = 2, LandmarkFavor = 4;

        static readonly Edge[][] Likes =
        {
            new[] { Edge.Commerce, Edge.Industry }, new[] { Edge.Fun, Edge.Habitat },
            new[] { Edge.Park, Edge.Food }, new[] { Edge.Science, Edge.Commerce },
        };
        static readonly Need[][] Cares =
        {
            new[] { Need.Goods, Need.Jobs }, new[] { Need.Fun, Need.Food },
            new[] { Need.Green, Need.Food }, new[] { Need.Transit, Need.Jobs },
        };
        public static readonly Landmark[] Landmarks = { Landmark.ZaibatsuSpire, Landmark.NightMarket, Landmark.Biodome, Landmark.OracleCore };

        public static float[] Weights(Faction f)
        {
            var w = (float[])CardFactory.BaseWeights.Clone();
            foreach (var e in Likes[(int)f]) w[(int)e] *= 3.5f;
            return w;
        }

        public static Contract Offer(Game g, Rng rng, Faction f)
        {
            var c = new Contract { Faction = f, Expires = g.Turn + 40 };
            var r = g.Report;
            float roll = rng.Value();
            if (roll < 0.5f)
            {
                c.Goal = Goal.District;
                c.Type = Likes[(int)f][rng.Range(2)];
                c.Target = r.Largest(c.Type) + rng.Range(4, 8);
                c.Cards = 5 + (c.Target >= 16 ? 1 : 0) + (c.Target >= 30 ? 1 : 0);
            }
            else if (roll < 0.72f)
            {
                c.Goal = Goal.Need;
                c.Need = Cares[(int)f][rng.Range(2)];
                int now = (int)(r.Needs[(int)c.Need] * 100f);
                if (now >= 88) { c.Goal = Goal.People; c.Target = Round(r.Pop + 80f + g.Turn, 10); }
                else c.Target = Math.Min(95, Round(now + rng.Range(12, 24), 5));
                c.Cards = 6;
            }
            else if (roll < 0.86f)
            {
                c.Goal = Goal.Perfects;
                c.Baseline = g.Perfects;
                c.Target = rng.Range(3, 6);
                c.Cards = c.Target + 2;
            }
            else if (f == Faction.Synth)
            {
                c.Goal = Goal.Linked;
                int now = c.Progress(g);
                c.Target = now + rng.Range(1, 3);
                c.Cards = 6;
            }
            else
            {
                c.Goal = Goal.People;
                c.Target = Round(r.Pop + rng.Range(60, 130) + g.Turn, 10);
                c.Cards = 6;
            }
            return c;
        }

        static int Round(float x, int to) => (int)Math.Ceiling(x / to) * to;
    }

    // ------------------------------------------------------------------ technology

    public enum Tech { CleanFusion, SkyFarms, Arcologies, MagGrid, HoloArcades, Autofactories, PocketParks, PredictiveDispatch }

    public static class Techs
    {
        public const int Count = 8;
        /// Research needed for the n-th technology (0-based), counted from the start of the game.
        public static float Threshold(int n) => 45f * (n + 1) * (n + 2) / 2f;

        public static void Apply(Tech t, Modifiers m)
        {
            switch (t)
            {
                case Tech.CleanFusion: m.Smog *= 0.45f; break;
                case Tech.SkyFarms: m.Output[(int)Edge.Food] *= 1.4f; break;
                case Tech.Arcologies: m.MaxLevel = 2; m.Housing *= 1.1f; break;
                case Tech.MagGrid: m.Reach *= 1.4f; break;
                case Tech.HoloArcades: m.Output[(int)Edge.Fun] *= 1.4f; break;
                case Tech.Autofactories: m.Output[(int)Edge.Industry] *= 1.3f; m.Output[(int)Edge.Commerce] *= 1.25f; break;
                case Tech.PocketParks: m.Output[(int)Edge.Park] *= 1.4f; break;
            }
        }
    }

    // ------------------------------------------------------------------ events

    public enum Happening { Blackout, DataStorm, Buyout, AcidRain, NeonFestival, BlackMarket }

    public sealed class CityEvent
    {
        public Happening Kind;
        public int Starts, Ends;
        /// Patch key of the district it hits, or -1.
        public int Patch = -1;
        /// The card on sale, for the black market.
        public Card Card;
        public const int Price = 2;

        public void Apply(Modifiers m)
        {
            switch (Kind)
            {
                case Happening.Blackout: m.DarkPatch = Patch; break;
                case Happening.DataStorm: m.Reach *= 0.5f; break;
                case Happening.Buyout: m.BoughtPatch = Patch; break;
                case Happening.AcidRain: m.Output[(int)Edge.Food] *= 0.6f; m.Output[(int)Edge.Park] *= 0.75f; break;
                case Happening.NeonFestival: m.Output[(int)Edge.Fun] *= 1.8f; m.Mood += 0.08f; break;
            }
        }
    }
}

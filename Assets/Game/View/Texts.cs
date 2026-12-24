using Hexpunk.Core;

namespace Hexpunk.View
{
    public static class Texts
    {
        public static readonly string[] Faction = { "Corps", "Street", "Green", "Synth" };
        public static readonly string[] Voice = { "Zaibatsu Holdings", "The Night Crew", "Root Access", "The Oracle" };

        public static string Verdict(Verdict v)
        {
            switch (v)
            {
                case Core.Verdict.Dystopia: return "Dystopia";
                case Core.Verdict.Grim: return "Grim";
                case Core.Verdict.Gritty: return "Gritty";
                case Core.Verdict.Thriving: return "Thriving";
                default: return "Utopia";
            }
        }

        public static string Ending(Verdict v)
        {
            switch (v)
            {
                case Core.Verdict.Dystopia: return "The rain never stops here. People stay because the last train left.";
                case Core.Verdict.Grim: return "Lights flicker, tempers too. Still, somebody waters the plants on level nine.";
                case Core.Verdict.Gritty: return "Rough edges, warm noodles. A city with a heartbeat.";
                case Core.Verdict.Thriving: return "The neon hums in tune. People move here on purpose.";
                default: return "They will write songs about these rooftops.";
            }
        }

        public static string NeedName(Need n) => n == Need.Green ? "Green" : n == Need.Fun ? "Fun" : n.ToString();

        public static string Goal(Contract c)
        {
            switch (c.Goal)
            {
                case Core.Goal.District: return $"Grow {Advisor.Name(c.Type).ToLowerInvariant()} into a district of {c.Target}";
                case Core.Goal.People: return $"Reach {c.Target} people";
                case Core.Goal.Need: return $"Raise {NeedName(c.Need).ToLowerInvariant()} to {c.Target}%";
                case Core.Goal.Perfects: return $"Place {c.Target} perfect tiles";
                default: return $"Get {c.Target} home districts on the maglev";
            }
        }

        public static string TechName(Tech t)
        {
            switch (t)
            {
                case Tech.CleanFusion: return "Clean fusion";
                case Tech.SkyFarms: return "Sky farms";
                case Tech.Arcologies: return "Arcologies";
                case Tech.MagGrid: return "Mag-grid";
                case Tech.HoloArcades: return "Holo arcades";
                case Tech.Autofactories: return "Autofactories";
                case Tech.PocketParks: return "Pocket parks";
                default: return "Predictive dispatch";
            }
        }

        public static string TechEffect(Tech t)
        {
            switch (t)
            {
                case Tech.CleanFusion: return "Industry makes less than half the smog";
                case Tech.SkyFarms: return "Farms feed 40% more people";
                case Tech.Arcologies: return "Districts can grow to level 3, homes hold 10% more";
                case Tech.MagGrid: return "Roads and maglev reach 40% farther";
                case Tech.HoloArcades: return "Nightlife entertains 40% more people";
                case Tech.Autofactories: return "Industry makes 30% more, shops sell 25% more";
                case Tech.PocketParks: return "Parks refresh 40% more people";
                default: return "You hold 4 tiles instead of 3";
            }
        }

        public static string EventName(Happening h)
        {
            switch (h)
            {
                case Happening.Blackout: return "Blackout";
                case Happening.DataStorm: return "Data storm";
                case Happening.Buyout: return "Corp buyout";
                case Happening.AcidRain: return "Acid rain";
                case Happening.NeonFestival: return "Neon festival";
                default: return "Black market";
            }
        }

        public static string EventEffect(CityEvent e, Game g)
        {
            string where = "a district";
            if (e.Patch >= 0 && e.Patch / 9 < g.Board.Tiles.Count)
            {
                var d = g.Report.ByTile[e.Patch / 9, e.Patch % 9];
                if (d != null) where = $"the {Advisor.Name(d.Type).ToLowerInvariant()} district of {d.Size}";
            }
            switch (e.Kind)
            {
                case Happening.Blackout: return $"The power goes out in {where}. It produces nothing until the lights are back.";
                case Happening.DataStorm: return "Navigation is jammed. Roads and maglev reach half as far.";
                case Happening.Buyout: return $"A corp takes over {where}: 80% more output, but people who depend on it are less happy.";
                case Happening.AcidRain: return "Farms give 40% less and parks 25% less while it pours.";
                case Happening.NeonFestival: return "Everybody is out tonight. Nightlife gives 80% more and moods lift.";
                default: return $"A dealer sells a tile with double output for {CityEvent.Price} tiles from your stack.";
            }
        }

        public static string LandmarkName(Landmark l)
        {
            switch (l)
            {
                case Landmark.ZaibatsuSpire: return "Zaibatsu Spire";
                case Landmark.NightMarket: return "Night Market";
                case Landmark.Biodome: return "Biodome";
                case Landmark.OracleCore: return "Oracle Core";
                default: return "Grand Terminal";
            }
        }

        public static string LandmarkEffect(Landmark l)
        {
            switch (l)
            {
                case Landmark.ZaibatsuSpire: return "Jobs and goods for all homes within 3 tiles";
                case Landmark.NightMarket: return "Fun and food for all homes within 3 tiles";
                case Landmark.Biodome: return "Green for all homes within 3 tiles, and no smog there";
                case Landmark.OracleCore: return "Jobs within 3 tiles and a lot of research";
                default: return "Perfect transit for all homes within 4 tiles";
            }
        }
    }
}

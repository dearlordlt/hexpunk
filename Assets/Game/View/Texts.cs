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
                case Core.Goal.District: return $"Grow your biggest {One(c.Type)} district";
                case Core.Goal.People: return $"Get {c.Target} people to live here";
                case Core.Goal.Need: return $"Raise {NeedName(c.Need)} to {c.Target}%";
                case Core.Goal.Perfects: return $"Make {c.Target} perfect fits";
                default: return $"Connect {c.Target} home districts to the maglev";
            }
        }

        /// How to get there, in one line.
        public static string GoalHelp(Contract c)
        {
            switch (c.Goal)
            {
                case Core.Goal.District: return $"Put {Advisor.Name(c.Type).ToLowerInvariant()} sides against each other. Size counts the sides.";
                case Core.Goal.People: return "Build homes, and keep people happy so they move in.";
                case Core.Goal.Need: return NeedHelp(c.Need);
                case Core.Goal.Perfects: return "Match every touching side. Golden places earn tiles too.";
                default: return "Run maglev through tiles that have homes.";
            }
        }

        public static string NeedHelp(Need n)
        {
            switch (n)
            {
                case Need.Jobs: return "Industry, labs and shops near homes give jobs.";
                case Need.Food: return "Farms near homes, or on the same road or maglev.";
                case Need.Goods: return "Shops near homes, with industry near the shops.";
                case Need.Fun: return "Nightlife near homes, or on the same road or maglev.";
                case Need.Green: return "Parks right next to homes.";
                default: return "Run roads and maglev past homes.";
            }
        }

        static string One(Edge e)
        {
            switch (e)
            {
                case Edge.Habitat: return "home";
                case Edge.Commerce: return "shopping";
                case Edge.Food: return "farm";
                case Edge.Park: return "park";
                case Edge.Science: return "lab";
                default: return Advisor.Name(e).ToLowerInvariant();
            }
        }

        /// What each kind of side is for: the legend.
        public static string Purpose(Edge e)
        {
            switch (e)
            {
                case Edge.Habitat: return "people live here";
                case Edge.Industry: return "jobs, goods, smog";
                case Edge.Commerce: return "sell the goods";
                case Edge.Food: return "food";
                case Edge.Fun: return "fun";
                case Edge.Park: return "green, less smog";
                case Edge.Science: return "upgrades, jobs";
                case Edge.Road: return "links what is near";
                default: return "links what is far";
            }
        }

        /// What a card brings, in people served.
        public static System.Collections.Generic.List<string> Brings(Card c, Modifiers m)
        {
            var l = new System.Collections.Generic.List<string>();
            float Serve(Edge e, float perEdge) => c.Count(e) * c.Power * perEdge * m.Output[(int)e] * Tuning.PeoplePerUnit;
            if (c.Count(Edge.Habitat) > 0) l.Add($"Homes for {c.Count(Edge.Habitat) * c.Power * Tuning.HousingPerEdge * m.Housing:0} people");
            float jobs = 0; for (int i = 0; i < Edges.DistrictTypes; i++) jobs += Serve((Edge)i, Tuning.JobsPerEdge[i]);
            if (c.Count(Edge.Food) > 0) l.Add($"Food for {Serve(Edge.Food, Tuning.FoodPerEdge):0} people");
            if (c.Count(Edge.Commerce) > 0) l.Add($"Shops for {Serve(Edge.Commerce, Tuning.GoodsPerEdge):0} people, if industry supplies them");
            if (c.Count(Edge.Industry) > 0) l.Add("Goods for the shops, but smog for homes next door");
            if (c.Count(Edge.Fun) > 0) l.Add($"Fun for {Serve(Edge.Fun, Tuning.FunPerEdge):0} people");
            if (c.Count(Edge.Park) > 0) l.Add($"Green for {Serve(Edge.Park, Tuning.GreenPerEdge):0} people, and cleaner air");
            if (c.Count(Edge.Science) > 0) l.Add("Research for city upgrades");
            if (jobs >= 5) l.Add($"Jobs for {jobs:0} people");
            if (c.Station) l.Add("A station: people change between road and maglev");
            else if (c.Count(Edge.Road) > 0) l.Add("A road: districts along it reach each other");
            else if (c.Count(Edge.Maglev) > 0) l.Add("A maglev line: reaches much farther than roads");
            return l;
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

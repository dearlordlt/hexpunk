using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hexpunk.Core
{
    /// A save is a snapshot of the whole city, so it stays valid when rules or cards change later.
    public sealed partial class Game
    {
        const string Header = "HEXPUNK 2";

        public static bool CanLoad(string text) => text.StartsWith(Header, StringComparison.Ordinal);

        public string Save()
        {
            var sb = new StringBuilder(Header).Append('\n');
            void Line(string key, params object[] v)
            {
                sb.Append(key);
                foreach (var x in v) sb.Append(' ').Append(x is float f ? f.ToString("R", CultureInfo.InvariantCulture) : Convert.ToString(x, CultureInfo.InvariantCulture));
                sb.Append('\n');
            }
            Line("seed", Seed, rng.State);
            Line("count", Stack, Turn, Points, Perfects, ContractsDone, MoveCount, Goals, Encores, Over ? 1 : 0, nextOffer, nextEvent);
            Line("research", Research);
            Line("favor", Favor[0], Favor[1], Favor[2], Favor[3]);
            Line("given", landmarkGiven[0] ? 1 : 0, landmarkGiven[1] ? 1 : 0, landmarkGiven[2] ? 1 : 0, landmarkGiven[3] ? 1 : 0);
            foreach (var t in Known) Line("tech", (int)t);
            foreach (var t in Board.Tiles)
            {
                var v = new List<object> { t.Pos.Q, t.Pos.R, t.Rot, Write(t.Card), t.Pop };
                for (int i = 0; i < Edges.DistrictTypes; i++) v.Add(t.Level[i]);
                Line("tile", v.ToArray());
            }
            foreach (var c in Hand) Line("hand", Write(c));
            foreach (var c in Contracts) Line("contract", Write(c));
            if (ContractOffer != null) foreach (var c in ContractOffer) Line("offer", Write(c));
            if (TechOffer != null) foreach (var t in TechOffer) Line("techoffer", (int)t);
            if (Event != null) Line("event", (int)Event.Kind, Event.Starts, Event.Ends, Event.Patch, Event.Card == null ? "-" : Write(Event.Card));
            return sb.ToString();
        }

        /// Sides as letters, power, brand, landmark, fitted: "hhrppr:1.5:2:0:0".
        static string Write(Card c)
        {
            var sides = new char[6];
            for (int i = 0; i < 6; i++) sides[i] = (char)('a' + (int)c.E[i]);
            return $"{new string(sides)}:{c.Power.ToString("R", CultureInfo.InvariantCulture)}:{(c.Brand.HasValue ? (int)c.Brand.Value : -1)}:{(int)c.Landmark}:{(c.Fitted ? 1 : 0)}";
        }

        static Card ReadCard(string s)
        {
            var p = s.Split(':');
            var e = new Edge[6];
            for (int i = 0; i < 6; i++) e[i] = (Edge)(p[0][i] - 'a');
            int brand = Int(p[2]);
            return new Card(e, Num(p[1]), brand < 0 ? (Faction?)null : (Faction)brand, (Landmark)Int(p[3]), p[4] == "1");
        }

        static string Write(Contract c) => $"{(int)c.Faction}:{(int)c.Goal}:{(int)c.Type}:{(int)c.Need}:{c.Target}:{c.Cards}:{c.Expires}:{c.Baseline}";

        static Contract ReadContract(string s)
        {
            var p = Array.ConvertAll(s.Split(':'), Int);
            return new Contract { Faction = (Faction)p[0], Goal = (Goal)p[1], Type = (Edge)p[2], Need = (Need)p[3], Target = p[4], Cards = p[5], Expires = p[6], Baseline = p[7] };
        }

        static int Int(string s) => int.Parse(s, CultureInfo.InvariantCulture);
        static float Num(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        Game(ulong seed, bool empty) { Seed = seed; rng = new Rng(seed); }

        public static Game Load(string text)
        {
            if (!CanLoad(text)) throw new FormatException("Not a Hexpunk save this version can read");
            Game g = null;
            var offers = new List<Contract>(); var techs = new List<Tech>();
            foreach (var line in text.Split('\n'))
            {
                var p = line.Trim().Split(' ');
                switch (p[0])
                {
                    case "seed":
                        g = new Game(ulong.Parse(p[1], CultureInfo.InvariantCulture), true);
                        g.rng.State = ulong.Parse(p[2], CultureInfo.InvariantCulture);
                        break;
                    case "count":
                        g.Stack = Int(p[1]); g.Turn = Int(p[2]); g.Points = Int(p[3]); g.Perfects = Int(p[4]); g.ContractsDone = Int(p[5]); g.MoveCount = Int(p[6]);
                        g.Goals = Int(p[7]); g.Encores = Int(p[8]); g.Over = p[9] == "1"; g.nextOffer = Int(p[10]); g.nextEvent = Int(p[11]);
                        break;
                    case "research": g.Research = Num(p[1]); break;
                    case "favor": for (int i = 0; i < 4; i++) g.Favor[i] = Int(p[i + 1]); break;
                    case "given": for (int i = 0; i < 4; i++) g.landmarkGiven[i] = p[i + 1] == "1"; break;
                    case "tech": g.Known.Add((Tech)Int(p[1])); break;
                    case "tile":
                        var t = g.Board.Add(ReadCard(p[4]), new Hex(Int(p[1]), Int(p[2])), Int(p[3]));
                        t.Pop = Num(p[5]);
                        // A save from before a district type was added has fewer levels; the new ones start at 0.
                        for (int i = 0; i < Edges.DistrictTypes && 6 + i < p.Length; i++) t.Level[i] = (byte)Int(p[6 + i]);
                        break;
                    case "hand": g.Hand.Add(ReadCard(p[1])); break;
                    case "contract": g.Contracts.Add(ReadContract(p[1])); break;
                    case "offer": offers.Add(ReadContract(p[1])); break;
                    case "techoffer": techs.Add((Tech)Int(p[1])); break;
                    case "event":
                        g.Event = new CityEvent { Kind = (Happening)Int(p[1]), Starts = Int(p[2]), Ends = Int(p[3]), Patch = Int(p[4]), Card = p[5] == "-" ? null : ReadCard(p[5]) };
                        break;
                }
            }
            if (g == null || g.Board.Tiles.Count == 0) throw new FormatException("The save is empty");
            if (offers.Count > 0) g.ContractOffer = offers.ToArray();
            if (techs.Count > 0) g.TechOffer = techs.ToArray();
            g.RefreshMods();
            g.Report = City.Evaluate(g.Board, g.Mods);
            return g;
        }
    }
}

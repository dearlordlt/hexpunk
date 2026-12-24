using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hexpunk.Core
{
    public enum MoveKind { Place, Contract, Tech, Market, Recycle }

    public struct Move
    {
        public MoveKind Kind;
        /// Hand slot, offered option, or 1/0 for yes/no.
        public int Choice;
        public Hex Pos;
        public int Rot;

        public static Move Place(int slot, Hex pos, int rot) => new Move { Kind = MoveKind.Place, Choice = slot, Pos = pos, Rot = rot };
        public static Move Pick(MoveKind kind, int choice) => new Move { Kind = kind, Choice = choice };
    }

    public enum NewsKind
    {
        Placed, Perfect, Enclosed, CardsWon, ContractOffer, ContractDone, ContractExpired, FavorPack, LandmarkCard,
        TechOffer, TechGained, EventAnnounced, EventStarted, EventEnded, LevelUp, LevelDown, GameOver,
    }

    /// Something that just happened, for the screen and the speakers to react to.
    public struct News
    {
        public NewsKind Kind;
        public Hex Pos;
        public int Value;
        public Contract Contract;
        public CityEvent Event;
        public Tech Tech;
        public Faction Faction;
    }

    public enum Verdict { Dystopia, Grim, Gritty, Thriving, Utopia }

    public sealed class Game
    {
        public const int StartStack = 60;
        public readonly ulong Seed;
        public readonly Board Board = new Board();
        public readonly List<Card> Hand = new List<Card>();
        public readonly List<Move> Moves = new List<Move>();
        public readonly List<Contract> Contracts = new List<Contract>();
        public readonly HashSet<Tech> Known = new HashSet<Tech>();
        public readonly int[] Favor = new int[Factions.Count];

        public Contract[] ContractOffer;
        public Tech[] TechOffer;
        public CityEvent Event;

        public int Stack = StartStack, Turn, Points, Perfects, ContractsDone;
        public float Research;
        public bool Over;
        public CityReport Report { get; private set; }
        public Modifiers Mods { get; private set; }

        readonly Rng rng;
        readonly bool[] landmarkGiven = new bool[Factions.Count];
        int nextOffer = 2, nextEvent = 14;

        public Game(ulong seed)
        {
            Seed = seed;
            rng = new Rng(seed);
            Board.Add(CardFactory.Start(), new Hex(0, 0), 0);
            Board.Tiles[0].Pop = 12f;
            RefreshMods();
            Report = City.Evaluate(Board, Mods);
            Refill();
        }

        public int HandSize => Known.Contains(Tech.PredictiveDispatch) ? 4 : 3;
        public float Mood => Report.Mood;

        public Verdict Verdict =>
            Mood < 0.4f ? Verdict.Dystopia : Mood < 0.53f ? Verdict.Grim : Mood < 0.66f ? Verdict.Gritty : Mood < 0.77f ? Verdict.Thriving : Verdict.Utopia;

        /// The faction that sets the look of the city, once somebody is clearly ahead.
        public Faction? Ruling
        {
            get
            {
                int best = -1, top = Factions.PackFavor - 1;
                bool tie = false;
                for (int i = 0; i < Favor.Length; i++)
                    if (Favor[i] > top) { top = Favor[i]; best = i; tie = false; }
                    else if (Favor[i] == top) tie = true;
                return best >= 0 && !tie ? (Faction?)best : null;
            }
        }

        // -------------------------------------------------------------- looking ahead

        /// What the city would be like right after this placement. Changes nothing.
        public CityReport Preview(Card card, Hex pos, int rot)
        {
            var frontier = new List<Hex>(Board.Frontier);
            var tile = Board.Add(card, pos, rot);
            var report = City.Evaluate(Board, Mods);
            Board.RemoveLast(tile, frontier);
            return report;
        }

        // -------------------------------------------------------------- moves

        public bool CanRecycle => !Over && Stack > 0;

        public List<News> Do(Move m)
        {
            var news = new List<News>();
            if (Over) return news;
            switch (m.Kind)
            {
                case MoveKind.Place:
                    if (m.Choice < 0 || m.Choice >= Hand.Count || !Board.Check(Hand[m.Choice], m.Pos, m.Rot).Legal) return news;
                    Place(m, news);
                    break;
                case MoveKind.Contract:
                    if (ContractOffer == null) return news;
                    Contracts.Add(ContractOffer[m.Choice]);
                    ContractOffer = null;
                    nextOffer = Turn + 2;
                    break;
                case MoveKind.Tech:
                    if (TechOffer == null) return news;
                    var tech = TechOffer[m.Choice];
                    Known.Add(tech);
                    TechOffer = null;
                    news.Add(new News { Kind = NewsKind.TechGained, Tech = tech });
                    RefreshMods();
                    Report = City.Evaluate(Board, Mods);
                    Refill();
                    break;
                case MoveKind.Market:
                    if (Event == null || Event.Kind != Happening.BlackMarket || Turn < Event.Starts) return news;
                    if (m.Choice == 1)
                    {
                        if (Stack < CityEvent.Price) return news;
                        Stack -= CityEvent.Price;
                        Hand.Add(Event.Card);
                    }
                    news.Add(new News { Kind = NewsKind.EventEnded, Event = Event });
                    EndEvent();
                    break;
                case MoveKind.Recycle:
                    if (!CanRecycle) return news;
                    Stack--;
                    int count = Math.Min(HandSize, Hand.Count);
                    // Landmarks are rare; recycling never throws them away.
                    Hand.RemoveAll(c => c.Landmark == Landmark.None && count-- > 0);
                    Refill();
                    break;
            }
            Moves.Add(m);
            CheckEnd(news);
            return news;
        }

        void Place(Move m, List<News> news)
        {
            var card = Hand[m.Choice];
            var fit = Board.Check(card, m.Pos, m.Rot);
            Hand.RemoveAt(m.Choice);
            var tile = Board.Add(card, m.Pos, m.Rot);
            Turn++;

            int points = fit.Matches * 10, won = 0;
            news.Add(new News { Kind = NewsKind.Placed, Pos = m.Pos, Value = points });
            if (fit.Perfect)
            {
                Perfects++; won++; points += 40;
                news.Add(new News { Kind = NewsKind.Perfect, Pos = m.Pos });
            }
            if (Board.Enclosed(tile)) Enclose(tile);
            for (int d = 0; d < 6; d++)
            {
                var n = Board.Get(m.Pos.Neighbor(d));
                if (n != null && Board.Enclosed(n)) Enclose(n);
            }
            void Enclose(Tile t)
            {
                won++; points += 60;
                news.Add(new News { Kind = NewsKind.Enclosed, Pos = t.Pos });
            }
            Points += points;

            StepEvent(news);
            RefreshMods();
            Report = City.Evaluate(Board, Mods);
            var before = new Dictionary<int, int>();
            foreach (var d in Report.Districts) before[d.Id] = d.Level;
            City.Settle(Report, Mods);
            foreach (var d in Report.Districts)
                if (d.Level != before[d.Id])
                    news.Add(new News { Kind = d.Level > before[d.Id] ? NewsKind.LevelUp : NewsKind.LevelDown, Pos = d.Tiles[0].Pos, Value = d.Id });
            Report = City.Evaluate(Board, Mods);

            StepContracts(news, ref won);
            StepResearch(news);
            if (won > 0)
            {
                Stack += won;
                news.Add(new News { Kind = NewsKind.CardsWon, Pos = m.Pos, Value = won });
            }
            Refill();
        }

        // -------------------------------------------------------------- upkeep

        void Refill()
        {
            while (Stack > 0 && NormalCards() < HandSize)
            {
                Stack--;
                Hand.Add(DrawCard());
            }
        }

        int NormalCards()
        {
            int n = 0;
            foreach (var c in Hand) if (c.Landmark == Landmark.None) n++;
            return n;
        }

        static readonly Edge[] Cure = { Edge.Industry, Edge.Food, Edge.Commerce, Edge.Fun, Edge.Park };

        Card DrawCard()
        {
            for (int f = 0; f < Factions.Count; f++)
                if (Favor[f] >= Factions.PackFavor && rng.Value() < 0.12f)
                    return CardFactory.Draw(rng, Factions.Weights((Faction)f), 1.5f, (Faction)f);
            // The deck leans a little toward whatever the city misses most.
            var w = (float[])CardFactory.BaseWeights.Clone();
            int worst = 0;
            for (int i = 1; i < 5; i++) if (Report.Needs[i] < Report.Needs[worst]) worst = i;
            w[(int)Cure[worst]] *= 1.35f;
            return CardFactory.Draw(rng, w);
        }

        void RefreshMods()
        {
            Mods = new Modifiers();
            for (int t = 0; t < Techs.Count; t++) if (Known.Contains((Tech)t)) Techs.Apply((Tech)t, Mods);
            if (Event != null && Turn >= Event.Starts) Event.Apply(Mods);
        }

        void StepContracts(List<News> news, ref int won)
        {
            for (int i = Contracts.Count - 1; i >= 0; i--)
            {
                var c = Contracts[i];
                if (c.Progress(this) >= c.Target)
                {
                    Contracts.RemoveAt(i);
                    ContractsDone++;
                    won += c.Cards;
                    Points += 150;
                    news.Add(new News { Kind = NewsKind.ContractDone, Contract = c, Value = c.Cards, Faction = c.Faction });
                    int favor = ++Favor[(int)c.Faction];
                    if (favor == Factions.PackFavor) news.Add(new News { Kind = NewsKind.FavorPack, Faction = c.Faction });
                    if (favor >= Factions.LandmarkFavor && !landmarkGiven[(int)c.Faction])
                    {
                        landmarkGiven[(int)c.Faction] = true;
                        Hand.Add(CardFactory.OfLandmark(Factions.Landmarks[(int)c.Faction]));
                        news.Add(new News { Kind = NewsKind.LandmarkCard, Faction = c.Faction });
                    }
                }
                else if (Turn >= c.Expires)
                {
                    Contracts.RemoveAt(i);
                    news.Add(new News { Kind = NewsKind.ContractExpired, Contract = c, Faction = c.Faction });
                }
            }
            if (ContractOffer == null && Contracts.Count < 3 && Turn >= nextOffer)
            {
                int a = rng.Range(Factions.Count), b = (a + 1 + rng.Range(Factions.Count - 1)) % Factions.Count;
                ContractOffer = new[] { Factions.Offer(this, rng, (Faction)a), Factions.Offer(this, rng, (Faction)b) };
                news.Add(new News { Kind = NewsKind.ContractOffer });
            }
        }

        void StepResearch(List<News> news)
        {
            Research += Report.Science * 0.35f;
            if (TechOffer != null || Known.Count >= Techs.Count || Research < Techs.Threshold(Known.Count)) return;
            var open = new List<Tech>();
            for (int t = 0; t < Techs.Count; t++) if (!Known.Contains((Tech)t)) open.Add((Tech)t);
            var first = open[rng.Range(open.Count)];
            open.Remove(first);
            TechOffer = open.Count > 0 ? new[] { first, open[rng.Range(open.Count)] } : new[] { first };
            news.Add(new News { Kind = NewsKind.TechOffer });
        }

        void StepEvent(List<News> news)
        {
            if (Event != null)
            {
                if (Turn == Event.Starts) news.Add(new News { Kind = NewsKind.EventStarted, Event = Event });
                if (Turn >= Event.Ends)
                {
                    news.Add(new News { Kind = NewsKind.EventEnded, Event = Event });
                    EndEvent();
                }
                return;
            }
            if (Turn < nextEvent) return;

            var e = new CityEvent { Kind = (Happening)rng.Range(6), Starts = Turn + 3, Ends = Turn + 9 };
            if (e.Kind == Happening.Blackout) e.Patch = PatchOf(d => d.Type != Edge.Habitat);
            if (e.Kind == Happening.Buyout) e.Patch = PatchOf(d => d.Type == Edge.Commerce || d.Type == Edge.Industry);
            if (e.Patch < 0 && (e.Kind == Happening.Blackout || e.Kind == Happening.Buyout)) e.Kind = Happening.NeonFestival;
            if (e.Kind == Happening.BlackMarket) e.Card = CardFactory.Draw(rng, CardFactory.BaseWeights, 2f);
            Event = e;
            news.Add(new News { Kind = NewsKind.EventAnnounced, Event = e });
        }

        void EndEvent()
        {
            Event = null;
            nextEvent = Turn + rng.Range(10, 16);
            RefreshMods();
            Report = City.Evaluate(Board, Mods);
        }

        /// One of the three biggest districts that pass the filter.
        int PatchOf(Predicate<District> ok)
        {
            var found = Report.Districts.FindAll(ok);
            if (found.Count == 0) return -1;
            found.Sort((a, b) => a.Size != b.Size ? b.Size - a.Size : a.Id - b.Id);
            var d = found[rng.Range(Math.Min(3, found.Count))];
            return d.Tiles[0].Index * 9 + (int)d.Type;
        }

        void CheckEnd(List<News> news)
        {
            if (Over) return;
            bool stuck = !Board.AnyLegalMove(Hand);
            if (Hand.Count > 0 && (!stuck || Stack > 0)) return;
            if (Hand.Count == 0 && Stack > 0) return;
            Over = true;
            news.Add(new News { Kind = NewsKind.GameOver });
        }

        // -------------------------------------------------------------- saving

        /// A save is the seed and every move; loading plays them again.
        public string Save()
        {
            var sb = new StringBuilder("HEXPUNK 1\n");
            sb.Append(Seed.ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (var m in Moves)
                sb.Append((int)m.Kind).Append(' ').Append(m.Choice).Append(' ').Append(m.Pos.Q).Append(' ').Append(m.Pos.R).Append(' ').Append(m.Rot).Append('\n');
            return sb.ToString();
        }

        public static Game Load(string text)
        {
            var lines = text.Split('\n');
            if (lines.Length < 2 || lines[0].Trim() != "HEXPUNK 1") throw new FormatException("Not a Hexpunk save");
            var g = new Game(ulong.Parse(lines[1], CultureInfo.InvariantCulture));
            for (int i = 2; i < lines.Length; i++)
            {
                if (lines[i].Length == 0) continue;
                var p = Array.ConvertAll(lines[i].Split(' '), s => int.Parse(s, CultureInfo.InvariantCulture));
                g.Do(new Move { Kind = (MoveKind)p[0], Choice = p[1], Pos = new Hex(p[2], p[3]), Rot = p[4] });
            }
            return g;
        }
    }
}

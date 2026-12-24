using System;
using System.Collections.Generic;

namespace Hexpunk.Core
{
    public enum MoveKind { Place, Contract, Tech, Market, Recycle, KeepBuilding, PassOffer }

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
        TechOffer, TechGained, EventAnnounced, EventStarted, EventEnded, LevelUp, LevelDown, Milestone, GameOver,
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

    public sealed partial class Game
    {
        public const int StartStack = 60;
        public readonly ulong Seed;
        public readonly Board Board = new Board();
        public readonly List<Card> Hand = new List<Card>();
        public readonly List<Contract> Contracts = new List<Contract>();
        public readonly HashSet<Tech> Known = new HashSet<Tech>();
        public readonly int[] Favor = new int[Factions.Count];

        public Contract[] ContractOffer;
        public Tech[] TechOffer;
        public CityEvent Event;

        public int Stack = StartStack, Turn, Points, Perfects, ContractsDone;
        public float Research;
        public bool Over;
        /// Accepted moves of any kind.
        public int MoveCount;
        /// Population goals reached so far.
        public int Goals;
        /// How often the player chose to go on after an ending.
        public int Encores;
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

        // ---------------------------------------------------------------- tiles to earn

        public const int GoalTiles = 5, EncoreTiles = 40;

        /// People needed for the n-th population goal; the steps keep growing and never end.
        public static int GoalAt(int n)
        {
            int[] first = { 100, 250, 450, 700, 1000 };
            return n < first.Length ? first[n] : 1000 + (n - 4) * 400 + (n - 4) * (n - 5) * 25;
        }

        public int NextGoal => GoalAt(Goals);

        /// Tiles for a placement where every touching side matches.
        public static int PerfectTiles(int neighbors) => neighbors == 6 ? 3 : neighbors == 5 ? 2 : neighbors >= 3 ? 1 : 0;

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
            if (Over)
            {
                if (m.Kind != MoveKind.KeepBuilding) return news;
                Over = false;
                Encores++;
                Stack += EncoreTiles;
                MoveCount++;
                Refill();
                return news;
            }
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
                    nextOffer = Turn + 1;
                    break;
                case MoveKind.PassOffer:
                    // Neither offer appeals; two others come along in a while. Costs nothing.
                    if (ContractOffer == null) return news;
                    ContractOffer = null;
                    nextOffer = Turn + 4;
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
                    // The old cards go back, so a new hand costs exactly one tile. Landmarks stay.
                    Stack += Hand.RemoveAll(c => c.Landmark == Landmark.None) - 1;
                    Refill();
                    break;
            }
            MoveCount++;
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
                int gift = PerfectTiles(fit.Neighbors);
                Perfects++; won += gift; points += 20 * (gift + 1);
                news.Add(new News { Kind = NewsKind.Perfect, Pos = m.Pos, Value = gift });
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
            while (Report.Pop >= NextGoal)
            {
                news.Add(new News { Kind = NewsKind.Milestone, Value = NextGoal });
                Goals++; won += GoalTiles; Points += 200;
            }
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
            // Now and then the city planners send a tile cut for a gap nobody else would fit.
            if (Turn > 5 && rng.Value() < 0.14f && Gap(out var gap)) return CardFactory.Fitted(rng, CardFactory.BaseWeights, Board, gap);
            // The deck leans a little toward whatever the city misses most.
            var w = (float[])CardFactory.BaseWeights.Clone();
            int worst = 0;
            for (int i = 1; i < 5; i++) if (Report.Needs[i] < Report.Needs[worst]) worst = i;
            w[(int)Cure[worst]] *= 1.35f;
            return CardFactory.Draw(rng, w);
        }

        /// A tricky empty place: many neighbours, and above all several lines that have to meet.
        bool Gap(out Hex at)
        {
            at = default;
            var spots = new List<Hex>(); var odds = new List<float>();
            foreach (var h in Board.Frontier)
            {
                int around = 0, lines = 0;
                for (int d = 0; d < 6; d++)
                {
                    var n = Board.Get(h.Neighbor(d));
                    if (n == null) continue;
                    around++;
                    if (Edges.IsTransport(n.At((d + 3) % 6))) lines++;
                }
                if (around < 3 && lines < 2) continue;
                spots.Add(h); odds.Add(around + (lines >= 2 ? lines * 6 : lines));
            }
            if (spots.Count == 0) return false;
            at = spots[rng.Weighted(odds.ToArray())];
            return true;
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
                var first = Fresh((Faction)a, null);
                var second = Fresh((Faction)b, first);
                if (first != null && second != null)
                {
                    ContractOffer = new[] { first, second };
                    news.Add(new News { Kind = NewsKind.ContractOffer });
                }
            }
        }

        /// A contract that asks for something else than the ones already running, or null when there is none.
        Contract Fresh(Faction f, Contract other)
        {
            for (int tries = 0; tries < 200; tries++)
            {
                // When this faction has nothing new to ask, another one speaks up.
                var c = Factions.Offer(this, rng, tries < 8 ? f : (Faction)rng.Range(Factions.Count));
                bool twin = other != null && Same(c, other);
                foreach (var x in Contracts) twin |= Same(c, x);
                if (!twin) return c;
            }
            return null;
        }

        /// Whether two goals ask for the same thing.
        public static bool Same(Contract a, Contract b) =>
            a.Goal == b.Goal && (a.Goal != Goal.District || a.Type == b.Type) && (a.Goal != Goal.Need || a.Need == b.Need);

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
    }
}

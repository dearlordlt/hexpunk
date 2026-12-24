using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Hexpunk.Core;

/// Plays Hexpunk without Unity.
///   sim check            rule checks
///   sim play [games]     bots play and the results are summed up
static class Program
{
    /// Bots stop here; more than this counts as endless.
    const int Cap = 300;

    static int Main(string[] args)
    {
        string mode = args.Length > 0 ? args[0] : "check";
        if (mode == "check") return Checks.Run();
        int games = args.Length > 1 ? int.Parse(args[1]) : 200;
        foreach (var bot in new Bot[] { new Careless(), new Casual(), new Puzzler(), new Planner() }) Report(bot, bot is Planner ? Math.Max(10, games / 3) : games);
        return 0;
    }

    static void Report(Bot bot, int games)
    {
        var watch = Stopwatch.StartNew();
        var done = new Game[games];
        int recycles = 0;
        Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 8) }, i =>
        {
            var g = new Game((ulong)(i + 1));
            var r = new Random(i);
            while (!g.Over)
            {
                var m = bot.Next(g, r);
                if (m.Kind == MoveKind.Recycle) System.Threading.Interlocked.Increment(ref recycles);
                int before = g.MoveCount;
                g.Do(m);
                if (g.MoveCount == before) throw new Exception($"seed {i + 1}: move refused on turn {g.Turn}: {m.Kind}");
                if (g.Turn >= Cap) break;
            }
            done[i] = g;
        });
        string Pct(Func<Game, float> f, string fmt)
        {
            var s = done.Select(f).OrderBy(x => x).ToArray();
            return $"{s[games / 10].ToString(fmt),6} {s[games / 2].ToString(fmt),6} {s[games * 9 / 10].ToString(fmt),6}";
        }
        Console.WriteLine($"\n{bot.GetType().Name}: {games} games in {watch.Elapsed.TotalSeconds:0.0}s, {recycles / (float)games:0.00} recycles per game   (10% / median / 90%)");
        Console.WriteLine($"  tiles placed {Pct(g => g.Turn, "0")}    endless {done.Count(g => !g.Over) * 100 / games}%    mood {Pct(g => g.Mood * 100, "0")}    people {Pct(g => g.Report.Pop, "0")}");
        Console.WriteLine($"  points       {Pct(g => g.Points, "0")}    perfects {Pct(g => g.Perfects, "0")}    contracts {Pct(g => g.ContractsDone, "0")}    techs {Pct(g => g.Known.Count, "0")}");
        Console.WriteLine($"  stack left   {Pct(g => g.Stack, "0")}    goals {Pct(g => g.Goals, "0")}");
        Console.WriteLine("  needs        " + string.Join("  ", Enumerable.Range(0, 6).Select(n => $"{(Need)n} {done.Average(g => g.Report.Needs[n]) * 100:0}")));
        Console.WriteLine("  verdicts     " + string.Join("  ", Enum.GetValues(typeof(Verdict)).Cast<Verdict>().Select(v => $"{v} {done.Count(g => g.Verdict == v) * 100f / games:0}%"))
            + $"   landmarks {done.Average(g => g.Board.Tiles.Count(t => t.Card.Landmark != Landmark.None)):0.0}   top level {done.Average(g => g.Report.Districts.Count(d => d.Level == 2)):0.0}   smog {done.Average(g => g.Report.Districts.Where(d => d.Type == Edge.Habitat).Average(d => d.Smog)) * 100:0}   clutter {done.Average(g => g.Report.Districts.Where(d => d.Type == Edge.Habitat).Average(d => d.Clutter)) * 100:0}");
    }
}

abstract class Bot
{
    protected struct Option { public Move Move; public Fit Fit; }

    public Move Next(Game g, Random r)
    {
        if (g.ContractOffer != null) return Move.Pick(MoveKind.Contract, PickContract(g, r));
        if (g.TechOffer != null) return Move.Pick(MoveKind.Tech, r.Next(g.TechOffer.Length));
        if (g.Event != null && g.Event.Kind == Happening.BlackMarket && g.Turn >= g.Event.Starts)
            return Move.Pick(MoveKind.Market, g.Stack > 6 ? 1 : 0);
        var all = new List<Option>();
        for (int s = 0; s < g.Hand.Count; s++)
            foreach (var h in g.Board.Frontier)
                for (int rot = 0; rot < 6; rot++)
                {
                    var fit = g.Board.Check(g.Hand[s], h, rot);
                    if (fit.Legal) all.Add(new Option { Move = Move.Place(s, h, rot), Fit = fit });
                }
        return all.Count == 0 ? Move.Pick(MoveKind.Recycle, 0) : Choose(g, r, all);
    }

    protected virtual int PickContract(Game g, Random r) => r.Next(2);
    protected abstract Move Choose(Game g, Random r, List<Option> all);
}

/// Drops any card anywhere it is allowed.
sealed class Careless : Bot
{
    protected override Move Choose(Game g, Random r, List<Option> all) => all[r.Next(all.Count)].Move;
}

/// Somebody on the sofa: looks at a few places near the last tile and takes the best looking one.
sealed class Casual : Bot
{
    protected override Move Choose(Game g, Random r, List<Option> all)
    {
        float best = float.MinValue; Move pick = default;
        for (int i = 0; i < 26; i++)
        {
            var o = all[r.Next(all.Count)];
            float v = o.Fit.Matches * 2 - (o.Fit.Neighbors - o.Fit.Matches) * 1.5f + (o.Fit.Perfect ? 3 : 0) + (float)r.NextDouble();
            if (v > best) { best = v; pick = o.Move; }
        }
        return pick;
    }
}

/// Loves matching edges and never looks at the people.
sealed class Puzzler : Bot
{
    protected override Move Choose(Game g, Random r, List<Option> all)
    {
        float best = float.MinValue; Move pick = default;
        foreach (var o in all)
        {
            float v = o.Fit.Matches * 2 - (o.Fit.Neighbors - o.Fit.Matches) * 1.5f + (o.Fit.Perfect ? 3 : 0) + (float)r.NextDouble() * 0.5f;
            if (v > best) { best = v; pick = o.Move; }
        }
        return pick;
    }
}

/// Matches edges and checks what each good candidate does for the city.
sealed class Planner : Bot
{
    protected override Move Choose(Game g, Random r, List<Option> all)
    {
        float Fitness(Option o) => o.Fit.Matches * 2 - (o.Fit.Neighbors - o.Fit.Matches) * 1.2f + (o.Fit.Perfect ? 2.5f : 0);
        var top = new List<Option>();
        foreach (var slot in all.GroupBy(o => o.Move.Choice))
            top.AddRange(slot.OrderByDescending(Fitness).Take(9));
        float best = float.MinValue; Move pick = default;
        foreach (var o in top)
        {
            var after = g.Preview(g.Hand[o.Move.Choice], o.Move.Pos, o.Move.Rot);
            float v = Fitness(o) * 0.22f + (after.Mood - g.Mood) * 100f + (after.Capacity - g.Report.Capacity) * 0.012f;
            if (v > best) { best = v; pick = o.Move; }
        }
        return pick;
    }
}

static class Checks
{
    static int failed;
    static void Is(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failed++;
    }

    static Card All(Edge e) => new Card(new[] { e, e, e, e, e, e });

    public static int Run()
    {
        var o = new Hex(0, 0);
        Is(Enumerable.Range(0, 6).All(d => o.Neighbor(d).Neighbor((d + 3) % 6).Equals(o)), "opposite directions lead back");
        Is(Enumerable.Range(0, 6).All(d => o.Neighbor(d).Distance(o) == 1), "neighbours are one step away");
        var c = new Card(new[] { Edge.Road, Edge.Park, Edge.Park, Edge.Habitat, Edge.Fun, Edge.Food });
        Is(c.At(2, 2) == Edge.Road && c.At(0, 0) == Edge.Road && c.At(1, 2) == Edge.Food, "rotation moves edges clockwise");

        var b = new Board();
        b.Add(c, o, 0);
        Is(!b.Check(All(Edge.Park), o.Neighbor(0), 0).Legal, "a road cannot run into a park");
        Is(b.Check(All(Edge.Park), o.Neighbor(1), 0).Matches == 1, "park next to park matches");
        Is(b.Check(All(Edge.Industry), o.Neighbor(1), 0).Legal, "districts may differ");
        Is(b.Check(All(Edge.Park), new Hex(5, 5), 0).Refusal == Refusal.NotTouching, "tiles must touch the city");
        Is(b.Check(CardFactory.OfLandmark(Landmark.Biodome), o.Neighbor(0), 0).Matches == 1, "landmarks fit everywhere");

        // Reach: homes, a road between, food at the far end.
        var line = new Board();
        line.Add(new Card(new[] { Edge.Road, Edge.Habitat, Edge.Habitat, Edge.Habitat, Edge.Habitat, Edge.Habitat }), o, 0);
        var at = o;
        for (int i = 0; i < 3; i++) { at = at.Neighbor(0); line.Add(new Card(new[] { Edge.Road, Edge.Science, Edge.Science, Edge.Road, Edge.Science, Edge.Science }), at, 0); }
        line.Tiles[0].Pop = 40;
        float without = City.Evaluate(line, new Modifiers()).Needs[(int)Need.Food];
        line.Add(new Card(new[] { Edge.Food, Edge.Food, Edge.Food, Edge.Road, Edge.Food, Edge.Food }), at.Neighbor(0), 0);
        float with = City.Evaluate(line, new Modifiers()).Needs[(int)Need.Food];
        Is(with > without + 0.2f, $"food arrives by road ({without:0.00} -> {with:0.00})");

        // Smog and parks.
        var s = new Board();
        s.Add(All(Edge.Habitat), o, 0);
        s.Add(All(Edge.Industry), o.Neighbor(0), 0);
        float dirty = City.Evaluate(s, new Modifiers()).Districts.First(d => d.Type == Edge.Habitat).Smog;
        s.Add(All(Edge.Park), o.Neighbor(1), 0);
        float cleaner = City.Evaluate(s, new Modifiers()).Districts.First(d => d.Type == Edge.Habitat).Smog;
        Is(dirty > 0.1f && cleaner < dirty, $"factories cause smog and parks clear it ({dirty:0.00} -> {cleaner:0.00})");

        // Every gap can be filled: a fitted tile goes into the place it was cut for.
        var rng = new Rng(5); bool fits = true; int gaps = 0;
        for (int seed = 1; seed <= 30; seed++)
        {
            var g = new Game((ulong)seed); var r = new Random(seed); var careless = new Careless();
            while (!g.Over && g.Turn < 60) g.Do(careless.Next(g, r));
            foreach (var h in g.Board.Frontier)
            {
                gaps++;
                fits &= g.Board.Best(CardFactory.Fitted(rng, CardFactory.BaseWeights, g.Board, h), h, out _).Legal;
            }
        }
        Is(fits, $"a tile can be cut for every one of {gaps} gaps");

        // Station: homes on a road, farms on a maglev, both ends at one station.
        Board Ends(Edge change)
        {
            var x = new Board();
            x.Add(new Card(new[] { Edge.Road, Edge.Habitat, Edge.Habitat, Edge.Habitat, Edge.Habitat, Edge.Habitat }), o, 0);
            var p1 = o.Neighbor(0); var p2 = p1.Neighbor(0); var p3 = p2.Neighbor(0);
            x.Add(new Card(new[] { change, Edge.Science, Edge.Science, Edge.Road, Edge.Science, Edge.Science }), p1, 0);
            x.Add(new Card(new[] { change, Edge.Science, Edge.Science, change, Edge.Science, Edge.Science }), p2, 0);
            x.Add(new Card(new[] { Edge.Food, Edge.Food, Edge.Food, change, Edge.Food, Edge.Food }), p3, 0);
            x.Tiles[0].Pop = 40;
            return x;
        }
        var viaStation = City.Evaluate(Ends(Edge.Maglev), new Modifiers()).Needs;
        var broken = City.Evaluate(Ends(Edge.Science), new Modifiers()).Needs;
        Is(viaStation[1] > broken[1] + 0.2f && viaStation[5] == 1f, $"people change from road to maglev at a station (food {broken[1]:0.00} -> {viaStation[1]:0.00})");

        // Preview must not change the game; a saved game must go on exactly like the original.
        var bot = new Puzzler();
        bool same = true, pure = true, stable = true;
        for (int seed = 1; seed <= 24; seed++)
        {
            var g = new Game((ulong)seed); Game twin = null;
            var r = new Random(seed); var r2 = new Random(seed);
            while (!g.Over && g.Turn < 160)
            {
                if (g.Turn % 25 == 7)
                {
                    float mood = g.Mood; int count = g.Board.Tiles.Count, edge = g.Board.Frontier.Count;
                    g.Preview(g.Hand.Count > 0 ? g.Hand[0] : CardFactory.Start(), g.Board.Frontier[0], 0);
                    pure &= mood == g.Mood && count == g.Board.Tiles.Count && edge == g.Board.Frontier.Count;
                }
                if (twin == null && g.Turn == 10 + seed * 3) { var text = g.Save(); twin = Game.Load(text); stable &= twin.Save() == text; r = new Random(99); r2 = new Random(99); }
                g.Do(bot.Next(g, r));
                if (twin != null) twin.Do(bot.Next(twin, r2));
            }
            if (twin != null) same &= twin.Points == g.Points && twin.Mood == g.Mood && twin.Report.Pop == g.Report.Pop && twin.Turn == g.Turn && twin.Stack == g.Stack;
        }
        Is(pure, "previewing a move changes nothing");
        Is(stable, "saving, loading and saving again gives the same file");
        Is(same, "24 saved games go on exactly like the originals");
        int twins = 0, offers = 0; string example = "";
        System.Threading.Tasks.Parallel.For(0, 400, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, seed =>
        {
            var long1 = new Game((uint)seed + 100); var r9 = new Random(seed); var bot = new Careless(); int before = -1;
            for (int i = 0; i < 260; i++)
            {
                if (long1.Over) long1.Do(Move.Pick(MoveKind.KeepBuilding, 0));
                // With two goals running, say no to every offer, to see as many offers as possible.
                long1.Do(long1.ContractOffer != null && long1.Contracts.Count == 2 ? Move.Pick(MoveKind.PassOffer, 0) : bot.Next(long1, r9));
                if (long1.ContractOffer == null || long1.Turn == before) continue;
                before = long1.Turn;
                var asked = new List<Contract>(long1.Contracts); asked.AddRange(long1.ContractOffer);
                int same = 0;
                for (int x = 0; x < asked.Count; x++) for (int y = 0; y < x; y++) if (Game.Same(asked[x], asked[y])) { same++; example = $"{asked[x].Goal} {asked[x].Type} {asked[x].Need}"; }
                System.Threading.Interlocked.Increment(ref offers); System.Threading.Interlocked.Add(ref twins, same);
            }
        });
        Is(offers > 800 && twins == 0, $"no goal twice at the same time: {twins} twins in {offers} offers {example}");
        var shy = new Game(4); var r3 = new Random(2); var any = new Careless();
        while (shy.ContractOffer == null) shy.Do(any.Next(shy, r3));
        int had = shy.Stack; shy.Do(Move.Pick(MoveKind.PassOffer, 0));
        bool gone = shy.ContractOffer == null && shy.Contracts.Count == 0 && shy.Stack == had; int until = shy.Turn;
        while (shy.ContractOffer == null && shy.Turn < until + 9) shy.Do(any.Next(shy, r3));
        Is(gone && shy.ContractOffer != null, $"saying no to both goals is free and brings new ones after {shy.Turn - until} turns");
        var ended = new Game(3); var re = new Random(1);
        while (!ended.Over) ended.Do(new Careless().Next(ended, re));
        ended.Do(Move.Pick(MoveKind.KeepBuilding, 0));
        Is(!ended.Over && ended.Hand.Count >= 3 && ended.Stack > 30, "a finished city can keep building");
        Console.WriteLine(failed == 0 ? "all good" : failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}

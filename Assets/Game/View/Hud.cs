using System;
using System.Collections.Generic;
using Hexpunk.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexpunk.View
{
    /// All of the interface. It only shows things and reports clicks; Main decides.
    public sealed class Hud : MonoBehaviour
    {
        public Action<int> PickCard;
        public Action<Move> Decide;
        public Action NewGame, Continue, KeepBuilding, Resume, ToTitle, Quit;
        public Action<string, float> Setting;

        CardArt art;
        VisualElement hintRow, root, frame, city, inbox, hand, toasts, tip, pops, title, pause, over;
        Gauge gauge; Label gaugeNum, verdict, people, hint;
        readonly VisualElement[] fills = new VisualElement[6]; readonly Label[] values = new Label[6];
        CityReport shown;
        readonly List<(Label label, Vector3 at, float born)> floating = new List<(Label, Vector3, float)>();
        Button continueButton;
        public bool Blocking => title.style.display == DisplayStyle.Flex || pause.style.display == DisplayStyle.Flex || over.style.display == DisplayStyle.Flex;

        public void Setup(CardArt cards, PanelSettings settings, StyleSheet style)
        {
            art = cards;
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = settings;
            root = doc.rootVisualElement;
            root.styleSheets.Add(style);
            root.AddToClassList("root");
            root.pickingMode = PickingMode.Ignore;
            pops = Box(root, "screen"); pops.pickingMode = PickingMode.Ignore;
            frame = Box(root, "frame"); frame.pickingMode = PickingMode.Ignore;

            BuildCity();
            BuildLegend();
            BuildFeed();
            inbox = Box(frame, "inbox"); inbox.pickingMode = PickingMode.Ignore;
            toasts = Box(frame, "toasts"); toasts.pickingMode = PickingMode.Ignore;
            hintRow = Box(frame, "hint-row"); hintRow.pickingMode = PickingMode.Ignore; hint = Text(hintRow, "", "hint");
            hand = Box(frame, "hand"); hand.pickingMode = PickingMode.Ignore;
            tip = Box(root, "panel", "tip"); tip.pickingMode = PickingMode.Ignore; Show(tip, false);
            BuildTitle(); BuildPause();
            over = Box(root, "screen"); Show(over, false);
            Playing(false);
        }

        // ------------------------------------------------------------ small helpers

        static VisualElement Box(VisualElement parent, params string[] classes)
        {
            var e = new VisualElement();
            foreach (var c in classes) e.AddToClassList(c);
            parent.Add(e);
            return e;
        }

        static Label Text(VisualElement parent, string text, params string[] classes)
        {
            var l = new Label(text);
            foreach (var c in classes) l.AddToClassList(c);
            l.pickingMode = PickingMode.Ignore;
            parent.Add(l);
            return l;
        }

        static Button Click(VisualElement parent, string text, Action act, params string[] classes)
        {
            // Not focusable: keys belong to the game and no focus ring should appear.
            var b = new Button(() => { Sound.Play("click", 0.5f); act(); }) { text = text, focusable = false };
            b.RemoveFromClassList("unity-button");
            foreach (var c in classes) b.AddToClassList(c);
            parent.Add(b);
            return b;
        }

        static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        static string Pct(float v) => Mathf.RoundToInt(v * 100f).ToString();
        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// True when the pointer is over something clickable.
        public bool PointerOver(Vector2 screen)
        {
            if (root.panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));
            return root.panel.Pick(p) != null;
        }

        public void Playing(bool on)
        {
            Show(city, on); Show(legend, on); Show(feed, on); Show(inbox, on); SideTip(null, default, null); CardTip(null, null, null); Tags(null); Show(hand, on); Show(hintRow, on); Show(toasts, on);
            if (!on) { Show(tip, false); art?.Hide(0); }
            else if (over != null) Show(over, false);
        }

        // ------------------------------------------------------------ city panel

        void BuildCity()
        {
            city = Box(frame, "panel", "city");
            var top = Box(city, "row");
            gauge = new Gauge(); gauge.AddToClassList("gauge"); top.Add(gauge);
            gaugeNum = Text(gauge, "", "gauge-num", "num");
            var side = Box(top);
            verdict = Text(side, "", "verdict");
            people = Text(side, "", "dim");
            for (int i = 0; i < 6; i++)
            {
                var need = (Need)i;
                var row = Box(city, "row", "need");
                row.Add(new Glyph(Glyph.Of(need), Glyph.ColorOf(need)));
                Text(row, Texts.NeedName(need), "need-name");
                fills[i] = Box(Box(row, "bar"), "bar-fill");
                values[i] = Text(row, "", "need-val", "num");
            }
        }

        VisualElement legend, legendRows; Label legendArrow;
        void BuildLegend()
        {
            legend = Box(frame, "panel", "legend");
            var head = new Button(() => { bool open = legendRows.style.display != DisplayStyle.None; Show(legendRows, !open); legendArrow.text = open ? "show" : "hide"; PlayerPrefs.SetInt("legend", open ? 0 : 1); }) { focusable = false };
            head.RemoveFromClassList("unity-button"); head.AddToClassList("legend-head"); legend.Add(head);
            Text(head, "WHAT IS WHAT", "section-name");
            legendArrow = Text(head, "hide", "dim");
            legendRows = Box(legend);
            for (int e = 0; e < 9; e++)
            {
                var row = Box(legendRows, "row", "legend-row");
                row.Add(new Glyph((Icon)e, Palette.Main[e], 21));
                Text(row, Advisor.Name((Edge)e), "bold", "legend-name").style.color = Color.Lerp(Palette.Main[e], Color.white, 0.45f);
                Text(row, Texts.Purpose((Edge)e), "dim");
            }
            bool show = PlayerPrefs.GetInt("legend", 1) == 1;
            Show(legendRows, show); legendArrow.text = show ? "hide" : "show";
        }

        // ------------------------------------------------------------ what people say

        public Action<Feed.Post> OpenPost;
        VisualElement feed, posts;
        const int Posts = 3;

        void BuildFeed()
        {
            feed = Box(frame, "feed"); feed.pickingMode = PickingMode.Ignore;
            var head = Box(feed, "row", "section");
            Text(head, "HEXFEED", "section-name"); Text(head, "what people say", "dim").style.marginLeft = 8;
            posts = Box(feed); posts.pickingMode = PickingMode.Ignore;
        }

        public void ClearFeed() => posts.Clear();

        /// Newest on top; click one to see the place it is about.
        public void Say(Feed.Post p)
        {
            var b = new VisualElement(); b.AddToClassList("panel"); b.AddToClassList("post"); b.AddToClassList("post-new");
            posts.Insert(0, b);
            var color = Color.HSVToRGB((p.Who.GetHashCode() & 255) / 255f, 0.65f, 1f);
            var row = Box(b, "row");
            var face = Text(row, p.Who.Substring(0, 1).ToUpperInvariant(), "face", "bold");
            face.style.backgroundColor = new Color(color.r * 0.45f, color.g * 0.45f, color.b * 0.45f); face.style.color = Color.Lerp(color, Color.white, 0.6f);
            Text(row, "@" + p.Who, "bold", "who").style.color = Color.Lerp(color, Color.white, 0.35f);
            Text(row, $"{p.Likes} {(p.Likes == 1 ? "like" : "likes")}", "dim", "likes");
            Text(b, p.Text, "wrap", "said");
            if (p.Need.HasValue)
            {
                var chip = Box(b, "row", "about");
                chip.Add(new Glyph(Glyph.Of(p.Need.Value), Glyph.ColorOf(p.Need.Value), 17));
                Text(chip, $"{Texts.NeedName(p.Need.Value)} {Pct(p.Value)}%", "bold").style.color = Palette.MoodColor(p.Value);
                if (!p.Happy) Text(chip, "Click to see who", "dim");
            }
            if (p.Place != null) b.RegisterCallback<ClickEvent>(e => OpenPost?.Invoke(p)); else b.pickingMode = PickingMode.Ignore;
            b.schedule.Execute(() => b.RemoveFromClassList("post-new")).StartingIn(30);
            while (posts.childCount > Posts) posts.RemoveAt(posts.childCount - 1);
            Sound.Play("message", 0.25f, p.Happy ? 1.35f : 1.05f);
        }

        // ------------------------------------------------------------ name tags in the city

        public struct NameTag { public Vector3 At; public Icon Icon; public Color Color; public string Text; public bool Small; }
        readonly List<(VisualElement box, Vector3 at, bool sign)> tags = new List<(VisualElement, Vector3, bool)>();
        readonly List<Rect> taken = new List<Rect>();
        bool spread;
        List<NameTag> tagsNow;

        /// Puts little signs on places; null removes them. The same list object is not rebuilt.
        /// With apart, signs that would cover each other move up or down; ticks and crosses stay on their side.
        public void Tags(List<NameTag> list, bool apart = false)
        {
            if (list == tagsNow) return;
            spread = apart;
            tagsNow = list;
            foreach (var t in tags) t.box.RemoveFromHierarchy();
            tags.Clear();
            if (list == null) return;
            foreach (var t in list)
            {
                var b = Box(pops, "tag"); b.pickingMode = PickingMode.Ignore;
                if (t.Small) b.AddToClassList("tag-small");
                b.style.borderTopColor = b.style.borderBottomColor = b.style.borderLeftColor = b.style.borderRightColor = t.Color;
                b.Add(new Glyph(t.Icon, t.Color, t.Small ? 17 : 20));
                if (t.Text != null) { var l = Text(b, t.Text, "bold"); l.style.marginLeft = 5; l.style.color = Color.Lerp(t.Color, Color.white, 0.55f); }
                b.style.visibility = Visibility.Hidden;
                tags.Add((b, t.At, t.Text != null));
            }
        }

        public void ShowCity(Game g)
        {
            shown = g.Report;
            gauge.Value = g.Mood; gauge.MarkDirtyRepaint();
            gaugeNum.text = Pct(g.Mood);
            verdict.text = g.Turn < 10 ? "New town" : Texts.Verdict(g.Verdict);
            verdict.style.color = Palette.MoodColor(g.Mood);
            people.text = $"{g.Report.Pop:0} people\n<color=#FFC24D>+{Game.GoalTiles} tiles at {g.NextGoal}</color>\n{g.Points} points";
            Compare(null);
        }

        /// Adds "what this move would change" next to every need; null removes it.
        public void Compare(CityReport after)
        {
            if (shown == null) return;
            for (int i = 0; i < 6; i++)
            {
                float v = shown.Needs[i];
                fills[i].style.width = Length.Percent(Mathf.Max(2f, v * 100f));
                fills[i].style.backgroundColor = Palette.MoodColor(v * 0.95f);
                string s = Pct(v) + "%";
                if (after != null)
                {
                    int d = Mathf.RoundToInt((after.Needs[i] - v) * 100f);
                    if (d != 0) s = $"<color=#{Hex(d > 0 ? Palette.Good : Palette.Bad)}>{(d > 0 ? "+" : "")}{d}</color> {s}";
                }
                values[i].text = s;
            }
            int m = after == null ? 0 : Mathf.RoundToInt((after.Mood - shown.Mood) * 100f);
            gaugeNum.text = m == 0 ? Pct(shown.Mood) : $"{Pct(shown.Mood)}<size=20><color=#{Hex(m > 0 ? Palette.Good : Palette.Bad)}>{(m > 0 ? "+" : "")}{m}</color></size>";
        }

        // ------------------------------------------------------------ right side: decide, goals, news, upgrades

        public Action<Contract> LookAtGoal;
        Contract flash; float flashUntil;

        /// Marks a goal that was just accepted, so the eye finds where the choice went.
        public void Flash(Contract c) { flash = c; flashUntil = Time.unscaledTime + 4f; }

        void Header(string text, string extra = null)
        {
            var row = Box(inbox, "row", "section");
            Text(row, text, "section-name");
            if (extra != null) Text(row, extra, "dim").style.marginLeft = 8;
        }

        static VisualElement Badge(VisualElement parent, string text, Color color)
        {
            var b = Text(parent, text, "badge", "bold");
            b.style.backgroundColor = new Color(color.r * 0.3f, color.g * 0.3f, color.b * 0.3f, 1f);
            b.style.color = Color.Lerp(color, Color.white, 0.55f);
            return b;
        }

        static readonly Color Gold = new Color(1f, 0.72f, 0.2f);

        static (Icon, Color) IconOf(Contract c)
        {
            switch (c.Goal)
            {
                case Goal.District: return ((Icon)(int)c.Type, Palette.Main[(int)c.Type]);
                case Goal.Need: return (Glyph.Of(c.Need), Glyph.ColorOf(c.Need));
                case Goal.People: return (Icon.People, Palette.Main[0]);
                case Goal.Linked: return (Icon.Maglev, Palette.Main[(int)Edge.Maglev]);
                default: return (Icon.Star, Gold);
            }
        }

        static string Size(Contract c, int now) => c.Goal == Goal.Need ? $"{now}% of {c.Target}%" : $"{now} of {c.Target}";

        public void ShowInbox(Game g)
        {
            inbox.Clear();
            int waiting = (g.ContractOffer != null ? 1 : 0) + (g.TechOffer != null ? 1 : 0);
            bool market = g.Event != null && g.Event.Kind == Happening.BlackMarket && g.Turn >= g.Event.Starts;
            if (waiting > 0 || market) Header("CHOOSE ONE", waiting + (market ? 1 : 0) > 1 ? $"{waiting + (market ? 1 : 0)} questions waiting" : "no hurry");

            if (g.ContractOffer != null)
            {
                var n = Note("Which goal do you want?", Gold, true, Icon.Star);
                Text(n, "Reach it and you earn more tiles.", "dim", "wrap");
                for (int i = 0; i < g.ContractOffer.Length; i++)
                {
                    var c = g.ContractOffer[i]; int k = i;
                    var (icon, color) = IconOf(c);
                    if (i > 0) Text(n, "or", "or", "bold");
                    var o = Box(n, "option");
                    var head = Box(o, "row"); head.Add(new Glyph(icon, color, 24));
                    Text(head, Texts.Goal(c), "bold", "wrap", "option-name");
                    if (c.Goal != Goal.People && c.Goal != Goal.Perfects) Text(o, $"Now {Size(c, c.Progress(g))}", "dim");
                    var row = Box(o, "row"); row.style.marginTop = 7;
                    Badge(row, $"+{c.Cards} tiles", Gold);
                    int have = g.Favor[(int)c.Faction];
                    var heart = Badge(row, Texts.Faction[(int)c.Faction], Palette.Factions[(int)c.Faction]); heart.style.marginLeft = 6;
                    var gap = Box(row); gap.style.flexGrow = 1;
                    Click(row, "Choose this", () => Decide(Move.Pick(MoveKind.Contract, k)), "small-btn", "take");
                    Text(o, FavorHint(c.Faction, have), "dim", "wrap", "tiny");
                }
                Click(n, "Neither, show me others later", () => Decide(Move.Pick(MoveKind.PassOffer, 0)), "small-btn", "neither");
            }
            else if (g.TechOffer != null)
            {
                var n = Note("Which upgrade do you want?", Palette.Main[(int)Edge.Science], true, Icon.Science);
                Text(n, "Your labs finished their research. It lasts for the whole game.", "dim", "wrap");
                for (int i = 0; i < g.TechOffer.Length; i++)
                {
                    int k = i;
                    if (i > 0) Text(n, "or", "or", "bold");
                    var o = Box(n, "option");
                    Text(o, Texts.TechName(g.TechOffer[i]), "bold");
                    Text(o, Texts.TechEffect(g.TechOffer[i]), "wrap", "dim");
                    var row = Box(o, "row"); row.style.justifyContent = Justify.FlexEnd;
                    Click(row, "Choose this", () => Decide(Move.Pick(MoveKind.Tech, k)), "small-btn", "take");
                }
            }

            Header("YOUR GOALS", g.Contracts.Count == 0 ? "none yet" : $"{g.Contracts.Count} of 3");
            foreach (var c in g.Contracts)
            {
                var (icon, color) = IconOf(c);
                int now = Mathf.Min(c.Progress(g), c.Target);
                bool isNew = c == flash && Time.unscaledTime < flashUntil;
                var n = Note(Texts.Goal(c), color, isNew, icon);
                if (isNew) { n.AddToClassList("note-new"); n.schedule.Execute(() => n.RemoveFromClassList("note-new")).StartingIn(3000); }
                var row = Box(n, "row"); row.style.marginTop = 6;
                var fill = Box(Box(row, "bar"), "bar-fill");
                fill.style.width = Length.Percent(100f * now / Mathf.Max(1, c.Target)); fill.style.backgroundColor = color;
                Text(row, Size(c, now), "goal-val", "num");
                var foot = Box(n, "row"); foot.style.marginTop = 6;
                Badge(foot, $"+{c.Cards} tiles", Gold);
                int left = c.Expires - g.Turn;
                var t = Text(foot, left == 1 ? "last turn" : $"{left} turns left", "dim"); t.style.marginLeft = 9;
                if (left <= 6) t.style.color = Palette.Bad;
                var goal = c;
                n.pickingMode = PickingMode.Position;
                n.RegisterCallback<PointerEnterEvent>(e => { LookAtGoal?.Invoke(goal); SideTip(Texts.Goal(goal), color, new List<string> { Texts.GoalHelp(goal), $"From {Texts.Voice[(int)goal.Faction]}." }); });
                n.RegisterCallback<PointerLeaveEvent>(e => { LookAtGoal?.Invoke(null); SideTip(null, default, null); });
            }

            if (g.Event != null)
            {
                Header("CITY NEWS");
                bool on = g.Turn >= g.Event.Starts;
                var color = g.Event.Kind == Happening.NeonFestival ? Palette.Second[0] : g.Event.Kind == Happening.BlackMarket ? Palette.Main[(int)Edge.Any] : new Color(1f, 0.45f, 0.2f);
                var n = Note(Texts.EventName(g.Event.Kind), color, market, Icon.Bolt);
                Text(n, Texts.EventEffect(g.Event, g), "wrap", "dim");
                if (market)
                {
                    Text(n, Describe(g.Event.Card), "wrap");
                    var row = Box(n, "row"); row.style.justifyContent = Justify.FlexEnd;
                    Click(row, "No deal", () => Decide(Move.Pick(MoveKind.Market, 0)), "small-btn");
                    var buy = Click(row, $"Buy for {CityEvent.Price} tiles", () => Decide(Move.Pick(MoveKind.Market, 1)), "small-btn", "take"); buy.style.marginLeft = 8;
                    if (g.Stack < CityEvent.Price) { buy.SetEnabled(false); buy.text = $"Costs {CityEvent.Price} tiles, you have {g.Stack}"; }
                }
                else Text(n, on ? Turns("Over in", g.Event.Ends - g.Turn) : Turns("Starts in", g.Event.Starts - g.Turn), "bold");
            }

            if (g.Known.Count > 0)
            {
                Header("CITY UPGRADES");
                var wrap = Box(inbox, "upgrades");
                foreach (var t in g.Known)
                {
                    var tech = t;
                    var chip = Box(wrap, "upgrade");
                    Text(chip, Texts.TechName(t));
                    chip.RegisterCallback<PointerEnterEvent>(e => SideTip(Texts.TechName(tech), Palette.Main[(int)Edge.Science], new List<string> { Texts.TechEffect(tech) }));
                    chip.RegisterCallback<PointerLeaveEvent>(e => SideTip(null, default, null));
                }
            }
        }

        /// What working for a faction leads to.
        static string FavorHint(Faction f, int have)
        {
            string who = Texts.Faction[(int)f];
            if (have + 1 < Factions.PackFavor) return $"{Factions.PackFavor} goals for {who}: stronger tiles";
            if (have + 1 == Factions.PackFavor) return $"This one unlocks stronger {who} tiles!";
            if (have + 1 < Factions.LandmarkFavor) return $"{Factions.LandmarkFavor} goals for {who}: {Texts.LandmarkName(Factions.Landmarks[(int)f])}";
            if (have + 1 == Factions.LandmarkFavor) return $"This one earns you the {Texts.LandmarkName(Factions.Landmarks[(int)f])}!";
            return $"{who} already gave you everything they have";
        }

        VisualElement sideTip;
        void SideTip(string head, Color color, List<string> lines)
        {
            if (sideTip == null) { sideTip = Box(frame, "panel", "tip", "side-tip"); sideTip.pickingMode = PickingMode.Ignore; }
            Show(sideTip, head != null);
            if (head == null) return;
            sideTip.Clear();
            Text(sideTip, head, "note-title", "wrap").style.color = Color.Lerp(color, Color.white, 0.3f);
            foreach (var l in lines) Text(sideTip, l, "tip-line");
        }

        static string Turns(string lead, int n) => $"{lead} {n} {(n == 1 ? "tile" : "tiles")}";

        VisualElement Note(string text, Color color, bool hot, Icon? icon)
        {
            var n = Box(inbox, "panel", "note");
            var edge = new Color(color.r, color.g, color.b, hot ? 0.95f : 0.4f);
            n.style.borderTopColor = n.style.borderBottomColor = n.style.borderLeftColor = n.style.borderRightColor = edge;
            if (hot) n.AddToClassList("note-hot");
            var row = Box(n, "row");
            if (icon.HasValue) { var g = new Glyph(icon.Value, color); g.style.marginRight = 9; row.Add(g); }
            var t = Text(row, text, "note-title", "wrap"); t.style.flexShrink = 1;
            if (hot) t.style.color = Color.Lerp(color, Color.white, 0.4f);
            return n;
        }

        static string Describe(Card c)
        {
            var parts = new List<string>();
            for (int e = 0; e < 9; e++) if (c.Count((Edge)e) > 0) parts.Add($"{Advisor.Name((Edge)e).ToLowerInvariant()} {c.Count((Edge)e)}");
            return "On it: " + string.Join(", ", parts);
        }

        // ------------------------------------------------------------ hand

        public void ShowHand(Game g, int selected, int rot)
        {
            hand.Clear();
            CardTip(null, null, null);
            var stack = Box(hand, "panel", "stack");
            var row = Box(stack, "row");
            row.Add(new Glyph(Icon.Cards, new Color(0.75f, 0.75f, 1f), 26));
            var num = Text(row, g.Stack.ToString(), "stack-num", "num"); num.style.marginLeft = 8;
            Text(stack, "tiles left", "dim");

            for (int i = 0; i < g.Hand.Count; i++)
            {
                var c = g.Hand[i]; int k = i;
                var card = Box(hand, "card");
                if (i == selected) card.AddToClassList("card-on");
                var img = new Image { image = art.Show(i, c, i == selected, i == selected ? rot : 0), pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
                img.AddToClassList("card-art");
                card.Add(img);
                card.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0) PickCard(k); });
                card.RegisterCallback<PointerEnterEvent>(e => CardTip(card, c, g.Mods));
                card.RegisterCallback<PointerLeaveEvent>(e => CardTip(null, null, null));
                if (c.Landmark != Landmark.None) { Text(card, Texts.LandmarkName(c.Landmark), "bold"); Tag(card, "Landmark", Palette.Main[(int)Edge.Any]); }
                else
                {
                    var chips = Box(card, "card-names"); chips.pickingMode = PickingMode.Ignore;
                    var sides = new List<int>();
                    for (int e = 0; e < 9; e++) if (c.Count((Edge)e) > 0) sides.Add(e);
                    sides.Sort((a, b) => (a >= 7 ? -1 : c.Count((Edge)a)) == (b >= 7 ? -1 : c.Count((Edge)b)) ? a - b : (b >= 7 ? -1 : c.Count((Edge)b)) - (a >= 7 ? -1 : c.Count((Edge)a)));
                    foreach (int e in sides)
                    {
                        var chip = Box(chips, "name-row"); chip.pickingMode = PickingMode.Ignore;
                        chip.Add(new Glyph((Icon)e, Palette.Main[e], 20));
                        var name = Text(chip, e < 7 ? $"{Advisor.Name((Edge)e)} {c.Count((Edge)e)}" : Advisor.Name((Edge)e), "bold");
                        name.style.color = Color.Lerp(Palette.Main[e], Color.white, 0.5f);
                    }
                    if (sides.Count > 3) chips.AddToClassList("card-names-many");
                    if (c.Brand.HasValue) Tag(card, $"{Texts.Faction[(int)c.Brand.Value]} x{c.Power:0.#}", Palette.Factions[(int)c.Brand.Value]);
                    else if (c.Fitted) Tag(card, "Made to fit", new Color(1f, 0.68f, 0.15f));
                    else if (c.Power > 1f) Tag(card, $"Black market x{c.Power:0.#}", Palette.Main[(int)Edge.Any]);
                }
                Text(card, (i + 1).ToString(), "card-key", "num");
            }
            art.Hide(g.Hand.Count);

            var tools = Box(hand, "panel", "stack");
            var swap = Click(tools, "", () => Decide(Move.Pick(MoveKind.Recycle, 0)), "small-btn");
            swap.Add(new Glyph(Icon.Recycle, new Color(0.75f, 0.75f, 1f), 20));
            Text(swap, g.CanRecycle ? "New hand" : "No tiles left").style.marginLeft = 6;
            swap.SetEnabled(g.CanRecycle);
            Text(tools, "costs 1 tile", "dim").style.marginTop = 4;
        }

        VisualElement cardTip;
        void CardTip(VisualElement card, Card c, Modifiers m)
        {
            if (cardTip == null) { cardTip = Box(frame, "panel", "tip"); cardTip.pickingMode = PickingMode.Ignore; }
            Show(cardTip, card != null);
            if (card == null) return;
            cardTip.Clear();
            Text(cardTip, "This tile brings", "note-title");
            foreach (var l in c.Landmark != Landmark.None ? new List<string> { Texts.LandmarkEffect(c.Landmark), "It fits anywhere." } : Texts.Brings(c, m)) Text(cardTip, l, "tip-line");
            if (c.Fitted) Text(cardTip, "Made for one gap in your city. Look for the golden place.", "tip-line").style.color = Gold;
            if (c.Power > 1f) Text(cardTip, $"Everything on it counts {c.Power:0.#} times.", "tip-line").style.color = Gold;
            var at = frame.WorldToLocal(card.worldBound.position);
            cardTip.style.left = at.x - 40; cardTip.style.bottom = frame.layout.height - at.y + 34; cardTip.style.top = StyleKeyword.Auto;
        }

        static void Tag(VisualElement card, string text, Color color)
        {
            var t = Text(card, text, "card-tag");
            t.style.color = Color.Lerp(color, Color.white, 0.35f);
            t.style.borderTopColor = t.style.borderBottomColor = t.style.borderLeftColor = t.style.borderRightColor = color;
        }

        public void Hint(string text) { if (hint.text == text) return; hint.text = text; Show(hint, text.Length > 0); }

        // ------------------------------------------------------------ messages

        public void Toast(string text, Color color)
        {
            while (toasts.childCount > 3) toasts.RemoveAt(0);
            var t = Text(toasts, text, "toast", "toast-new");
            t.style.borderTopColor = t.style.borderBottomColor = t.style.borderLeftColor = t.style.borderRightColor = color;
            t.schedule.Execute(() => t.RemoveFromClassList("toast-new")).StartingIn(20);
            t.schedule.Execute(() => t.style.opacity = 0f).StartingIn(3600);
            t.schedule.Execute(() => t.RemoveFromHierarchy()).StartingIn(4100);
        }

        /// Text that rises from a place in the city.
        public void Pop(string text, Vector3 at, Color color)
        {
            var l = Text(pops, text, "pop");
            l.style.color = color;
            floating.Add((l, at, Time.unscaledTime));
        }

        /// clear keeps that many pixels around the point free and puts the note on the given side of it.
        public void Tip(Vector2 screen, string head, Color color, List<string> lines, float clear = 0f, bool toLeft = false)
        {
            if (head == null) { Show(tip, false); return; }
            tip.Clear();
            Text(tip, head, "note-title", "wrap").style.color = Color.Lerp(color, Color.white, 0.3f);
            if (lines != null) foreach (var l in lines) Text(tip, l, "tip-line");
            Show(tip, true);
            var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));
            float w = root.layout.width, h = tip.layout.height;
            bool left = p.x > w * 0.7f;
            tip.style.left = left ? StyleKeyword.Auto : p.x + 26;
            tip.style.right = left ? w - p.x + 22 : (StyleLength)StyleKeyword.Auto;
            float top = p.y - h - 14;
            if (clear > 0f)
            {
                float gap = clear * root.layout.height / Screen.height, tw = tip.layout.width;
                // Stays on its side, and off the panels at the edges (about 380 wide) even when space is tight.
                float x = toLeft ? p.x - gap - tw : p.x + gap;
                tip.style.left = Mathf.Clamp(x, 380, Mathf.Max(380, w - 390 - tw));
                tip.style.right = StyleKeyword.Auto;
                top = p.y - h * 0.5f;
            }
            tip.style.top = Mathf.Clamp(top, 8, Mathf.Max(8, root.layout.height - h - 8));
        }

        /// The nearest height at which a sign of this size covers no other sign.
        float FreeY(Vector2 at, float w, float h)
        {
            Rect Spot(float y) => new Rect(at.x - w * 0.5f, y - h * 0.5f, w, h);
            bool Free(float y) { var r = Spot(y); foreach (var t in taken) if (t.Overlaps(r)) return false; return true; }
            float best = at.y;
            for (int i = 0; i < 40; i++)
            {
                float step = (i + 1) / 2 * 5f * (i % 2 == 0 ? 1f : -1f);
                if (Free(at.y + step)) { best = at.y + step; break; }
            }
            taken.Add(Spot(best));
            return best;
        }

        /// The text of the note at the pointer, or null when there is none; for tests.
        public string TipNow => tip.resolvedStyle.display == DisplayStyle.None ? null : (tip.childCount > 0 ? (tip[0] as Label)?.text : "");

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || root?.panel == null) return;
            // Old posts make room when the legend above needs it.
            if (posts.childCount > 1 && feed.worldBound.yMin < legend.worldBound.yMax + 6f) posts.RemoveAt(posts.childCount - 1);
            taken.Clear();
            for (int pass = 0; pass < 2; pass++) foreach (var (b, at, sign) in tags)
            {
                if (sign != (pass == 1)) continue;
                var s = cam.WorldToScreenPoint(at);
                var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(s.x, Screen.height - s.y));
                if (spread && b.layout.width > 0) p.y = FreeY(p, b.layout.width + 6f, b.layout.height + 4f);
                b.style.left = p.x - b.layout.width * 0.5f; b.style.top = p.y - b.layout.height * 0.5f;
                b.style.visibility = s.z > 0 && !float.IsNaN(b.layout.width) && b.layout.width > 0 ? Visibility.Visible : Visibility.Hidden;
            }
            for (int i = floating.Count - 1; i >= 0; i--)
            {
                var (l, at, born) = floating[i];
                float t = (Time.unscaledTime - born) / 1.5f;
                if (t >= 1f) { l.RemoveFromHierarchy(); floating.RemoveAt(i); continue; }
                var s = cam.WorldToScreenPoint(at + Vector3.up * (3f + t * 3f));
                var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(s.x, Screen.height - s.y));
                l.style.left = p.x - l.layout.width * 0.5f; l.style.top = p.y;
                l.style.opacity = s.z < 0 ? 0f : Mathf.Clamp01((1f - t) * 2.5f);
            }
        }

        // ------------------------------------------------------------ screens

        void BuildTitle()
        {
            title = Box(root, "screen");
            Text(title, "HEXPUNK", "logo");
            Text(title, "ONE TILE AT A TIME", "tagline");
            continueButton = Click(title, "Continue", () => Continue(), "big-btn");
            citiesButton = Click(title, "Your cities", ListCities, "big-btn");
            Click(title, "New city", () => NewGame(), "big-btn");
            Click(title, "Settings", () => { Show(pause, true); }, "big-btn");
            Click(title, "Quit", () => Quit(), "big-btn");
        }

        public struct CityFile { public string File, Verdict; public int People, Tiles; public float Mood; public DateTime Played; }
        public Func<List<CityFile>> Cities; public Action<string> OpenCity;
        Button citiesButton; VisualElement cities;

        void ListCities()
        {
            cities?.RemoveFromHierarchy();
            cities = Box(root, "screen", "shade");
            var s = Box(cities, "panel", "sheet");
            Text(s, "Your cities", "sheet-title");
            var list = new ScrollView(ScrollViewMode.Vertical) { focusable = false }; list.AddToClassList("cities"); s.Add(list);
            foreach (var c in Cities())
            {
                var b = Click(list, "", () => { Show(cities, false); OpenCity(c.File); }, "city-row");
                var row = Box(b, "row"); row.pickingMode = PickingMode.Ignore;
                Text(row, c.Verdict, "city-name").style.color = Palette.MoodColor(c.Mood);
                Text(row, $"{c.People} people, {c.Tiles} {(c.Tiles == 1 ? "tile" : "tiles")}", "bold");
                Text(b, "Played " + c.Played.ToString("d MMMM yyyy, HH:mm", System.Globalization.CultureInfo.InvariantCulture), "dim");
            }
            var foot = Box(s, "row"); foot.style.justifyContent = Justify.Center; foot.style.marginTop = 18;
            Click(foot, "Back", () => Show(cities, false), "big-btn").style.width = 230;
        }

        public void ShowTitle(bool on, bool canContinue, bool several)
        {
            Show(title, on); Show(continueButton, canContinue); Show(citiesButton, several);
            if (cities != null) Show(cities, false);
            if (on) { Show(over, false); Show(pause, false); }
        }

        VisualElement pauseGame;
        void BuildPause()
        {
            pause = Box(root, "screen", "shade");
            var s = Box(pause, "panel", "sheet");
            Text(s, "Settings", "sheet-title");
            Slide(s, "Music", "music", 0.6f); Slide(s, "Sounds", "sound", 0.8f);
            Choose(s, "Day length", "day", new[] { "2 min", "5 min", "10 min", "Stop" }, new[] { 120f, 300f, 600f, 0f }, 1);
            Choose(s, "Picture", "quality", new[] { "Fast", "Good", "Best" }, new[] { 0f, 1f, 2f }, 2);
            Choose(s, "Window", "window", new[] { "Full screen", "Window" }, new[] { 1f, 0f }, 0);
            var keys = Box(s, "keys");
            foreach (var k in new[] { ("Left click", "place the tile"), ("R, right click", "turn it"), ("1 to 4", "pick a card"), ("W A S D", "move"), ("Right drag, Q E", "look around"), ("Wheel", "zoom"), ("L", "names on or off"), ("H", "hide panels"), ("N", "next song") })
            { var r = Box(keys, "key-row"); Text(r, k.Item1, "key-name"); Text(r, k.Item2, "dim"); }
            var row = Box(s, "row"); row.style.justifyContent = Justify.Center; row.style.marginTop = 20;
            Click(row, "Back", () => { Show(pause, false); Resume(); }, "big-btn").style.width = 230;
            pauseGame = Click(row, "Save and leave", () => { Show(pause, false); ToTitle(); }, "big-btn");
            pauseGame.style.width = 230;
            Show(pause, false);
        }

        public bool PauseOpen => pause.style.display == DisplayStyle.Flex;
        public void ShowPause(bool on, bool inGame) { Show(pause, on); Show(pauseGame, inGame); }

        void Slide(VisualElement parent, string label, string key, float standard)
        {
            var row = Box(parent, "setting");
            Text(row, label);
            float v = PlayerPrefs.GetFloat(key, standard);
            var s = new Slider(0f, 1f) { value = v, focusable = false };
            s.RegisterValueChangedCallback(e => Apply(key, e.newValue));
            row.Add(s);
        }

        void Choose(VisualElement parent, string label, string key, string[] names, float[] numbers, int standard)
        {
            var row = Box(parent, "setting");
            Text(row, label);
            var seg = Box(row, "seg");
            float now = PlayerPrefs.GetFloat(key, numbers[standard]);
            var buttons = new List<Button>();
            for (int i = 0; i < names.Length; i++)
            {
                int k = i;
                var b = Click(seg, names[i], () =>
                {
                    foreach (var x in buttons) x.RemoveFromClassList("seg-on");
                    buttons[k].AddToClassList("seg-on");
                    Apply(key, numbers[k]);
                }, "small-btn");
                if (Mathf.Approximately(now, numbers[i])) b.AddToClassList("seg-on");
                buttons.Add(b);
            }
        }

        void Apply(string key, float v) { PlayerPrefs.SetFloat(key, v); Setting?.Invoke(key, v); }

        public void ShowOver(Game g)
        {
            over.Clear(); Show(over, true);
            over.style.alignItems = Align.FlexStart;
            var s = Box(over, "panel", "sheet");
            s.style.marginLeft = Length.Percent(4);
            Text(s, "Your city is", "dim").style.unityTextAlign = TextAnchor.MiddleCenter;
            var big = Text(s, g.Verdict == Verdict.Utopia ? "A UTOPIA" : g.Verdict == Verdict.Dystopia ? "A DYSTOPIA" : Texts.Verdict(g.Verdict).ToUpperInvariant(), "sheet-title");
            big.style.color = Palette.MoodColor(g.Mood);
            var line = Text(s, Texts.Ending(g.Verdict), "wrap", "dim");
            line.style.unityTextAlign = TextAnchor.MiddleCenter; line.style.marginBottom = 14;
            for (int i = 0; i < 6; i++)
            {
                var row = Box(s, "row", "need");
                row.Add(new Glyph(Glyph.Of((Need)i), Glyph.ColorOf((Need)i)));
                Text(row, Texts.NeedName((Need)i), "need-name");
                var f = Box(Box(row, "bar"), "bar-fill");
                f.style.width = Length.Percent(g.Report.Needs[i] * 100f); f.style.backgroundColor = Palette.MoodColor(g.Report.Needs[i]);
                Text(row, Pct(g.Report.Needs[i]) + "%", "need-val", "num");
            }
            void Stat(string a, string b) { var r = Box(s, "stat"); Text(r, a, "dim"); Text(r, b, "num"); }
            Box(s).style.height = 12; Stat("People", $"{g.Report.Pop:0}"); Stat("Tiles placed", g.Turn.ToString()); Stat("Perfect tiles", g.Perfects.ToString());
            Stat("Contracts done", g.ContractsDone.ToString()); Stat("Points", g.Points.ToString());
            var go = Click(s, $"Keep building  (+{Game.EncoreTiles} tiles)", () => { Show(over, false); KeepBuilding(); }, "big-btn", "big-main");
            go.style.width = Length.Percent(97); go.style.marginTop = 18;
            var buttons = Box(s, "row"); buttons.style.justifyContent = Justify.Center;
            Click(buttons, "New city", () => { Show(over, false); NewGame(); }, "big-btn").style.width = 230;
            Click(buttons, "Title", () => { Show(over, false); ToTitle(); }, "big-btn").style.width = 230;
        }

        /// Where a button with this text is on the screen; for tests with the virtual mouse.
        public Vector2? ButtonAt(string text)
        {
            Button found = null;
            root.Query<Button>().ForEach(b => { if (found == null && (b.text == text || b.Query<Label>().ToList().Exists(l => l.text == text)) && b.worldBound.width > 0 && b.enabledInHierarchy) found = b; });
            if (found == null) return null;
            var c = found.worldBound.center; float k = Screen.height / root.layout.height;
            return new Vector2(c.x * k, Screen.height - c.y * k);
        }

        public void HideAll(bool hidden) => root.style.opacity = hidden ? 0f : 1f;
    }
}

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
            Show(city, on); Show(inbox, on); Show(hand, on); Show(hintRow, on); Show(toasts, on);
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

        // ------------------------------------------------------------ inbox: things to decide on top

        public void ShowInbox(Game g)
        {
            inbox.Clear();
            if (g.ContractOffer != null)
            {
                var n = Note("Choose a contract", Palette.Main[(int)Edge.Maglev], true, Icon.Star);
                for (int i = 0; i < g.ContractOffer.Length; i++)
                {
                    var c = g.ContractOffer[i]; int k = i;
                    var b = Click(n, "", () => Decide(Move.Pick(MoveKind.Contract, k)), "choice");
                    var head = Text(b, Texts.Voice[(int)c.Faction], "bold"); head.style.color = Palette.Factions[(int)c.Faction];
                    Text(b, Texts.Goal(c), "wrap");
                    Text(b, $"+{c.Cards} tiles, {Texts.Faction[(int)c.Faction]} favor", "dim");
                }
            }
            if (g.TechOffer != null)
            {
                var n = Note("Research done: pick one", Palette.Main[(int)Edge.Science], true, Icon.Science);
                for (int i = 0; i < g.TechOffer.Length; i++)
                {
                    int k = i;
                    var b = Click(n, "", () => Decide(Move.Pick(MoveKind.Tech, k)), "choice");
                    Text(b, Texts.TechName(g.TechOffer[i]), "bold");
                    Text(b, Texts.TechEffect(g.TechOffer[i]), "wrap", "dim");
                }
            }
            if (g.Event != null)
            {
                bool on = g.Turn >= g.Event.Starts, market = g.Event.Kind == Happening.BlackMarket;
                var color = g.Event.Kind == Happening.NeonFestival ? Palette.Second[0] : market ? Palette.Main[(int)Edge.Any] : new Color(1f, 0.45f, 0.2f);
                var n = Note(Texts.EventName(g.Event.Kind), color, market && on, Icon.Bolt);
                Text(n, Texts.EventEffect(g.Event, g), "wrap");
                if (!on) Text(n, Turns("Starts in", g.Event.Starts - g.Turn), "dim");
                else if (market)
                {
                    Text(n, Describe(g.Event.Card), "wrap", "dim");
                    var buy = Click(n, $"Buy it for {CityEvent.Price} tiles", () => Decide(Move.Pick(MoveKind.Market, 1)), "choice");
                    if (g.Stack < CityEvent.Price) { buy.SetEnabled(false); buy.text = $"Costs {CityEvent.Price} tiles, your stack has {g.Stack}"; }
                    Click(n, "No deal", () => Decide(Move.Pick(MoveKind.Market, 0)), "choice");
                }
                else Text(n, Turns("Ends in", g.Event.Ends - g.Turn), "dim");
            }
            foreach (var c in g.Contracts)
            {
                var n = Note(Texts.Goal(c), Palette.Factions[(int)c.Faction], false, null);
                var row = Box(n, "row");
                row.style.marginTop = 6;
                int now = Mathf.Min(c.Progress(g), c.Target);
                var fill = Box(Box(row, "bar"), "bar-fill");
                fill.style.width = Length.Percent(100f * now / Mathf.Max(1, c.Target));
                fill.style.backgroundColor = Palette.Factions[(int)c.Faction];
                Text(row, $"{now}/{c.Target}", "need-val", "num");
                Text(n, $"{Texts.Faction[(int)c.Faction]}: +{c.Cards} tiles. Ends in {c.Expires - g.Turn}", "dim");
            }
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
                if (c.Landmark != Landmark.None) { Text(card, Texts.LandmarkName(c.Landmark), "bold"); Tag(card, "Landmark", Palette.Main[(int)Edge.Any]); }
                else
                {
                    var chips = Box(card, "card-chips"); chips.pickingMode = PickingMode.Ignore;
                    for (int e = 0; e < 9; e++)
                    {
                        int n = c.Count((Edge)e);
                        if (n == 0) continue;
                        var chip = Box(chips, "chip"); chip.pickingMode = PickingMode.Ignore;
                        chip.Add(new Glyph((Icon)e, Palette.Main[e], 21));
                        if (e < 7) Text(chip, n.ToString(), "num").style.marginLeft = 4;
                    }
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

        public void Tip(Vector2 screen, string head, Color color, List<string> lines)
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
            tip.style.top = Mathf.Clamp(p.y - h - 14, 8, Mathf.Max(8, root.layout.height - h - 8));
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || root?.panel == null) return;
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
            Click(title, "New city", () => NewGame(), "big-btn");
            Click(title, "Settings", () => { Show(pause, true); }, "big-btn");
            Click(title, "Quit", () => Quit(), "big-btn");
        }

        public void ShowTitle(bool on, bool canContinue)
        {
            Show(title, on); Show(continueButton, canContinue);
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
            foreach (var k in new[] { ("Left click", "place the tile"), ("R, right click", "turn it"), ("1 to 4", "pick a card"), ("W A S D", "move"), ("Right drag, Q E", "look around"), ("Wheel", "zoom"), ("H", "hide panels"), ("N", "next song") })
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

        public void HideAll(bool hidden) => root.style.opacity = hidden ? 0f : 1f;
    }
}

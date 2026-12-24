using System;
using System.Collections.Generic;
using System.IO;
using Hexpunk.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Hexpunk.View
{
    /// Starts everything and connects the rules, the picture, the sound and the player.
    public sealed class Main : MonoBehaviour
    {
        public TileKit Kit;
        public Shader CityShader, HoloShader, SkyShader, SeaShader, RainShader, GlowShader;
        public PanelSettings Panel;
        public StyleSheet Style;

        /// Seconds since the game started, shared with the shaders.
        public static float Clock { get; private set; }
        public static float ViewYaw { get; private set; }

        enum Mode { Title, Play, Over }
        Mode mode;
        Game game;
        CityView view; Life life; Atmosphere air; CameraRig rig; Hud hud; Sound sound; CardArt art;
        Pilot pilot; float pilotNext;
        int selected = -1, rot;
        Core.Hex hover; bool hovering, hidden;
        CityReport preview; Card previewCard; Core.Hex previewAt; int previewRot = -1;
        District tipDistrict;

        // Every city has its own file, so a new one never replaces an old one.
        static string SaveName => Shots.Active ? "test-city" : "city";
        string cityFile;

        void Awake()
        {
            Clock = 0f;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 1;
            var city = new Material(CityShader); var holo = new Material(HoloShader);
            var mesher = new TileMesher(Kit);

            var cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.fieldOfView = 34f; cam.nearClipPlane = 0.5f; cam.farClipPlane = 900f; cam.allowHDR = true;
            cam.gameObject.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.requiresDepthTexture = true;

            view = Child<CityView>("City"); view.Setup(mesher, city, holo);
            life = Child<Life>("Life"); life.Setup(Kit, city, holo);
            air = Child<Atmosphere>("Atmosphere"); air.Setup(cam, SkyShader, SeaShader, RainShader, GlowShader);
            Child<Horizon>("Horizon").Setup(Kit, city, holo, cam);
            rig = Child<CameraRig>("Camera rig"); rig.Cam = cam;
            sound = Child<Sound>("Sound");
            art = Child<CardArt>("Cards"); art.Setup(mesher, city, holo);
            hud = Child<Hud>("Interface"); hud.Setup(art, Panel, Style);

            hud.PickCard = i => Select(selected == i ? -1 : i);
            hud.Decide = Do;
            hud.NewGame = NewCity;
            hud.Cities = Cities;
            hud.OpenCity = LoadSaved;
            hud.Continue = ContinueSaved;
            hud.KeepBuilding = KeepBuilding;
            hud.LookAtGoal = LookAtGoal;
            hud.OpenPost = p => { rig.Target = Middle(p.Place); rig.Zoom = Mathf.Min(rig.Zoom, 42f); view.Highlight(new HashSet<Tile>(p.Place.Tiles)); goalShown = true; showUntil = Clock + 3.5f; };
            hud.Resume = () => { };
            hud.ToTitle = Title;
            hud.Quit = Application.Quit;
            hud.Setting = Setting;
            view.Landed = at => { air.Shockwave(at, new Color(0.3f, 1f, 0.9f)); Sound.Play("place", 0.9f, UnityEngine.Random.Range(0.94f, 1.06f)); };
            foreach (var k in new[] { ("day", 300f), ("quality", 2f) }) Setting(k.Item1, PlayerPrefs.GetFloat(k.Item1, k.Item2));
            Title();
        }

        T Child<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }

        void Setting(string key, float v)
        {
            switch (key)
            {
                case "music": case "sound": sound.SetLevel(key, v); break;
                case "day": air.ClockRuns = v > 0f; if (v > 0f) air.DaySeconds = v; break;
                case "quality":
                    if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset p)
                    {
                        p.renderScale = v < 0.5f ? 0.7f : v < 1.5f ? 0.85f : 1f;
                        p.shadowDistance = v < 0.5f ? 90f : 220f;
                    }
                    break;
                case "window":
                    if (v > 0.5f) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
                    else Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
                    break;
            }
        }

        // ------------------------------------------------------------ modes

        public void Title()
        {
            if (mode == Mode.Play) Save();
            mode = Mode.Title;
            hud.Playing(false);
            var saved = SavedCities();
            hud.ShowTitle(true, saved.Count > 0, saved.Count > 1);
            // Behind the title a city builds itself.
            Attach(new Game((ulong)UnityEngine.Random.Range(1, 9999)));
            pilot = new Pilot(7);
            for (int i = 0; i < 90 && !game.Over && (i < 55 || game.Event != null); i++) game.Do(pilot.Next(game));
            view.ShowAll(game); Refresh();
            rig.Locked = true; rig.Tilt = 1f; rig.Shift = 0f; rig.Spin = 0f; rig.Zoom = 74f; rig.Yaw = -14f; rig.Target = Vector3.zero; rig.Snap();
        }

        void Attach(Game g)
        {
            game = g; preview = null; previewRot = -1; tipDistrict = null;
            view.Clear(); life.Clear(); air.Clear();
            view.ShowAll(g);
            Select(-1);
        }

        public void Begin(Game g, string file = null)
        {
            cityFile = file;
            mode = Mode.Play; pilot = null;
            hud.ShowTitle(false, false, false); hud.Playing(true);
            Attach(g); Refresh();
            hud.ClearFeed(); feed.Clear();
            rig.Locked = false; rig.Spin = 0f; rig.Tilt = 0f; rig.Shift = 0f; rig.Frame(view.Extent); rig.Zoom = Mathf.Min(rig.Zoom, 60f);
            Select(0);
            if (g.Over) Finish();
        }

        /// Shows in the city what a goal is about.
        void LookAtGoal(Contract c)
        {
            goalShown = c != null;
            HashSet<Tile> tiles = null;
            if (c != null && (c.Goal == Goal.District || c.Goal == Goal.Linked))
            {
                District best = null;
                tiles = new HashSet<Tile>();
                foreach (var d in game.Report.Districts)
                {
                    if (c.Goal == Goal.Linked) { if (d.Type == Edge.Habitat && d.OnMaglev) tiles.UnionWith(d.Tiles); }
                    else if (d.Type == c.Type && (best == null || d.Size > best.Size)) best = d;
                }
                if (best != null) tiles.UnionWith(best.Tiles);
            }
            view.Highlight(tiles);
        }

        // ------------------------------------------------------------ name tags

        bool goalShown, names = true; float showUntil = -1f;
        readonly Feed feed = new Feed();

        static Vector3 Middle(District d)
        {
            var m = Vector3.zero;
            foreach (var t in d.Tiles) m += Layout.World(t.Pos);
            return m / d.Tiles.Count;
        }

        List<Hud.NameTag> cityTags, tileTags;
        Card tagCard; Core.Hex tagAt; int tagRot = -1;

        /// One sign per district that is big enough to matter, on its most central tile.
        void NameDistricts()
        {
            cityTags = new List<Hud.NameTag>();
            var all = new List<District>(game.Report.Districts);
            all.Sort((a, b) => b.Size - a.Size);
            foreach (var d in all)
            {
                if (d.Size < 3 || cityTags.Count >= 46) break;
                var mid = Vector3.zero;
                foreach (var t in d.Tiles) mid += Layout.World(t.Pos);
                mid /= d.Tiles.Count;
                Tile best = d.Tiles[0]; float near = float.MaxValue;
                foreach (var t in d.Tiles) { float q = (Layout.World(t.Pos) - mid).sqrMagnitude; if (q < near) { near = q; best = t; } }
                var side = Vector3.zero;
                for (int k = 0; k < 6; k++) if (best.At(k) == d.Type) side += Layout.Dir(k);
                bool small = d.Size < 7;
                cityTags.Add(new Hud.NameTag
                {
                    At = Layout.World(best.Pos) + Vector3.ClampMagnitude(side, 1f) * 2.4f + Vector3.up * (3.4f + d.Level * 2.4f),
                    Icon = (Icon)(int)d.Type, Color = Palette.Main[(int)d.Type], Small = small, Text = small ? null : $"{Advisor.Name(d.Type)} {d.Size}",
                });
            }
        }

        /// Names on the tile in the hand, and a tick or cross on each side that touches the city.
        void NameTile(Card card, Core.Hex at, int turn)
        {
            if (tagCard == card && tagAt.Equals(at) && tagRot == turn && tileTags != null) { hud.Tags(tileTags, true); return; }
            tagCard = card; tagAt = at; tagRot = turn;
            tileTags = new List<Hud.NameTag>();
            var center = Layout.World(at) + Vector3.up * 0.8f;
            var done = new bool[6];
            int same = 1;
            while (same < 6 && card.E[same] == card.E[0]) same++;
            for (int d = 0; d < 6 && card.Landmark == Landmark.None; d++)
            {
                var e = card.At(d, turn);
                if (done[d] || (same < 6 && card.At((d + 5) % 6, turn) == e)) continue;
                int n = 0;
                while (n < 6 && !done[(d + n) % 6] && card.At((d + n) % 6, turn) == e) { done[(d + n) % 6] = true; n++; }
                if (Edges.IsTransport(e))
                {
                    // One sign in the middle is enough, however many sides the line has.
                    if (tileTags.Exists(t => t.Icon == (Icon)(int)e)) continue;
                    tileTags.Add(new Hud.NameTag { At = center + Vector3.up * (e == Edge.Maglev ? 3.6f : 0.4f), Icon = (Icon)(int)e, Color = Palette.Main[(int)e], Text = Advisor.Name(e) });
                    continue;
                }
                var dir = n == 6 ? Vector3.zero : Layout.Dir(d + (n - 1) * 0.5f);
                tileTags.Add(new Hud.NameTag { At = center + dir * 2.5f + Vector3.up * 2.2f, Icon = (Icon)(int)e, Color = Palette.Main[(int)e], Text = Advisor.Name(e) });
            }
            for (int d = 0; d < 6; d++)
            {
                var other = game.Board.Get(at.Neighbor(d));
                if (other == null) continue;
                Edge mine = card.At(d, turn), theirs = other.At((d + 3) % 6);
                bool match = Edges.Matches(mine, theirs);
                tileTags.Add(new Hud.NameTag
                {
                    At = center + Layout.Dir(d) * (Layout.Inner + 0.1f), Icon = match ? Icon.Check : Icon.Cross, Small = true,
                    Color = match ? Palette.Good : Edges.Allowed(mine, theirs) ? new Color(1f, 0.62f, 0.2f) : Palette.Bad,
                });
            }
            hud.Tags(tileTags, true);
        }

        /// Files of all cities this version can open, the last played first.
        List<string> SavedCities()
        {
            var all = new List<string>();
            try
            {
                foreach (var f in Directory.GetFiles(Application.persistentDataPath, SaveName + "*.txt"))
                    if (Game.CanLoad(File.ReadAllText(f))) all.Add(f);
                all.Sort((a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("HEXPUNK could not list the saves: " + e.Message); }
            return all;
        }

        /// What the list of cities shows, the last played first.
        List<Hud.CityFile> Cities()
        {
            var list = new List<Hud.CityFile>();
            foreach (var f in SavedCities())
            {
                try
                {
                    var g = Game.Load(File.ReadAllText(f));
                    list.Add(new Hud.CityFile { File = f, People = (int)g.Report.Pop, Tiles = g.Board.Tiles.Count, Mood = g.Mood, Verdict = g.Turn < 10 ? "New town" : Texts.Verdict(g.Verdict), Played = File.GetLastWriteTime(f) });
                }
                catch (Exception e) { Debug.LogWarning($"HEXPUNK skipped a save: {Path.GetFileName(f)}: {e.Message}"); }
            }
            return list;
        }

        void NewCity()
        {
            bool others = SavedCities().Count > 0;
            Begin(new Game((ulong)DateTime.Now.Ticks));
            if (others) hud.Toast("A new town! Your other cities are safe in the title menu.", Palette.Main[(int)Edge.Maglev]);
        }

        /// After the verdict: more tiles, same city.
        void KeepBuilding()
        {
            game.Do(Move.Pick(MoveKind.KeepBuilding, 0));
            Begin(game, cityFile);
            Save();
            hud.Toast($"{Game.EncoreTiles} more tiles. The city goes on!", Palette.Main[(int)Edge.Maglev]);
        }

        void LoadSaved(string file)
        {
            try { Begin(Game.Load(File.ReadAllText(file)), file); }
            catch (Exception e) { Debug.LogWarning("HEXPUNK could not read the save: " + e.Message); hud.Toast("The saved city could not be read", Palette.Bad); }
        }

        void Save()
        {
            if (game == null || mode == Mode.Title || game.MoveCount == 0) return;   // nothing built yet, nothing to keep
            cityFile ??= Path.Combine(Application.persistentDataPath, $"{SaveName}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.txt");
            // Written beside the old save first, so a crash halfway never costs the city.
            string half = cityFile + ".new";
            File.WriteAllText(half, game.Save());
            if (File.Exists(cityFile)) File.Replace(half, cityFile, null); else File.Move(half, cityFile);
        }

        void Refresh()
        {
            view.Refresh(game); life.Refresh(game); air.Refresh(game);
            sound.SetMood(game.Mood);
            Sound.RainLevel = game.Mood < 0.53f || (game.Event != null && game.Turn >= game.Event.Starts && (game.Event.Kind == Happening.AcidRain || game.Event.Kind == Happening.DataStorm)) ? 1f : 0f;
            rig.Limits = view.Extent;
            if (mode == Mode.Title) return;
            NameDistricts(); tileTags = null;
            hud.ShowCity(game); hud.ShowInbox(game); hud.ShowHand(game, selected, rot);
        }

        void Finish()
        {
            mode = Mode.Over;
            Select(-1);
            hud.Playing(false); hud.ShowOver(game);
            rig.Locked = true; rig.Tilt = 1f; rig.Shift = 0.15f; rig.Spin = 5f; rig.Frame(view.Extent, 0.8f * Mathf.Lerp(1f, 0.62f, Mathf.InverseLerp(1.8f, 3.5f, rig.Cam.aspect)));
            Sound.Play(game.Mood > 0.6f ? "finale" : "event", 0.9f);
        }

        // ------------------------------------------------------------ playing

        void Select(int slot)
        {
            selected = game != null && slot >= 0 && slot < game.Hand.Count ? slot : -1;
            preview = null; previewRot = -1;
            if (selected < 0) { view.ShowGhost(null, default, 0, false, false); view.ShowSockets(game.Board, null); }
            else view.ShowSockets(game.Board, game.Hand[selected]);
            if (mode == Mode.Play) { hud.ShowHand(game, selected, rot); if (slot >= 0) Sound.Play("click", 0.5f, 1.15f); }
        }

        void Turn(int by)
        {
            rot = (rot + by + 6) % 6;
            Sound.Play("turn", 0.55f, by > 0 ? 1.05f : 0.95f);
            hud.ShowHand(game, selected, rot);
        }

        public void Do(Move m)
        {
            int count = game.Board.Tiles.Count, moves = game.MoveCount;
            var news = game.Do(m);
            if (game.MoveCount == moves) return;
            if (game.Board.Tiles.Count > count) view.Add(game, game.Board.Tiles[count], true);
            if (mode == Mode.Title) { Refresh(); return; }
            Tell(news);
            if (m.Kind == MoveKind.PassOffer) hud.Toast("Fine, two other goals will come up in a few turns", new Color(0.6f, 0.6f, 0.75f));
            if (m.Kind == MoveKind.Contract)
            {
                var taken = game.Contracts[game.Contracts.Count - 1];
                hud.Flash(taken);
                hud.Toast($"New goal: {Texts.Goal(taken)}. It pays {taken.Cards} tiles.", new Color(1f, 0.72f, 0.2f));
                Sound.Play("contract", 0.6f, 1.2f);
            }
            // Keep playing the same slot; most of the time that is the freshly drawn card.
            int slot = m.Kind == MoveKind.Place ? Mathf.Min(m.Choice, game.Hand.Count - 1) : selected;
            Refresh();
            if (game.Over) { Save(); Finish(); return; }
            Select(slot);
            if (m.Kind == MoveKind.Place && feed.Next(game, news) is Feed.Post post) hud.Say(post);
            Save();
        }

        void Tell(List<News> news)
        {
            foreach (var n in news)
            {
                var at = Layout.World(n.Pos);
                switch (n.Kind)
                {
                    case NewsKind.Placed: if (n.Value > 0) hud.Pop("+" + n.Value, at, new Color(0.75f, 0.95f, 1f)); break;
                    case NewsKind.Perfect:
                        hud.Pop(n.Value == 0 ? "Perfect!" : $"PERFECT  +{n.Value} {(n.Value == 1 ? "tile" : "tiles")}", at + Vector3.up * 1.5f, new Color(1f, 0.85f, 0.3f));
                        air.Burst(at + Vector3.up * 2f, new Color(1f, 0.8f, 0.25f), 90, 7f); Sound.Play("perfect", 0.8f); break;
                    case NewsKind.Enclosed:
                        hud.Pop("Closed in  +1 tile", at + Vector3.up * 1.2f, Palette.Good);
                        air.Shockwave(at, Palette.Good, 90); Sound.Play("perfect", 0.6f, 1.2f); break;
                    case NewsKind.Milestone:
                        hud.Toast($"{n.Value} people live here now: +{Game.GoalTiles} tiles", new Color(1f, 0.75f, 0.3f)); Sound.Play("contract", 0.8f, 0.9f); break;
                    case NewsKind.ContractOffer: Sound.Play("message", 0.6f); break;
                    case NewsKind.ContractDone:
                        hud.Toast($"Goal reached! {Texts.Goal(n.Contract)}: +{n.Value} tiles", Palette.Factions[(int)n.Faction]);
                        air.Burst(Layout.World(game.Board.Tiles[game.Board.Tiles.Count - 1].Pos) + Vector3.up * 9f, Palette.Factions[(int)n.Faction], 160, 9f, 0.5f, 1.6f); Sound.Play("contract", 0.9f); break;
                    case NewsKind.ContractExpired: hud.Toast($"Out of time: {Texts.Goal(n.Contract)}", new Color(0.6f, 0.6f, 0.7f)); break;
                    case NewsKind.FavorPack: hud.Toast($"{Texts.Faction[(int)n.Faction]} tiles join your stack, with 50% more output", Palette.Factions[(int)n.Faction]); break;
                    case NewsKind.LandmarkCard: hud.Toast($"{Texts.Voice[(int)n.Faction]} gives you the {Texts.LandmarkName(Factions.Landmarks[(int)n.Faction])}", Palette.Factions[(int)n.Faction]); Sound.Play("finale", 0.7f); break;
                    case NewsKind.TechOffer: Sound.Play("message", 0.7f, 1.2f); break;
                    case NewsKind.TechGained: hud.Toast($"Upgrade active: {Texts.TechName(n.Tech)}. {Texts.TechEffect(n.Tech)}", Palette.Main[(int)Edge.Science]); Sound.Play("contract", 0.7f, 1.15f); break;
                    case NewsKind.EventAnnounced: hud.Toast($"{Texts.EventName(n.Event.Kind)} in 3 tiles", new Color(1f, 0.6f, 0.25f)); Sound.Play("message", 0.7f, 0.8f); break;
                    case NewsKind.EventStarted: hud.Toast($"{Texts.EventName(n.Event.Kind)} begins", new Color(1f, 0.45f, 0.2f)); Sound.Play("event", 0.8f); break;
                    case NewsKind.EventEnded: if (n.Event.Kind != Happening.BlackMarket) hud.Toast($"{Texts.EventName(n.Event.Kind)} is over", new Color(0.5f, 0.8f, 0.8f)); break;
                    case NewsKind.LevelUp: hud.Pop("Growing up!", at + Vector3.up * 2f, new Color(0.8f, 0.7f, 1f)); Sound.Play("grow", 0.7f); break;
                    case NewsKind.LevelDown: hud.Pop("Running down", at + Vector3.up * 2f, Palette.Bad); break;
                }
            }
        }

        // ------------------------------------------------------------ input

        void Update()
        {
            Clock += Time.deltaTime;
            if (showUntil > 0f && Clock > showUntil) { showUntil = -1f; goalShown = false; view.Highlight(null); }
            var kb = Keyboard.current; var mouse = Mouse.current;
            Vector2 pointer = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            bool overUi = mouse != null && hud.PointerOver(pointer);
            if (mode == Mode.Title) rig.Yaw = -14f + Mathf.Sin(Clock * 0.06f) * 16f;      // keeps the sun in view
            rig.Tick(overUi || hud.Blocking);
            ViewYaw = rig.Yaw;

            if (mode == Mode.Title && pilot != null && Clock > pilotNext)
            {
                pilotNext = Clock + 1.6f;
                if (game.Over || game.Turn > 170) { Title(); return; }
                Do(pilot.Next(game));
            }
            if ((Shots.Active && !Shots.Hands) || mode != Mode.Play) { if (mode == Mode.Play) { if (Shots.Aim != null) Shots.Aim(); else Aim(false, pointer, false); } rig.EndFrame(); return; }

            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    if (hud.PauseOpen) hud.ShowPause(false, true);
                    else if (selected >= 0) Select(-1);
                    else hud.ShowPause(true, true);
                }
                if (kb.nKey.wasPressedThisFrame) Sound.Skip();
                if (kb.lKey.wasPressedThisFrame) names = !names;
                if (kb.hKey.wasPressedThisFrame) { hidden = !hidden; hud.HideAll(hidden); }
                for (int i = 0; i < 6; i++) if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame && i < game.Hand.Count) Select(i);
                if (selected >= 0 && kb.rKey.wasPressedThisFrame) Turn(kb.shiftKey.isPressed ? -1 : 1);
            }
            bool free = mouse != null && !overUi && !hud.Blocking && Application.isFocused;
            Aim(free, pointer, free && mouse.leftButton.wasPressedThisFrame);
            if (free && selected >= 0 && mouse.rightButton.wasReleasedThisFrame && !rig.Orbiting) Turn(1);
            rig.EndFrame();
        }

        /// Everything that depends on the hex under the pointer.
        public void Aim(bool active, Vector2 pointer, bool click)
        {
            hovering = false;
            if (active)
            {
                var ray = rig.Cam.ScreenPointToRay(pointer);
                if (ray.direction.y < -0.01f) { hover = Layout.At(ray.origin - ray.direction * (ray.origin.y / ray.direction.y)); hovering = true; }
            }
            Point(pointer, click);
        }

        public void Point(Core.Hex at, int slot, int turn) { if (selected != slot || rot != turn) { Select(slot); rot = turn; hud.ShowHand(game, selected, rot); } hover = at; hovering = true; Point(new Vector2(Screen.width * 0.5f, Screen.height * 0.55f), false); }

        void Point(Vector2 pointer, bool click)
        {
            var tile = hovering ? game.Board.Get(hover) : null;
            if (selected >= 0 && hovering && tile == null && game.Board.Frontier.Contains(hover))
            {
                var card = game.Hand[selected];
                var fit = game.Board.Check(card, hover, rot);
                view.ShowGhost(card, hover, rot, fit.Legal, fit.Perfect);
                NameTile(card, hover, rot);
                Describe(null, pointer);
                if (!fit.Legal) { Refuse(card, fit, pointer); hud.Compare(null); preview = null; if (click) Sound.Play("no", 0.6f); return; }
                hud.Tip(pointer, null, default, null);   // it fits now: no old refusal in the way
                if (preview == null || previewCard != card || !previewAt.Equals(hover) || previewRot != rot)
                {
                    preview = game.Preview(card, hover, rot);
                    previewCard = card; previewAt = hover; previewRot = rot;
                }
                hud.Compare(preview);
                hud.Hint(fit.Perfect ? (Game.PerfectTiles(fit.Neighbors) is var gift && gift > 0 ? $"Perfect fit: +{gift} {(gift == 1 ? "tile" : "tiles")}" : "Every side matches. With 3 or more neighbors it earns a tile.") : fit.Neighbors == 1 ? (fit.Matches == 1 ? "This side matches" : "This side does not match, which is allowed") : $"{fit.Matches} of {fit.Neighbors} sides match");
                if (click) Do(Move.Place(selected, hover, rot));
                return;
            }
            view.ShowGhost(null, default, 0, false, false);
            hud.Tags(names ? cityTags : null);
            if (preview != null) { hud.Compare(null); preview = null; }
            hud.Hint(selected >= 0 ? Lesson() : "Pick a card below, or point at the city to see how people are doing.");
            Describe(tile, pointer);
        }

        /// One thing to learn per tile, while the city is new.
        string Lesson()
        {
            switch (game.Turn)
            {
                case 0: return "Pick one of the glowing places. R or right click turns the tile.";
                case 1: return "Same colors side by side grow into one district. Roads must meet roads, maglev must meet maglev.";
                case 2: return "Homes want jobs, food, goods, fun, green and transit nearby. Point at them to see what they miss.";
                case 3: return "Industry next to homes makes smog. Parks next to homes make everybody happy.";
                case 4: return "Golden places are perfect fits: match every side of 3 or more neighbors to earn tiles.";
                case 5: return "Too far to walk? Districts on the same road or maglev line reach each other.";
                case 6: return "Goals on the right, new people and perfect fits all earn tiles. Play well and the city never has to end.";
                case 7: return "Stations join roads and maglev, so people can change between them.";
                default: return "Pick one of the glowing places. R turns the tile.";
            }
        }

        /// Says what blocks the tile and what to try instead.
        void Refuse(Card card, Fit fit, Vector2 pointer)
        {
            var other = game.Board.Get(hover.Neighbor(fit.Side));
            Edge mine = card.At(fit.Side, rot), theirs = other.At((fit.Side + 3) % 6);
            var line = Edges.IsTransport(mine) ? mine : theirs; var hit = line.Equals(mine) ? theirs : mine;
            int turns = 0, spots = 0;
            for (int r = 0; r < 6; r++) if (game.Board.Check(card, hover, r).Legal) turns++;
            foreach (var h in game.Board.Frontier) for (int r = 0; r < 6; r++) if (game.Board.Check(card, h, r).Legal) { spots++; break; }
            // Beside the tile, on the side with less city, so that the line to connect to stays in view.
            Vector3 mid = Layout.World(hover); var on = rig.Cam.WorldToScreenPoint(mid); float lean = 0;
            for (int k = 0; k < 6; k++) if (game.Board.Get(hover.Neighbor(k)) != null) lean += rig.Cam.WorldToScreenPoint(Layout.World(hover.Neighbor(k))).x - on.x;
            float clear = Mathf.Abs(rig.Cam.WorldToScreenPoint(mid + rig.Cam.transform.right * Layout.Size).x - on.x) * 1.3f;
            hud.Tip(on, $"The {Advisor.Name(line).ToLowerInvariant()} would run into {(Edges.IsTransport(hit) ? "a " : "")}{Advisor.Name(hit).ToLowerInvariant()}", Palette.Bad, new List<string>
            {
                $"{Advisor.Name(line)} has to connect to {Advisor.Name(line).ToLowerInvariant()}.",
                turns > 0 ? $"Turn it with R: {turns} of 6 directions fit here." : spots > 0 ? $"It fits in {spots} other {(spots == 1 ? "place" : "places")}, shown brighter." : "It fits nowhere right now. Try another card or a new hand.",
            }, clear, lean > 0);
            hud.Hint("");
        }

        void Describe(Tile tile, Vector2 pointer)
        {
            District d = null;
            if (tile != null && tile.Card.Landmark == Landmark.None)
            {
                // The side of the hex under the pointer decides which district is meant.
                var ray = rig.Cam.ScreenPointToRay(pointer);
                var p = ray.origin - ray.direction * (ray.origin.y / ray.direction.y) - Layout.World(tile.Pos);
                int side = ((int)Mathf.Round(-Mathf.Atan2(p.z, p.x) / (Mathf.PI / 3f)) % 6 + 6) % 6;
                for (int k = 0; k < 6 && d == null; k++)
                {
                    var e = tile.At((side + (k % 2 == 0 ? k / 2 : 6 - (k + 1) / 2)) % 6);
                    if (Edges.IsDistrict(e)) d = game.Report.ByTile[tile.Index, (int)e];
                }
            }
            if (goalShown) return;
            if (d != tipDistrict) { tipDistrict = d; view.Highlight(d != null ? new HashSet<Tile>(d.Tiles) : null); }
            if (tile == null) { if (!(selected >= 0 && hovering && game.Board.Frontier.Contains(hover))) hud.Tip(pointer, null, default, null); return; }
            if (tile.Card.Landmark != Landmark.None)
            {
                hud.Tip(pointer, Texts.LandmarkName(tile.Card.Landmark), Palette.Main[(int)Edge.Any], new List<string> { Texts.LandmarkEffect(tile.Card.Landmark), "Roads and maglev lines meet here." });
                return;
            }
            if (d == null) return;
            var lines = new List<string>();
            string level = d.Level == 0 ? "" : $", level {d.Level + 1}";
            if (d.Type == Edge.Habitat)
            {
                lines.Add($"{d.Pop:0} people, room for {d.Capacity:0}. Mood {d.Happiness * 100f:0}%.");
                for (int i = 0; i < 6; i++)
                {
                    var why = Advisor.Why(game, d, (Need)i);
                    if (why != null) lines.Add($"<color=#FF8F7A>{Texts.NeedName((Need)i)} {d.Needs[i] * 100f:0}%</color>  {why}");
                }
                if (d.Smog > 0.04f) lines.Add($"<color=#FF8F7A>Smog -{d.Smog * 100f:0}</color>  Industry next door. Parks clear the air.");
                if (d.Clutter > 0.06f) lines.Add($"<color=#FF8F7A>Noise -{d.Clutter * 100f:0}</color>  Too many homes border something else.");
                if (lines.Count == 1) lines.Add("<color=#66FFB0>Everything they need is close by.</color>");
            }
            else
            {
                if (d.Dark) lines.Add("<color=#FF8F7A>Blackout: nothing works here right now.</color>");
                else if (d.Type != Edge.Science) lines.Add($"{Mathf.RoundToInt(d.Usage * 100f)}% of what it offers is used.");
                else lines.Add($"Adds {d.Strength * Tuning.LevelOutput[d.Level]:0} research per tile you place.");
                if (d.Usage > 0.97f && d.Type != Edge.Science) lines.Add("It is at its limit: more of these would help.");
            }
            int next = d.Level + 1;
            if (next <= game.Mods.MaxLevel) lines.Add($"<color=#B9A8FF>Level {next + 1} needs size {Tuning.LevelSize[next]}{(d.Type == Edge.Habitat ? $" and mood {Tuning.LevelMood[next] * 100f:0}%" : " and enough visitors")}.</color>");
            hud.Tip(pointer, $"{Advisor.Name(d.Type)}, size {d.Size}{level}", Palette.Main[(int)d.Type], lines);
        }

        // ------------------------------------------------------------ for automatic pictures

        public Game Current => game;
        public string LifeLine() => life.Count();
        public void ContinueSaved() { var all = SavedCities(); if (all.Count > 0) LoadSaved(all[0]); }
        public string StateLine() => $"tip [{hud.TipNow}] {mode} turn {game.Turn} stack {game.Stack} hand {game.Hand.Count} selected {selected + 1} turned {rot} zoom {rig.Zoom:0} yaw {rig.Yaw:0} contracts {game.Contracts.Count} pause {hud.PauseOpen} focus {Application.isFocused}";
        public Atmosphere Air => air;
        public CameraRig Rig => rig;
        public Hud Interface => hud;
        public CityView View => view;
    }
}

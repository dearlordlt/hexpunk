using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hexpunk.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Hexpunk.View
{
    /// Test driver. Plays by itself and saves pictures, following steps from the command line:
    ///   -hexscript "begin 5;play 40;hour 21;zoom 45;yaw 30;wait 2;shot /path/a.png;aim;quit"
    public sealed class Shots : MonoBehaviour
    {
        public static bool Active { get; private set; }
        /// True while the script plays with a virtual mouse and keyboard, through the same code as a person.
        public static bool Hands { get; private set; }
        Mouse mouse; Keyboard keys; Vector2 at;

        void MouseState(int buttons, float wheel = 0f)
        {
            var s = new MouseState { position = at, scroll = new Vector2(0, wheel) };
            if ((buttons & 1) != 0) s = s.WithButton(MouseButton.Left);
            if ((buttons & 2) != 0) s = s.WithButton(MouseButton.Right);
            InputSystem.QueueStateEvent(mouse, s);
        }

        /// Holds a card over a place, every frame.
        public static Action Aim;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Look()
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "-hexscript");
            Active = i >= 0 && i + 1 < a.Length;
            if (!Active) return;
            AudioListener.volume = 0f;
            var go = new GameObject("Shots");
            DontDestroyOnLoad(go);
            go.AddComponent<Shots>().StartCoroutine(go.GetComponent<Shots>().Run(a[i + 1]));
        }

        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        IEnumerator Run(string script)
        {
            yield return null; yield return null;
            var main = FindAnyObjectByType<Main>();
            var pilot = new Pilot(3);
            foreach (var step in script.Split(';'))
            {
                var p = step.Trim().Split(' ');
                switch (p[0])
                {
                    case "begin": main.Begin(new Game(ulong.Parse(p[1]))); break;
                    case "skill": pilot = new Pilot(3, F(p[1])); break;
                    case "play":        // play N [seconds between moves]
                        for (int i = 0; i < int.Parse(p[1]) && !main.Current.Over; i++)
                        {
                            main.Do(pilot.Next(main.Current));
                            if (p.Length > 2) yield return new WaitForSeconds(F(p[2])); else if (i % 4 == 0) yield return null;
                        }
                        break;
                    case "decide":      // answer open offers only
                        while (main.Current.ContractOffer != null || main.Current.TechOffer != null) main.Do(pilot.Next(main.Current));
                        break;
                    case "hour": main.Air.Hour = F(p[1]); main.Air.ClockRuns = false; break;
                    case "zoom": main.Rig.Zoom = F(p[1]); break;
                    case "yaw": main.Rig.Yaw = F(p[1]); break;
                    case "look": main.Rig.Target = Layout.World(new Core.Hex(int.Parse(p[1]), int.Parse(p[2]))); break;
                    case "frame": main.Rig.Frame(main.View.Extent, p.Length > 1 ? F(p[1]) : 0.8f); break;
                    case "snap": main.Rig.Snap(); break;
                    case "ui": main.Interface.HideAll(p[1] == "0"); break;
                    case "aim":         // hold the best card over the best place
                        for (int guard = 0; guard < 9; guard++)
                        {
                            var m = pilot.Next(main.Current);
                            if (m.Kind != MoveKind.Place) { main.Do(m); continue; }
                            Aim = () => main.Point(m.Pos, m.Choice, m.Rot); main.Rig.Target = Layout.World(m.Pos); break;
                        }
                        break;
                    case "noaim": Aim = null; break;
                    case "wrong":       // the same card, turned so that it does not fit
                        for (int guard = 0; guard < 40; guard++)
                        {
                            var g2 = main.Current; bool found = false;
                            for (int s = 0; s < g2.Hand.Count && !found; s++) foreach (var h in g2.Board.Frontier) for (int r = 0; r < 6 && !found; r++)
                                if (g2.Board.Check(g2.Hand[s], h, r).Refusal >= Refusal.RoadBlocked) { int a = s, b = r; var c = h; Aim = () => main.Point(c, a, b); main.Rig.Target = Layout.World(c); found = true; }
                            if (found) break; main.Do(pilot.Next(g2));
                        }
                        break;
                    case "title": main.Title(); break;
                    case "continue": main.ContinueSaved(); break;
                    case "landmark":    // play on until a landmark stands, then look at it
                        for (int i = 0; i < 900 && !main.Current.Over; i++)
                        {
                            Tile found = null;
                            foreach (var t in main.Current.Board.Tiles) if (t.Card.Landmark != Landmark.None) found = t;
                            if (found != null) { main.Rig.Target = Layout.World(found.Pos); break; }
                            int slot = main.Current.Hand.FindIndex(c => c.Landmark != Landmark.None);
                            if (slot >= 0) main.Do(Move.Place(slot, main.Current.Board.Frontier[main.Current.Board.Frontier.Count / 2], 0)); else main.Do(pilot.Next(main.Current));
                            if (i % 6 == 0) yield return null;
                        }
                        break;
                    case "hands":       // from here on, use the virtual mouse and keyboard
                        Aim = null; Hands = true;
                        mouse = InputSystem.AddDevice<Mouse>("Test mouse"); keys = InputSystem.AddDevice<Keyboard>("Test keyboard");
                        mouse.MakeCurrent(); keys.MakeCurrent(); at = new Vector2(Screen.width / 2f, Screen.height / 2f); MouseState(0); yield return null; yield return null;
                        break;
                    case "move":        // move X Y, as a share of the screen from the top left
                        at = new Vector2(F(p[1]) * Screen.width, (1f - F(p[2])) * Screen.height); MouseState(0);
                        yield return null; yield return null; yield return null; break;
                    case "spot":        // move to the best place for the selected card
                    {
                        var m2 = pilot.Next(main.Current); main.Rig.Target = Layout.World(m2.Pos); yield return new WaitForSeconds(1.2f);
                        at = Camera.main.WorldToScreenPoint(Layout.World(m2.Pos)); MouseState(0); yield return null; yield return null;
                        Debug.Log($"HEXPUNK spot slot {m2.Choice + 1} turn {m2.Rot} at {at.x:0},{at.y:0}"); break;
                    }
                    case "misfit":      // put the mouse on a place where the selected card fits only after turning
                        for (int guard = 0; guard < 40; guard++)
                        {
                            var g4 = main.Current; bool found = false;
                            for (int s = 0; s < g4.Hand.Count && !found; s++) foreach (var h in new List<Core.Hex>(g4.Board.Frontier))
                            {
                                if (found) break;
                                int good = 0, bad = -1;
                                for (int r = 0; r < 6; r++) if (g4.Board.Check(g4.Hand[s], h, r).Legal) good++;
                                for (int r = 0; r < 6; r++) if (g4.Board.Check(g4.Hand[s], h, r).Refusal >= Refusal.RoadBlocked && g4.Board.Check(g4.Hand[s], h, (r + 1) % 6).Legal) bad = r;
                                if (good == 0 || bad < 0) continue;
                                found = true; main.Point(h, s, bad); main.Rig.Target = Layout.World(h); yield return new WaitForSeconds(1.4f);
                                at = Camera.main.WorldToScreenPoint(Layout.World(h)); MouseState(0); yield return null; yield return null; yield return null;
                            }
                            if (found) break; main.Do(pilot.Next(g4));
                        }
                        break;
                    case "press":       // press the button with this text
                    {
                        var spot = main.Interface.ButtonAt(step.Trim().Substring(6));
                        if (spot == null) { Debug.Log("HEXPUNK no button: " + step); break; }
                        at = spot.Value; MouseState(0); yield return null; yield return null; MouseState(1); yield return null; yield return null; MouseState(0);
                        yield return null; yield return null; yield return null; Debug.Log("HEXPUNK pressed " + step); break;
                    }
                    case "until":       // until offer / tech: play without answering that kind of question
                        for (int i = 0; i < 300 && !main.Current.Over; i++)
                        {
                            if (p[1] == "offer" ? main.Current.ContractOffer != null : main.Current.TechOffer != null && main.Current.ContractOffer == null) break;
                            main.Do(pilot.Next(main.Current)); if (i % 5 == 0) yield return null;
                        }
                        break;
                    case "click": case "rclick":
                        MouseState(p[0] == "click" ? 1 : 2); yield return null; yield return null; MouseState(0); yield return null; yield return null; yield return null; break;
                    case "wheel": MouseState(0, F(p[1])); yield return null; MouseState(0); yield return null; break;
                    case "key":
                        InputSystem.QueueStateEvent(keys, new KeyboardState((Key)Enum.Parse(typeof(Key), p[1]))); yield return null; yield return null;
                        InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return null; yield return null; break;
                    case "state": Debug.Log($"HEXPUNK state [{string.Join(" ", p)}] {main.StateLine()}"); break;
                    case "song": Debug.Log("HEXPUNK song " + Sound.NowPlaying); if (p.Length > 1) Sound.Skip(); break;
                    case "road": case "rail":   // look at the tile with the longest straight line through it
                        foreach (var t in main.Current.Board.Tiles)
                        {
                            var kind = p[0] == "road" ? Edge.Road : Edge.Maglev; int links = 0;
                            for (int d = 0; d < 6; d++) { var n = main.Current.Board.Get(t.Pos.Neighbor(d)); if (t.At(d) == kind && n != null && n.At((d + 3) % 6) == kind) links++; }
                            if (links >= 2) { main.Rig.Target = Layout.World(t.Pos); break; }
                        }
                        break;
                    case "life": Debug.Log("HEXPUNK life " + main.LifeLine()); break;
                    case "station":     // look at the first station
                        int few = 9;
                        foreach (var t in main.Current.Board.Tiles)
                        {
                            if (t.Card.Count(Edge.Road) == 0 || t.Card.Count(Edge.Maglev) == 0) continue;
                            int near = 0; for (int d = 0; d < 6; d++) if (main.Current.Board.Get(t.Pos.Neighbor(d)) != null) near++;
                            if (near < few) { few = near; main.Rig.Target = Layout.World(t.Pos); }
                        }
                        break;
                    case "gold":        // hold a card that has a golden place
                        for (int guard = 0; guard < 60; guard++)
                        {
                            bool found = false; var g3 = main.Current;
                            for (int k = 0; k < g3.Hand.Count && !found; k++) foreach (var h in g3.Board.Frontier)
                            {
                                var f = g3.Board.Best(g3.Hand[k], h, out int turn);
                                if (f.Perfect && f.Neighbors >= 3) { int a = k; Aim = () => main.Point(h, a, turn); main.Rig.Target = Layout.World(h); found = true; break; }
                            }
                            if (found) break; main.Do(pilot.Next(g3));
                        }
                        break;
                    case "more": main.Interface.KeepBuilding(); break;
                    case "party": main.Air.Party = 1f; break;
                    case "tilt": main.Rig.Tilt = F(p[1]); break;
                    case "wait": { float t = F(p[1]); while (t > 0f) { t -= Time.deltaTime; yield return null; } break; }
                    case "fps": { int n = Time.frameCount; float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 2f) yield return null; Debug.Log($"HEXPUNK fps {(Time.frameCount - n) / (Time.realtimeSinceStartup - t0):0} at {main.Current.Board.Tiles.Count} tiles"); break; }
                    case "seek":        // play until something happens: "seek event", "seek Utopia"...
                        for (int i = 0; i < 400 && !main.Current.Over; i++) { if (p[1] == "event" ? main.Current.Event != null && main.Current.Turn >= main.Current.Event.Starts : main.Current.Verdict.ToString() == p[1] && main.Current.Turn > 45) break; main.Do(pilot.Next(main.Current)); if (i % 6 == 0) yield return null; }
                        break;
                    case "cost":        // how long one placed tile takes, without the bot's thinking
                    {
                        var watch = new System.Diagnostics.Stopwatch(); int n4 = 0; double worst = 0;
                        for (int i = 0; i < 12 && !main.Current.Over; i++)
                        {
                            var mv = pilot.Next(main.Current); watch.Restart(); main.Do(mv); double ms = watch.Elapsed.TotalMilliseconds; if (ms > worst) worst = ms; n4++; yield return null;
                        }
                        Debug.Log($"HEXPUNK cost worst {worst:0} ms per move at {main.Current.Board.Tiles.Count} tiles"); break;
                    }
                    case "log": var g = main.Current; Debug.Log($"HEXPUNK turn {g.Turn} stack {g.Stack} mood {g.Mood:0.00} {g.Verdict} pop {g.Report.Pop:0} over {g.Over}"); break;
                    case "shot":
                        yield return new WaitForEndOfFrame();
                        var tex = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(p[1], tex.EncodeToPNG());
                        Destroy(tex);
                        Debug.Log("HEXPUNK shot " + p[1]);
                        break;
                    case "quit": Application.Quit(); yield break;
                }
            }
        }

    }
}

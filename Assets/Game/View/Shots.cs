using System;
using System.Collections;
using System.Globalization;
using System.IO;
using Hexpunk.Core;
using UnityEngine;

namespace Hexpunk.View
{
    /// Test driver. Plays by itself and saves pictures, following steps from the command line:
    ///   -hexscript "begin 5;play 40;hour 21;zoom 45;yaw 30;wait 2;shot /path/a.png;aim;quit"
    public sealed class Shots : MonoBehaviour
    {
        public static bool Active { get; private set; }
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
                    case "tilt": main.Rig.Tilt = F(p[1]); break;
                    case "wait": { float t = F(p[1]); while (t > 0f) { t -= Time.deltaTime; yield return null; } break; }
                    case "fps": { int n = Time.frameCount; float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 2f) yield return null; Debug.Log($"HEXPUNK fps {(Time.frameCount - n) / (Time.realtimeSinceStartup - t0):0} at {main.Current.Board.Tiles.Count} tiles"); break; }
                    case "seek":        // play until something happens: "seek event", "seek Utopia"...
                        for (int i = 0; i < 400 && !main.Current.Over; i++) { if (p[1] == "event" ? main.Current.Event != null && main.Current.Turn >= main.Current.Event.Starts : main.Current.Verdict.ToString() == p[1] && main.Current.Turn > 45) break; main.Do(pilot.Next(main.Current)); if (i % 6 == 0) yield return null; }
                        break;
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

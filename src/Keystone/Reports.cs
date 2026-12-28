using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace Keystone
{
    // (Since 0.15.0: the owner, 2026-12-25, "maybe we could add a feature to our mods where it collects anonymous player data ...
    // like errors, bugs, improvements we can make, movement, etc etc, anything that can help"; and on 2026-12-27, "Switch on the reports".)

    public sealed partial class Host
    {
        /// <summary>(Since 0.15.0.) The page of the anonymous reports (not a mod: a place in the window).</summary>
        static readonly Listed ReportsPage = new Listed { Id = ":reports", Name = "Anonymous reports" };

        // (what a click asked for, done at the start of the next drawing)
        int reportsWanted = -1, reportShowWanted = -1;
        bool reportShown;
        string reportText = "";
        float reportTextAt = -100f;

        internal void ShowReports() { Open = true; Go(ReportsPage); }

        /// <summary>The page of the anonymous reports: what they are, the switch, the next one as it will be sent, and a way to have what was sent erased.</summary>
        void ReportsShown()
        {
            Event e = Event.current;
            if (e.type == EventType.Layout)
            {
                if (reportsWanted >= 0) { Reports.Answer(reportsWanted == 1); reportsWanted = -1; reportTextAt = -100f; }
                if (reportShowWanted >= 0) { reportShown = reportShowWanted == 1; reportShowWanted = -1; }
                if (reportShown && Time.realtimeSinceStartup - reportTextAt > 2f) { reportText = Reports.Preview(); reportTextAt = Time.realtimeSinceStartup; }
                pageScrolls = pageHigh > room + 1f;
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("All mods", "Back to the list of every mod."), GUILayout.Width(80f))) Go(null);
            GUILayout.Space(6f);
            GUILayout.Label("<b>Anonymous reports</b>", Title, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            if (pageScrolls) pageScroll = GUILayout.BeginScrollView(pageScroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(room));
            GUILayout.BeginVertical();
            bool on = GUILayout.Toggle(Reports.On, new GUIContent("Send anonymous reports", "Off unless you switch them on here. Switched off again, the report that was waiting is thrown away, and so is your number."));
            if (on != Reports.On) reportsWanted = on ? 1 : 0;
            GUILayout.Label("One small report each time you start the game, about the time before: errors in these mods and what they were doing, whether the game closed as it should, how fast it ran on which graphics card, which of the mods' settings you changed, how often each effect was seen, and a rough outline of each flight (world, height, speed, how many parts). It is how their author finds what is broken or slow.", Small);
            GUILayout.Label("Never in it: your name, the names of your crafts, crew and saves, files and folders, or anything you have typed. A number drawn at random stands in place of you, so that ten reports of one player are not taken for ten players. Reports are erased after three months.", Small);
            GUILayout.Label("<color=#9a9a9a>The server they go to (batch-ly.com, over HTTPS) sees your internet address, as any website does, and keeps its own record of visits for about a week; the address is not put with the report. Each week's sums over all players also go into a private list on GitHub that only the author can read.</color>", Small);
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            bool look = GUILayout.Toggle(reportShown, new GUIContent("See the next report", "The whole of it, as it stands now."), GUI.skin.button, GUILayout.Width(Wide("See the next report")));
            if (look != reportShown) reportShowWanted = look ? 1 : 0;
            bool could = GUI.enabled;
            GUI.enabled = could && Reports.Number.Length > 0 && !Reports.Busy;
            if (GUILayout.Button(new GUIContent("Erase what I sent", "Every report sent from here is erased at the author's, at once. What is left are past weeks' sums over all players. (Reports stay switched on or off as they are; if on, the next go under a new number.)"), GUILayout.Width(Wide("Erase what I sent")))) Reports.Erase(this);
            GUI.enabled = could;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            if (Reports.State.Length > 0) GUILayout.Label(Reports.State, Small);
            if (reportShown) GUILayout.Label(reportText, Faint);
            GUILayout.EndVertical();
            if (e.type == EventType.Repaint) pageHigh = GUILayoutUtility.GetLastRect().height;
            if (pageScrolls) GUILayout.EndScrollView();
            if (e.type == EventType.Repaint) partShown = GUILayoutUtility.GetLastRect().height;
        }
    }

    /// <summary>
    /// (Since 0.15.0.) Anonymous reports to the mods' author, only from players who have said yes to them.
    ///
    /// Asked once, at the main menu; until a yes nothing is gathered, written or sent, and a no is never asked again. With a yes,
    /// what a report has is gathered while the game runs and kept as a file in Keystone's folder (Reports/), written again
    /// every minute and at each change of scene, so that a run that crashed has one too, which says it was never closed. At
    /// the next start's main menu the file is sent, as it is, to a function on the author's server (its source, with its
    /// own checks and limits: tools/reports in the mods' repository) and deleted. What is in one is a fixed list, all of it in
    /// Make below; the page in the window shows the next one whole. Each week's sums over all players are written into the
    /// author's private list on GitHub (tools/feedback/ksp-feedback-github/digest.ts).
    ///
    /// The names of the player's crafts, crew and saves, and of files, are taken out of the one thing that could have them:
    /// the words of an error (Clean).
    /// </summary>
    static class Reports
    {
#if DEV
        internal static bool Offered;
        static string address = "https://api.batch-ly.com/functions/v1/ksp-report";
#else
        /// <summary>
        /// Whether this version has them at all: the inbox for them stands since 2026-12-27. With false nothing here runs, no
        /// question is asked, and the window has no page for them.
        /// </summary>
        internal static readonly bool Offered = true;
        const string address = "https://api.batch-ly.com/functions/v1/ksp-report";
#endif
        const int Form = 1;
        /// <summary>The most a report holds: different errors, lines of a stack, flights.</summary>
        const int FaultsMost = 30, StackMost = 12, FlightsMost = 40;
        /// <summary>Seconds after a change of scene that are not counted in how fast it ran, and between two writings.</summary>
        const float Settling = 10f, WriteEvery = 60f;

        static readonly CultureInfo C = CultureInfo.InvariantCulture;
        static readonly object gate = new object();

        // ------------------------------------------------------------ yes or no

        static bool known;
        static volatile bool on;

        /// <summary>Whether the player has said yes.</summary>
        internal static bool On { get { Know(); return on; } }

        /// <summary>The number that stands for this installation, drawn when the player said yes (empty: none).</summary>
        internal static string Number { get; private set; } = "";

        internal static bool Busy { get; private set; }
        internal static string State { get; private set; } = "";
        static bool asked;
        static PopupDialog question;
        /// <summary>Whether the question is on the screen now, or about to be (so that nothing else is put over it).</summary>
        internal static bool Asking { get { Know(); return question != null || (Offered && !asked && HighLogic.LoadedScene == GameScenes.MAINMENU); } }

        static void Know()
        {
            if (known || !Offered) return;
            known = true;
            string said = Kit.Own.Kept("reports");
            asked = said == "yes" || said == "no";
            Number = Kit.Own.Kept("reports_number") ?? "";
            if (said == "yes" && Number.Length != 32) Draw();
            on = said == "yes";
        }

        static void Draw()
        {
            Number = Guid.NewGuid().ToString("N");
            Kit.Own.Keep("reports_number", Number);
        }

        /// <summary>The player's yes or no, from the question or the page.</summary>
        internal static void Answer(bool yes)
        {
            Know();
            asked = true;
            Kit.Own.Keep("reports", yes ? "yes" : "no");
            State = "";
            if (yes == on) return;
            if (yes)
            {
                if (Number.Length != 32) Draw();
                Forget();
                on = true;
                Kit.Log("Keystone", "anonymous reports switched on");
                return;
            }
            on = false;
            Forget();
            // (what was sent can still be erased, by its number, for as long as the game runs; the file forgets it now)
            Kit.Own.Keep("reports_number", null);
            Kit.Own.SaveIfDue(true);          // (at once, not in a second: a no must outlive whatever happens next)
            Throw();
            Kit.Log("Keystone", "anonymous reports switched off, and what was waiting thrown away");
        }

        /// <summary>The question, once: two seconds after the main menu has come up.</summary>
        static void Ask(Host host)
        {
            asked = true;
            // (kept as a no until there is an answer: a question the player shuts, or the game closed over it, is not asked again)
            Kit.Own.Keep("reports", "no");
            question = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new MultiOptionDialog("KeystoneReports",
                    "Would you let these mods send a small anonymous report each time you start the game?\n\nIt tells their author about errors, crashes, how fast the game ran on which graphics card, which settings you changed, and a rough outline of your flights (world, height, speed, parts). It never has your name, the names of your crafts, crew or saves, or anything you typed.\n\nYou can change your mind at any time in the Mods window, and have what you sent erased.",
                    "Anonymous reports?", HighLogic.UISkin, 420f,
                    new DialogGUIButton("Yes, send them", () => Answer(true), true),
                    new DialogGUIButton("No", () => Answer(false), true),
                    new DialogGUIButton("Show me one first", () => { if (host != null) host.ShowReports(); }, true)),
                false, HighLogic.UISkin);
        }

        // ------------------------------------------------------------ what is gathered

        /// <summary>One kind of error out of a mod's own code, and how often it came.</summary>
        sealed class Fault { internal string Mod, Kind, Text, Scene; internal string[] At; internal int Count; }

        /// <summary>How fast one scene ran: the frames counted by their length, eight steps to a doubling from a millisecond up.</summary>
        sealed class Pace
        {
            internal string Scene;
            internal double Seconds;
            internal int Frames, Halts;
            internal readonly int[] By = new int[72];

            internal void Add(float seconds)
            {
                float ms = seconds * 1000f;
                Seconds += seconds;
                Frames++;
                if (ms > 100f) Halts++;
                By[Mathf.Clamp((int)(8f * Mathf.Log(Mathf.Max(ms, 1f), 2f)), 0, By.Length - 1)]++;
            }

            /// <summary>The length that so great a share of the frames stay under, milliseconds.</summary>
            internal double Under(double share)
            {
                long sum = 0, want = (long)Math.Ceiling(share * Frames);
                for (int n = 0; n < By.Length; n++) { sum += By[n]; if (sum >= want) return Math.Pow(2.0, (n + 0.5) / 8.0); }
                return 0;
            }
        }

        /// <summary>A flight's outline: no track, no places.</summary>
        sealed class Flown { internal Guid Id; internal string World, Kind, Left; internal double High, Fast; internal int Parts, PartsLeft; internal float Seconds; }

        static readonly Dictionary<string, Fault> faults = new Dictionary<string, Fault>(StringComparer.Ordinal);
        static readonly Dictionary<long, Fault> heard = new Dictionary<long, Fault>();
        static int faultsMore;
        static readonly Dictionary<string, int> happened = new Dictionary<string, int>(StringComparer.Ordinal);
        static readonly List<Pace> paces = new List<Pace>();
        static readonly List<Flown> flights = new List<Flown>();
        static readonly HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static Pace pace; static Flown flight;
        static GameScenes sceneWas = GameScenes.LOADING; static bool mapWas;
        static string sceneName = "LOADING";
        static float sceneAt, secondAt, wroteAt;
        static float began = -1f;
        static long memoryMost;
        static bool sent;

        static void Forget()
        {
            lock (gate) { faults.Clear(); heard.Clear(); faultsMore = 0; happened.Clear(); }
            paces.Clear(); flights.Clear(); names.Clear();
            pace = null; flight = null; memoryMost = 0;
            began = Time.realtimeSinceStartup;
        }

        /// <summary>Once a frame, from the window's own host.</summary>
        internal static void Frame(Host host)
        {
            if (!Offered) return;
            Know();
            GameScenes scene = HighLogic.LoadedScene;
            float now = Time.realtimeSinceStartup;
            bool map = scene == GameScenes.FLIGHT && MapView.MapIsEnabled;
            if (scene != sceneWas || map != mapWas)
            {
                bool other = scene != sceneWas;
                sceneWas = scene; mapWas = map;
                sceneName = map ? "MAP" : scene.ToString();
                pace = null;
                if (other)
                {
                    sceneAt = now; flight = null;
                    if (on) { Names(true); Write(false, false); }
                }
            }
            if (scene == GameScenes.LOADING || scene == GameScenes.LOADINGBUFFER) return;
            if (scene == GameScenes.MAINMENU && now - sceneAt > 2f)
            {
                if (!asked && Kit.Mods.Count > 0) Ask(host);
                if (on && !sent) { sent = true; host.StartCoroutine(SendWaiting()); }
            }
            if (!on) return;
            if (began < 0f) began = 0f;
            if (now - sceneAt > Settling && Application.isFocused && !(scene == GameScenes.FLIGHT && FlightDriver.Pause))
            {
                if (pace == null)
                {
                    foreach (Pace p in paces) if (p.Scene == sceneName) pace = p;
                    if (pace == null) paces.Add(pace = new Pace { Scene = sceneName });
                }
                pace.Add(Time.unscaledDeltaTime);
            }
            if (now - secondAt >= 1f) { float past = Mathf.Min(now - secondAt, 2f); secondAt = now; Names(false); Fly(scene, past); memoryMost = Math.Max(memoryMost, GC.GetTotalMemory(false)); }
            if (now - wroteAt >= WriteEvery) Write(false, false);
        }

        static void Fly(GameScenes scene, float past)
        {
            if (scene != GameScenes.FLIGHT || FlightDriver.Pause) return;
            Vessel v = FlightGlobals.ActiveVessel;
            if (v == null || v.state == Vessel.State.DEAD) { if (flight != null) { flight.Left = "LOST"; flight = null; } return; }
            if (flight == null || flight.Id != v.id)
            {
                if (flights.Count >= FlightsMost) { flight = null; return; }
                flights.Add(flight = new Flown { Id = v.id, World = v.mainBody != null ? v.mainBody.bodyName : "", Kind = v.vesselType.ToString(), Parts = v.parts != null ? v.parts.Count : 0 });
            }
            bool air = v.mainBody != null && v.mainBody.atmosphere && v.altitude < v.mainBody.atmosphereDepth;
            flight.High = Math.Max(flight.High, v.altitude);
            flight.Fast = Math.Max(flight.Fast, air ? v.srfSpeed : v.obt_speed);
            flight.PartsLeft = v.parts != null ? v.parts.Count : 0;
            flight.Left = v.situation.ToString();
            flight.Seconds += past;
        }

        /// <summary>
        /// The names that must not go out in the words of an error, wherever they stand in it: the craft's, every craft's, the
        /// crew's, the save's, the computer's and its user's. (On the game's own thread.)
        /// </summary>
        static void Names(bool all)
        {
            try
            {
                Name(FlightGlobals.ActiveVessel != null ? FlightGlobals.ActiveVessel.vesselName : null);
                Name(EditorLogic.fetch != null && EditorLogic.fetch.ship != null ? EditorLogic.fetch.ship.shipName : null);
                if (!all) return;
                Name(Environment.UserName); Name(Environment.MachineName);
                Name(HighLogic.SaveFolder);
                Game game = HighLogic.CurrentGame;
                if (game == null) return;
                Name(game.Title); Name((game.Title ?? "").Replace(" (SANDBOX)", "").Replace(" (CAREER)", "").Replace(" (SCIENCE_SANDBOX)", ""));
                if (game.CrewRoster != null) for (int n = 0; n < game.CrewRoster.Count && n < 400; n++) Name(game.CrewRoster[n]?.name);
                if (FlightGlobals.Vessels != null) for (int n = 0; n < FlightGlobals.Vessels.Count && n < 400; n++) Name(FlightGlobals.Vessels[n]?.vesselName);
            }
            catch (Exception) { }
        }

        static void Name(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length >= 3 && names.Count < 2000) names.Add(name);
        }

        /// <summary>An error that came out of a mod's own code (from Kit.Heard, on any thread).</summary>
        internal static void Error(Mod who, string text, string trace, LogType type)
        {
            if (!on || who == null) return;
            long key = ((long)(text ?? "").GetHashCode() << 32) ^ (uint)(trace ?? "").GetHashCode();
            lock (gate)
            {
                // (the same again, as an error every frame is: counted, and nothing more)
                if (heard.TryGetValue(key, out Fault same)) { same.Count++; return; }
            }
            string line = (text ?? "").Replace("\r", "").Split('\n')[0].Trim();
            string kind = "error";
            if (type == LogType.Exception)
            {
                int colon = line.IndexOf(':');
                kind = colon > 0 ? line.Substring(0, colon).Trim() : "exception";
                line = colon > 0 ? line.Substring(colon + 1).Trim() : line;
            }
            string[] at = Stack(trace);
            string like = who.Name + "|" + kind + "|" + digits.Replace(line, "#") + "|" + string.Join("|", at, 0, Math.Min(4, at.Length));
            lock (gate)
            {
                if (heard.Count > 500) heard.Clear();
                if (faults.TryGetValue(like, out Fault f)) { f.Count++; heard[key] = f; return; }
                if (faults.Count >= FaultsMost) { faultsMore++; return; }
                faults[like] = heard[key] = new Fault { Mod = who.Name, Kind = Coded(kind, 60), Text = line.Length > 400 ? line.Substring(0, 400) : line, Scene = sceneName, At = at, Count = 1 };
            }
        }

        static readonly Regex digits = new Regex("[0-9]+", RegexOptions.CultureInvariant);

        /// <summary>The names of the methods an error came through, the deepest first: code's own names, without what was handed to them.</summary>
        static string[] Stack(string trace)
        {
            var at = new List<string>();
            foreach (string raw in (trace ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("at ", StringComparison.Ordinal)) line = line.Substring(3);
                int cut = line.IndexOf('(');
                if (cut >= 0) line = line.Substring(0, cut);
                line = Coded(line, 140);
                if (line.Length == 0) continue;
                at.Add(line);
                if (at.Count >= StackMost) break;
            }
            return at.ToArray();
        }

        /// <summary>A name out of code: letters, digits and the marks compilers use, and nothing else.</summary>
        static string Coded(string s, int most)
        {
            var b = new StringBuilder();
            foreach (char c in (s ?? "").Trim())
            {
                if (b.Length >= most) break;
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || "._<>`+:$|".IndexOf(c) >= 0) b.Append(c);
            }
            return b.ToString();
        }

        /// <summary>Something a mod did, counted (see Mod.Happened). On any thread.</summary>
        internal static void Happened(Mod who, string what)
        {
            if (!on || who == null || string.IsNullOrEmpty(what)) return;
            string key = who.Name + "|" + what;
            lock (gate)
            {
                happened.TryGetValue(key, out int n);
                if (n == 0 && happened.Count >= 200) return;
                happened[key] = n + 1;
            }
        }

        // ------------------------------------------------------------ the words of an error, with what is the player's taken out

        static readonly Regex quoted = new Regex("\"[^\"]*\"|'[^']*'|`[^`]*`|\u201c[^\u201d]*\u201d|\u2018[^\u2019]*\u2019|\u00ab[^\u00bb]*\u00bb", RegexOptions.CultureInvariant);
        // (a whole path, spaces in it and all: from its beginning to the last piece with a slash in it)
        static readonly Regex wholePath = new Regex(@"([A-Za-z]:[\\/]|\\\\|(?<![\w.])/(Users|home|mnt|media|Applications|Volumes|private|var|tmp|opt)/).*[\\/]\S*|([A-Za-z]:[\\/]|\\\\)\S*", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        static readonly Regex playersFolder = new Regex(@"\b(saves|ships|subassemblies|screenshots|flags|craft)[\\/].*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        static readonly Regex somePath = new Regex(@"\S*[\\/]\S*", RegexOptions.CultureInvariant);
        static readonly Regex file = new Regex(@"\S+\.(craft|sfs|cfg|loadmeta|png|jpg|dds|txt|log|json|dll|exe)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        static readonly Regex mail = new Regex(@"\S+@\S+", RegexOptions.CultureInvariant);
        static readonly Regex handed = new Regex(@"\b(Key|Value|Actual value was|Parameter name|named|called|vessel|craft|crew|kerbal|save)(\s*:\s*|\s+).*$", RegexOptions.CultureInvariant);

        /// <summary>
        /// An error's words as they go out: what stands in quotes, paths and files, addresses, whatever comes after "Key:", "named"
        /// and the like, and every known name of the player's taken out; and no more than 200 letters. (More is taken out than
        /// need be: the error's kind and where in the code it came from say most of it.)
        /// </summary>
        internal static string Clean(string s)
        {
            s = (s ?? "").Replace('\t', ' ').Trim();
            var known = new List<string>(names);
            known.Sort((x, y) => y.Length.CompareTo(x.Length));
            foreach (string name in known) s = Without(s, name);
            s = quoted.Replace(s, "(...)");
            s = wholePath.Replace(s, "(path)");
            s = playersFolder.Replace(s, "(path)");
            s = somePath.Replace(s, "(path)");
            s = file.Replace(s, "(file)");
            s = mail.Replace(s, "(address)");
            s = handed.Replace(s, "$1 (...)");
            var b = new StringBuilder();
            foreach (char c in s) if (b.Length < 200 && c >= ' ' && c != 0x7f) b.Append(c);
            return b.ToString().Trim();
        }

        static string Without(string s, string name)
        {
            for (int from = 0; ;)
            {
                int at = s.IndexOf(name, from, StringComparison.OrdinalIgnoreCase);
                if (at < 0) return s;
                int end = at + name.Length;
                bool whole = (at == 0 || !char.IsLetterOrDigit(s[at - 1]) || !char.IsLetterOrDigit(s[at])) && (end >= s.Length || !char.IsLetterOrDigit(s[end]) || !char.IsLetterOrDigit(s[end - 1]));
                if (!whole) { from = at + 1; continue; }
                s = s.Substring(0, at) + "(name)" + s.Substring(end);
                from = at + 6;
            }
        }

        // ------------------------------------------------------------ the report

        static StringBuilder Next(StringBuilder b)
        {
            char last = b.Length > 0 ? b[b.Length - 1] : '{';
            if (last != '{' && last != '[' && last != ':') b.Append(',');
            return b;
        }
        static StringBuilder Say(StringBuilder b, string key, string value) => Feedback.Pair(Next(b), key, value);
        static StringBuilder Say(StringBuilder b, string key, double value, int decimals = 0)
        {
            Feedback.Quoted(Next(b), key);
            return b.Append(':').Append((double.IsNaN(value) || double.IsInfinity(value) ? 0.0 : Math.Round(value, decimals)).ToString(C));
        }
        static StringBuilder Say(StringBuilder b, string key, bool value) { Feedback.Quoted(Next(b), key); return b.Append(value ? ":true" : ":false"); }
        static StringBuilder Begin(StringBuilder b, string key, char mark) { Feedback.Quoted(Next(b), key); return b.Append(':').Append(mark); }

        /// <summary>A number kept to two figures: a rough outline is all that is wanted.</summary>
        static double Rough(double v)
        {
            if (!(v > 0) || double.IsInfinity(v)) return 0;
            double tens = Math.Pow(10.0, Math.Floor(Math.Log10(v)) - 1.0);
            return Math.Round(v / tens) * tens;
        }

        /// <summary>The whole report as it stands: everything that can ever be in one is written here and nowhere else.</summary>
        static string Make(bool ended)
        {
            var b = new StringBuilder(4096);
            b.Append('{');
            Say(b, "client", "Keystone"); Say(b, "form", Form); Say(b, "number", Number);
            // (the day, not the time of day)
            Say(b, "day", DateTime.UtcNow.ToString("yyyy-MM-dd", C));
            Say(b, "minutes", (Time.realtimeSinceStartup - Mathf.Max(began, 0f)) / 60.0);
            Say(b, "closed", ended); Say(b, "scene", sceneName);

            // ---- what it ran on
            Begin(b, "setup", '{');
            Say(b, "ksp", Feedback.Cut(Listing.Game.Replace("Kerbal Space Program ", ""), 60)); Say(b, "os", Feedback.Cut(SystemInfo.operatingSystem, 80));
            Say(b, "gpu", Feedback.Cut(SystemInfo.graphicsDeviceName, 80)); Say(b, "api", Feedback.Cut(SystemInfo.graphicsDeviceVersion, 80));
            Say(b, "cpu", Feedback.Cut(SystemInfo.processorType, 80)); Say(b, "cores", SystemInfo.processorCount);
            Say(b, "vram_mb", SystemInfo.graphicsMemorySize); Say(b, "ram_mb", SystemInfo.systemMemorySize);
            Say(b, "screen", Screen.width.ToString(C) + "x" + Screen.height.ToString(C));
            Say(b, "vsync", QualitySettings.vSyncCount); Say(b, "limit", Application.targetFrameRate);
            Say(b, "memory_mb", memoryMost / 1048576.0);
            b.Append('}');

            // ---- these mods, and those of others that are often in the way of each other (a fixed list: Feedback.Neighbours); the rest are counted
            Begin(b, "mods", '{');
            Say(b, Feedback.Base, Kit.Version);
            foreach (Mod m in Kit.All()) if (m != null && m != Kit.Own) Say(b, Feedback.Cut(m.Name, 40), Feedback.Cut(m.Version, 24));
            b.Append('}');
            Begin(b, "beside", '{');
            int others = 0, beside = 0;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (Listed one in Listing.All)
            {
                if (one.ModName != null || one.Base) continue;
                if (beside < 40 && Feedback.Neighbour(one) && seen.Add(Feedback.Cut(one.Name, 40))) { Say(b, Feedback.Cut(one.Name, 40), Feedback.Cut(one.Version, 24)); beside++; }
                else others++;
            }
            b.Append('}');
            Say(b, "others", others);

            // ---- the settings of these mods that are not as installed (the keys left out)
            Begin(b, "settings", '{');
            foreach (Mod m in Kit.All())
            {
                bool any = false;
                foreach (Setting s in m.Settings)
                {
                    if (s == null || s.Key == null || s is Hotkey || s is Heading || s.AsInstalled) continue;
                    if (!any) { Begin(b, Feedback.Cut(m.Name, 40), '{'); any = true; }
                    Say(b, Feedback.Cut(s.Key, 40), s is Choice ? Clean(Feedback.Cut(s.Write(), 40)) : Feedback.Cut(s.Write(), 40));
                }
                if (any) b.Append('}');
            }
            b.Append('}');

            // ---- how fast it ran, by scene: the mean, what half of the frames and all but a hundredth stay under, and how many were over a tenth of a second
            Begin(b, "frames", '[');
            foreach (Pace p in paces)
            {
                if (p.Frames < 60) continue;
                Next(b).Append('{');
                Say(b, "scene", p.Scene); Say(b, "minutes", p.Seconds / 60.0, 1); Say(b, "mean_ms", 1000.0 * p.Seconds / p.Frames, 1);
                Say(b, "half_ms", p.Under(0.5), 1); Say(b, "slow_ms", p.Under(0.99), 1); Say(b, "halts", p.Halts);
                b.Append('}');
            }
            b.Append(']');

            // ---- errors out of these mods' own code
            Begin(b, "errors", '[');
            lock (gate)
            {
                foreach (Fault f in faults.Values)
                {
                    Next(b).Append('{');
                    Say(b, "mod", Feedback.Cut(f.Mod, 40)); Say(b, "kind", f.Kind); Say(b, "words", Clean(f.Text)); Say(b, "times", f.Count); Say(b, "scene", f.Scene);
                    Begin(b, "at", '[');
                    foreach (string at in f.At) Feedback.Quoted(Next(b), at);
                    b.Append("]}");
                }
                b.Append(']');
                if (faultsMore > 0) Say(b, "errors_more", faultsMore);

                // ---- how often what the mods show was seen
                Begin(b, "happened", '{');
                foreach (KeyValuePair<string, int> h in happened) Say(b, Feedback.Cut(h.Key, 80), h.Value);
                b.Append('}');
            }

            // ---- the flights' outlines, in round numbers
            Begin(b, "flights", '[');
            foreach (Flown f in flights)
            {
                Next(b).Append('{');
                Say(b, "world", Feedback.Cut(f.World, 40)); Say(b, "kind", f.Kind); Say(b, "minutes", f.Seconds / 60.0, 1);
                Say(b, "high_m", Rough(f.High)); Say(b, "fast_ms", Rough(f.Fast)); Say(b, "parts", f.Parts); Say(b, "parts_left", f.PartsLeft); Say(b, "left", f.Left ?? "");
                b.Append('}');
            }
            b.Append("]}");
            return b.ToString();
        }

        /// <summary>The report as it stands, laid out to be read (the page's "See the next report"; with the reports off, what one would have).</summary>
        internal static string Preview()
        {
            try { return Host.Safe(Laid(Make(false))); }
            catch (Exception ex) { return "It could not be made: " + Host.Safe(ex.Message); }
        }

        static string Laid(string json)
        {
            var b = new StringBuilder(json.Length * 2);
            int deep = 0; bool words = false;
            for (int n = 0; n < json.Length; n++)
            {
                char c = json[n];
                if (words) { b.Append(c); if (c == '\\' && n + 1 < json.Length) b.Append(json[++n]); else if (c == '"') words = false; continue; }
                if (c == '"') { words = true; b.Append(c); continue; }
                if ((c == '{' || c == '[') && n + 1 < json.Length && (json[n + 1] == '}' || json[n + 1] == ']')) { b.Append(c).Append(json[++n]); continue; }
                if (c == '{' || c == '[') { deep++; b.Append(c).Append('\n').Append(' ', 2 * deep); }
                else if (c == '}' || c == ']') { deep--; b.Append('\n').Append(' ', 2 * deep).Append(c); }
                else if (c == ',') b.Append(",\n").Append(' ', 2 * deep);
                else if (c == ':') b.Append(": ");
                else b.Append(c);
            }
            return b.ToString();
        }

        // ------------------------------------------------------------ kept as a file until it is sent

        static string Folder => Kit.Folder + "Reports/";
        static int own = -1;
        static string Mine { get { if (own < 0) own = System.Diagnostics.Process.GetCurrentProcess().Id; return Folder + "now-" + own.ToString(C) + ".json"; } }
        static readonly object fileGate = new object();
        static int writing, written;

        /// <summary>The report written as it stands (at once: here and now, as the game closes; else by another thread).</summary>
        internal static void Write(bool ended, bool atOnce)
        {
            if (!Offered || !on) return;
            wroteAt = Time.realtimeSinceStartup;
            try
            {
                if (ended) Names(true);
                string text = Make(ended), path = Mine;
                int turn = ++writing;
                if (atOnce) Put(path, text, turn);
                else System.Threading.ThreadPool.QueueUserWorkItem(_ => { try { Put(path, text, turn); } catch (Exception) { } });
            }
            catch (Exception ex) { Kit.Log("Keystone", "the report could not be written: " + ex.Message); }
        }

        static void Put(string path, string text, int turn)
        {
            lock (fileGate)
            {
                // (an older one that comes late is dropped; and none after the reports were switched off)
                if (turn <= written || !on) return;
                written = turn;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string to = path + ".new";
                File.WriteAllText(to, text, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(to, path, null);
                else File.Move(to, path);
            }
        }

        /// <summary>Every report waiting here thrown away.</summary>
        static void Throw()
        {
            lock (fileGate)
            {
                try { if (Directory.Exists(Folder)) foreach (string f in Directory.GetFiles(Folder, "*.json*")) File.Delete(f); }
                catch (Exception ex) { Kit.Log("Keystone", "a report waiting could not be thrown away: " + ex.Message); }
            }
        }

        /// <summary>The files of earlier runs, the oldest first: no more than five, and none older than a month.</summary>
        static List<string> Waiting()
        {
            var waiting = new List<string>();
            try
            {
                if (!Directory.Exists(Folder)) return waiting;
                foreach (string f in Directory.GetFiles(Folder, "now-*.json"))
                {
                    // (one of a game that is still running, started from this same folder, is that game's to finish)
                    if (string.Equals(Path.GetFileName(f), Path.GetFileName(Mine), StringComparison.OrdinalIgnoreCase)) continue;
                    string number = Path.GetFileNameWithoutExtension(f).Substring(4);
                    bool runs = false;
                    try { if (int.TryParse(number, NumberStyles.None, C, out int id)) using (var p = System.Diagnostics.Process.GetProcessById(id)) runs = !p.HasExited && p.ProcessName == System.Diagnostics.Process.GetCurrentProcess().ProcessName; }
                    catch (Exception) { }
                    if (!runs) File.Move(f, Folder + "wait-" + File.GetLastWriteTimeUtc(f).ToString("yyyyMMddHHmmss", C) + "-" + number + ".json");
                }
                waiting.AddRange(Directory.GetFiles(Folder, "wait-*.json"));
                waiting.Sort(StringComparer.Ordinal);
                for (int n = waiting.Count - 1; n >= 0; n--)
                    if (n < waiting.Count - 5 || (DateTime.UtcNow - File.GetLastWriteTimeUtc(waiting[n])).TotalDays > 30) { File.Delete(waiting[n]); waiting.RemoveAt(n); }
            }
            catch (Exception ex) { Kit.Log("Keystone", "the reports waiting could not be looked through: " + ex.Message); }
            return waiting;
        }

        // ------------------------------------------------------------ sent

        static IEnumerator SendWaiting()
        {
            foreach (string f in Waiting())
            {
                if (!on) yield break;
                string text = null;
                try { text = File.ReadAllText(f); }
                catch (Exception) { }
                if (text == null || text.Length < 20) { Gone(f); continue; }
                int code = 0; string error = null, answer = "";
                IEnumerator going = Post(text, (c, e, a) => { code = c; error = e; answer = a; });
                while (going.MoveNext()) yield return going.Current;
                if (code >= 200 && code < 300) { Gone(f); Kit.Log("Keystone", "an anonymous report sent (" + text.Length + " letters)"); }
                // (one the inbox will never take is not tried again; anything else, no connection or an inbox that is busy, waits for the next start)
                else if (code >= 400 && code < 500 && code != 429 && code != 408 && code != 404) { Gone(f); Kit.Log("Keystone", "an anonymous report was refused (" + code + ") and thrown away"); }
                else { Kit.Log("Keystone", "an anonymous report could not be sent (" + (code > 0 ? code.ToString(C) : error) + "): kept for the next start"); yield break; }
                yield return new WaitForSecondsRealtime(1.5f);
            }
        }

        static void Gone(string f) { try { File.Delete(f); } catch (Exception) { } }

        static IEnumerator Post(string body, Action<int, string, string> done)
        {
            using (var ask = new UnityWebRequest(address, UnityWebRequest.kHttpVerbPOST))
            {
                ask.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)) { contentType = "application/json" };
                ask.downloadHandler = new DownloadHandlerBuffer();
                ask.timeout = 20;
                ask.SetRequestHeader("Content-Type", "application/json");
                ask.SetRequestHeader("User-Agent", "Keystone-KSP-mod/" + Kit.Version);
                yield return ask.SendWebRequest();
                done(Web.Unreached(ask) ? 0 : (int)ask.responseCode, ask.error ?? "", ask.downloadHandler != null ? ask.downloadHandler.text ?? "" : "");
            }
        }

        /// <summary>Everything sent under this installation's number erased at the author's; the next reports, if they are on, go under a new one.</summary>
        internal static void Erase(MonoBehaviour host)
        {
            if (Busy || Number.Length != 32) return;
            host.StartCoroutine(Erasing(Number));
        }

        static IEnumerator Erasing(string number)
        {
            Busy = true;
            State = "Asking...";
            int code = 0; string error = null;
            IEnumerator going = Post("{\"client\":\"Keystone\",\"form\":" + Form.ToString(C) + ",\"erase\":\"" + number + "\"}", (c, e, a) => { code = c; error = e; });
            while (going.MoveNext()) yield return going.Current;
            Busy = false;
            if (code >= 200 && code < 300)
            {
                State = "<color=#9fd89f>Erased: no report that was sent from here is left at the author's.</color>";
                if (on) Draw(); else Number = "";
            }
            else State = "<color=#e0a040>Not erased: the inbox " + (code > 0 ? "answered " + code.ToString(C) : "could not be reached (" + Host.Safe(error) + ")") + ". Try again later.</color>";
        }

#if DEV
        /// <summary>(Development build) The reports as a player would have them, sent to another address (a server on this computer): "http://127.0.0.1:8791/ ask" also forgets the answer, so that the question comes again; "off" puts them away.</summary>
        public static string Offer(string how)
        {
            if (how == "off") { Offered = false; on = false; known = false; return "not offered"; }
            foreach (string w in (how ?? "").Split(' ')) { if (w.StartsWith("http", StringComparison.Ordinal)) address = w; if (w == "ask") { Kit.Own.Keep("reports", null); Kit.Own.Keep("reports_number", null); } }
            known = false; asked = false; sent = false; Offered = true; Know();
            return "offered, to " + address + "; said: " + (Kit.Own.Kept("reports") ?? "nothing yet") + "; number " + Number;
        }

        /// <summary>(Development build) "yes", "no", "write", "send" or "erase", as the player's own clicks would.</summary>
        public static string Do(string what)
        {
            if (what == "yes" || what == "no") Answer(what == "yes");
            else if (what == "write") Write(false, true);
            else if (what == "send" && Host.Instance != null) Host.Instance.StartCoroutine(SendWaiting());
            else if (what == "erase") Erase(Host.Instance);
            else if (what == "show" && Host.Instance != null) Host.Instance.ShowReports();
            return "on " + on + ", number " + Number + ", " + State;
        }

        /// <summary>(Development build) The report as it stands, one line.</summary>
        public static string Now() => Make(false);

        /// <summary>(Development build) What an error's words are sent as.</summary>
        public static string CleanOf(string text) { Names(true); return Clean(text); }

        /// <summary>(Development build) An error as a mod of the family would log it.</summary>
        public static string Fail(string text) { Debug.LogError("[" + (Kit.Mods.Count > 0 ? Kit.Mods[0].Name : "Keystone") + "] " + text); return "logged"; }
#endif
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Keystone
{
    // (Since 0.12.0: the owner, 2026-12-06, "add feedback sections in keystone so people can just send messages of feedback or
    // suggestions and it goes to someplace in batchly or github where we can see them".)

    public sealed partial class Host
    {
        /// <summary>(Since 0.12.0.) The page for writing to the mods' author (not a mod: a place in the window).</summary>
        static readonly Listed FeedbackPage = new Listed { Id = ":feedback", Name = "Feedback" };

        static GUIStyle typedArea;
        /// <summary>(A box to write several lines in, the lines broken at the box's edge.)</summary>
        static GUIStyle TypedArea => typedArea ?? (typedArea = new GUIStyle(GUI.skin.textArea) { wordWrap = true });

        static readonly GUIContent measured = new GUIContent();

        /// <summary>
        /// How tall a box to write in must be to show all that is written in it, and at least so tall: a box given its least
        /// height is laid out at that height whatever it holds, and the words ran on out of sight below it. (Measured a
        /// little narrower than the box, for the window's edges and the page's scroll bar: a line too many, not one too few.)
        /// </summary>
        static float Tall(string text, float least)
        {
            measured.text = (text ?? "") + " ";
            return Mathf.Max(least, Mathf.Ceil(TypedArea.CalcHeight(measured, Mathf.Max(120f, Width - 60f))));
        }

        // What a click on the page asked for, done at the start of the next drawing (a page must not change half way through
        // one: the box for the steps comes and goes with the kind, the GitHub button with the mod)
        int kindWanted = -1, setupWanted = -1, previewWanted = -1;
        string aboutWanted;
        bool feedbackPreview;
        string[] feedbackNames = new string[0];
        string feedbackGitHub = "";

        /// <summary>Go to the feedback page, about one of Keystone's mods (nothing: about the one chosen last).</summary>
        void FeedbackOn(Mod about)
        {
            if (about != null) Feedback.About = about == Kit.Own ? Feedback.Base : about.Name;
            Go(FeedbackPage);
        }

        /// <summary>
        /// (Since 0.12.0.) The feedback page: which mod, what kind of message, the message (and for a bug, how to make it
        /// happen), where to answer, and whether the setup goes with it, what is sent shown on asking. Send posts it to the
        /// author's inbox (see Feedback); it can also be opened as a GitHub issue, or copied to be pasted anywhere.
        /// </summary>
        void FeedbackShown()
        {
            Event e = Event.current;
            if (e.type == EventType.Layout)
            {
                if (kindWanted >= 0) { Feedback.Kind = kindWanted; kindWanted = -1; }
                if (setupWanted >= 0) { Feedback.WithSetup = setupWanted == 1; setupWanted = -1; }
                if (previewWanted >= 0) { feedbackPreview = previewWanted == 1; previewWanted = -1; }
                if (aboutWanted != null) { Feedback.About = aboutWanted; aboutWanted = null; }
                LettersLayout();
                ShotsLayout();
                feedbackNames = Feedback.Names();
                if (Array.IndexOf(feedbackNames, Feedback.About) < 0) Feedback.About = feedbackNames[feedbackNames.Length - 1];
                feedbackGitHub = Feedback.GitHubOf(Feedback.About);
            }
            GUILayout.BeginHorizontal();
            Backs();
            GUILayout.Label("<b>Feedback</b>", Title, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);

            if (e.type == EventType.Layout) pageScrolls = pageHigh > room + 1f;
            if (pageScrolls) pageScroll = GUILayout.BeginScrollView(pageScroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(room));
            GUILayout.BeginVertical();

            LettersShown();
            if (Feedback.Back != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("<b>Reply to</b>  <size=11><color=#9a9a9a>" + Safe(Letters.Short(Feedback.Back.Words, 90).Replace('\n', ' ')) + "</color></size>", Rich);
                if (GUILayout.Button("New message", GUILayout.Width(Wide("New message")))) backOffWanted = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.Label("<b>Mod</b>", Rich);
            int at = Mathf.Max(0, Array.IndexOf(feedbackNames, Feedback.About));
            // (as many to a row as there is room for: until 0.16.1 three to a row were cut short beside the bar in a window 500 to 530 wide)
            float widest = 60f; foreach (string name in feedbackNames) widest = Mathf.Max(widest, GUI.skin.button.CalcSize(new GUIContent(name)).x + 4f);
            int columns = Mathf.Clamp((int)((PageWide - 10f) / widest), 1, 4);
            int chose = GUILayout.SelectionGrid(at, feedbackNames, columns);
            if (chose != at && chose >= 0 && chose < feedbackNames.Length) aboutWanted = feedbackNames[chose];
            GUILayout.Space(4f);

            int kind = GUILayout.SelectionGrid(Feedback.Kind, Feedback.KindNames, PageWide >= 396f ? Feedback.KindNames.Length : 3);
            if (kind != Feedback.Kind) kindWanted = kind;
            GUILayout.Space(2f);
            GUILayout.Label(Feedback.Kind == 0 ? "What happened?" : Feedback.Kind == 1 ? "Your idea" : Feedback.Kind == 3 ? "Your question" : "Your message", Rich);
            GUI.SetNextControlName(TypedName + "feedback-message");
            Feedback.Message = GUILayout.TextArea(Feedback.Message ?? "", Feedback.MessageMost, TypedArea, GUILayout.MinHeight(Tall(Feedback.Message, 84f)), GUILayout.ExpandWidth(true));
            if (Feedback.Kind == 0)
            {
                GUILayout.Label("How to make it happen <size=11><color=#9a9a9a>(optional)</color></size>", Rich);
                GUI.SetNextControlName(TypedName + "feedback-steps");
                Feedback.Steps = GUILayout.TextArea(Feedback.Steps ?? "", Feedback.StepsMost, TypedArea, GUILayout.MinHeight(Tall(Feedback.Steps, 56f)), GUILayout.ExpandWidth(true));
            }
            ShotsShown();
            GUILayout.Label("Discord, forum name or email <size=11><color=#9a9a9a>(optional)</color></size>", Rich);
            GUI.SetNextControlName(TypedName + "feedback-contact");
            Feedback.Contact = GUILayout.TextField(Feedback.Contact ?? "", Feedback.ContactMost, GUILayout.ExpandWidth(true));
            GUILayout.Space(4f);

            GUILayout.BeginHorizontal();
            bool with = GUILayout.Toggle(Feedback.WithSetup, new GUIContent("Include my setup", "PC specs and mod list"));
            if (with != Feedback.WithSetup) setupWanted = with ? 1 : 0;
            GUILayout.FlexibleSpace();
            bool look = GUILayout.Toggle(feedbackPreview, "What is sent", GUI.skin.button, GUILayout.Width(Wide("What is sent")));
            if (look != feedbackPreview) previewWanted = look ? 1 : 0;
            GUILayout.EndHorizontal();
            if (feedbackPreview) GUILayout.Label(Feedback.Preview(), Faint);
            GUILayout.Space(4f);

            GUILayout.BeginHorizontal();
            bool could = GUI.enabled;
            GUI.enabled = could && Feedback.CanSend;
            if (GUILayout.Button(Feedback.Sending ? "Sending" : "Send", GUILayout.Width(90f))) Feedback.Send(this, false);
            GUI.enabled = could;
            if (feedbackGitHub.Length > 0 && GUILayout.Button(new GUIContent("GitHub issue", "Public, and needs a GitHub account"), GUILayout.Width(Wide("GitHub issue"))))
                Feedback.AsIssue(feedbackGitHub);
            if (GUILayout.Button("Copy", GUILayout.Width(Wide("Copy"))))
                Feedback.Copy();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Label(Feedback.State.Length > 0 ? Feedback.State : " ", Small);
            GUILayout.Space(4f);
            GUILayout.Label("<color=#9a9a9a>Goes to the author through batch-ly.com and into a private GitHub list, and your IP isn't saved.</color>", Small);

            GUILayout.EndVertical();
            if (e.type == EventType.Repaint) pageHigh = GUILayoutUtility.GetLastRect().height;
            if (pageScrolls) GUILayout.EndScrollView();
            if (e.type == EventType.Repaint) partShown = GUILayoutUtility.GetLastRect().height;
        }
    }

    /// <summary>
    /// (Since 0.12.0.) What the feedback page writes, and its sending: one POST of JSON, when the player presses Send, to a
    /// function on Batchly (the author's site), which checks it and writes it to the inbox the author reads (its source, with
    /// its limits: tools/feedback/ksp-feedback in the mods' repository). It needs no key, so there is nothing in the mod to
    /// keep secret. What is written is kept here until it has gone, through closing the window and changing scenes.
    /// </summary>
    static class Feedback
    {
#if DEV
        /// <summary>(Development build: to be pointed at a server on this computer, see tools/feedback/test.)</summary>
        public static string Address = "https://api.batch-ly.com/functions/v1/ksp-feedback";
#else
        internal const string Address = "https://api.batch-ly.com/functions/v1/ksp-feedback";
#endif
        internal const int MessageMost = 5000, StepsMost = 3000, ContactMost = 200;
        /// <summary>What Keystone itself is called among the mods a message can be about.</summary>
        internal const string Base = "Keystone";
        internal static readonly string[] KindNames = { "Bug", "Idea", "Praise", "Question", "Other" };
        static readonly string[] Kinds = { "bug", "suggestion", "praise", "question", "other" };
        /// <summary>(Seconds between two messages sent: the inbox has its own limits as well.)</summary>
        const float Apart = 30f;

        internal static string About = "", Message = "", Steps = "", Contact = "";
        internal static int Kind;
        internal static bool WithSetup = true;
        /// <summary>(Since 0.14.0.) The earlier message this one goes on from, or none (see Letters).</summary>
        internal static Letters.Letter Back;
        internal static bool Sending { get; private set; }
        /// <summary>What became of the last thing done (sent, not sent and why, copied): rich text, for the page.</summary>
        internal static string State { get; private set; } = "";
        static float sentAt = -999f;

        /// <summary>(Since 0.14.0.) What is written next goes on from an earlier message: about the same mod, if it is still here.</summary>
        internal static void GoOn(Letters.Letter one)
        {
            Back = one;
            if (Array.IndexOf(Names(), one.About) >= 0) About = one.About;
            State = "";
        }

        internal static bool CanSend => !Sending && (Message ?? "").Trim().Length >= 3 && Time.realtimeSinceStartup - sentAt > Apart;

        /// <summary>The mods a message can be about: Keystone's mods by name (and the one the message gone on from is about, should it have been
        /// taken out since), and Keystone itself last.</summary>
        internal static string[] Names()
        {
            var names = new List<string>();
            foreach (Mod mod in Kit.All())
                if (mod != null && mod != Kit.Own && !names.Contains(mod.Name)) names.Add(mod.Name);
            if (Back != null && Back.About.Length > 0 && Back.About != Base && !names.Contains(Back.About)) names.Add(Back.About);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            names.Add(Base);
            return names.ToArray();
        }

        static Mod ModOf(string name) => name == Base ? Kit.Own : Kit.Find(name);

        /// <summary>The mod's GitHub repository ("owner/name"), as its .version file gives it, or nothing.</summary>
        internal static string GitHubOf(string name)
        {
            foreach (Listed one in Listing.All)
                if ((name == Base ? one.Base : one.ModName == name) && !string.IsNullOrEmpty(one.GitHub)) return one.GitHub;
            return "";
        }

        static string Scene()
        {
            try { return HighLogic.LoadedScene.ToString(); }
            catch (Exception) { return ""; }
        }

        // ------------------------------------------------------------ the setup

        static string setupJson = "{}";
        static readonly List<string> setupLines = new List<string>();
        static float setupAt = -999f;

        /// <summary>
        /// The mods most often met with these in a bug: graphics, physics, weapons and planets, named first in the setup when
        /// there is no room for every mod (each as its folder's or its name's letters and digits, small: a key of three letters
        /// must be the whole of it, a longer one its start).
        /// </summary>
        static readonly string[] Neighbours =
        {
            "scatterer", "environmentalvisualenhancements", "eve", "tufx", "parallax", "deferred", "bdarmory", "waterfall",
            "smokescreen", "realplume", "kopernicus", "firefly", "ferramaerospaceresearch", "far", "principia",
            "kspcommunityfixes", "physicsrangeextender", "realsolarsystem", "rss", "kerbalism", "trajectories", "modulemanager",
            "harmony", "restock", "texturesunlimited", "volumetricclouds", "rescale", "sigmadimensions", "smoothrunning",
            "warmstart", "airplaneplus", "tweakscale", "kerbaljointreinforcement",
        };

        internal static bool Neighbour(Listed one)
        {
            string a = Squeezed(one.Id), b = Squeezed(one.Name);
            foreach (string key in Neighbours)
            {
                if (key.Length <= 3) { if (a == key || b == key) return true; }
                else if (a.StartsWith(key, StringComparison.Ordinal) || b.StartsWith(key, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        static string Squeezed(string s)
        {
            var b = new StringBuilder(s?.Length ?? 0);
            foreach (char c in s ?? "") if (char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c));
            return b.ToString();
        }

        /// <summary>
        /// The player's setup, as it is sent (JSON) and as the page shows it, made afresh at most every few seconds. The inbox
        /// keeps it as lines of text (see setupOf in the function), all of them in some 1,900 bytes and no more than 60 mods'
        /// names, so the mods are named while there is room on their line, as the inbox reckons it: Keystone's first, then
        /// those in Neighbours, then the rest; the others are counted.
        /// </summary>
        static void MakeSetup(bool now)
        {
            if (!now && Time.realtimeSinceStartup - setupAt < 5f) return;
            setupAt = Time.realtimeSinceStartup;
            CultureInfo c = CultureInfo.InvariantCulture;
            string ksp = Cut(Listing.Game, 120), os = Cut(SystemInfo.operatingSystem, 120), gpu = Cut(SystemInfo.graphicsDeviceName, 120),
                   api = Cut(SystemInfo.graphicsDeviceVersion, 120), cpu = Cut(SystemInfo.processorType, 120), language = "";
            try { language = Cut(KSP.Localization.Localizer.CurrentLanguage, 40); }
            catch (Exception) { }
            int vram = Mathf.Max(0, SystemInfo.graphicsMemorySize), ram = Mathf.Max(0, SystemInfo.systemMemorySize), cores = Mathf.Max(0, SystemInfo.processorCount);
            string res = Screen.width.ToString(c) + "x" + Screen.height.ToString(c);

            // (as the inbox writes them, one line each, the mods' last)
            setupLines.Clear();
            Line(ksp);
            Line(Joined(gpu, Gb(vram), api));
            Line(Joined(os, language.Length > 0 ? "in " + language : ""));
            Line(Joined(cpu, cores > 0 ? cores.ToString(c) + " cores" : "", ram > 0 ? Gb(ram) + " of memory" : ""));
            Line("Screen " + res);

            var all = new List<string[]>();
            foreach (Mod mod in Kit.All())
                if (mod != null && mod != Kit.Own) all.Add(new[] { mod.Name, mod.Version });
            all.Sort((x, y) => string.Compare(x[0], y[0], StringComparison.OrdinalIgnoreCase));
            all.Insert(0, new[] { Base, Kit.Version });
            var rest = new List<string[]>();
            foreach (Listed one in Listing.All)
            {
                if (one.ModName != null || one.Base) continue;
                if (Neighbour(one)) all.Add(new[] { one.Name, one.Version });
                else rest.Add(new[] { one.Name, one.Version });
            }
            all.AddRange(rest);
            // (the room the mods' line has: what the inbox keeps, less the other lines, their quotes and commas, and the
            // line's own "Mods: " and ", and 9999 more")
            int room = 1850 - 2 - 24;
            foreach (string line in setupLines) room -= Encoding.UTF8.GetByteCount(line) + 3;
            var mods = new StringBuilder(2048);
            var named = new StringBuilder(2048);
            // (a name once only: the mods go as one JSON object, where a name met again would take the first's place)
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int count = 0, total = 0, used = 0;
            foreach (string[] one in all)
            {
                string name = Cut(one[0], 40), version = Cut(one[1], 24);
                if (name.Length == 0 || !seen.Add(name)) continue;
                total++;
                string shown = version.Length > 0 ? name + " " + version : name;
                int more = Encoding.UTF8.GetByteCount(shown) + (count > 0 ? 2 : 0);
                if (count >= 60 || count < total - 1 || used + more > room) continue;
                if (count > 0) { mods.Append(','); named.Append(", "); }
                Pair(mods, name, version);
                named.Append(shown);
                used += more;
                count++;
            }
            int others = total - count;
            Line("Mods: " + named + (others > 0 ? (count > 0 ? ", and " : "") + others.ToString(c) + " more" : ""));

            var b = new StringBuilder(4096);
            b.Append('{');
            Pair(b, "ksp", ksp).Append(',');
            Pair(b, "os", os).Append(',');
            Pair(b, "gpu", gpu).Append(',');
            Pair(b, "api", api).Append(',');
            Pair(b, "cpu", cpu).Append(',');
            Pair(b, "res", res).Append(',');
            Pair(b, "language", language);
            b.Append(",\"vram\":").Append(vram.ToString(c));
            b.Append(",\"ram\":").Append(ram.ToString(c));
            b.Append(",\"cores\":").Append(cores.ToString(c));
            b.Append(",\"mods\":{").Append(mods).Append('}');
            b.Append(",\"others\":").Append(others.ToString(c));
            b.Append('}');
            setupJson = b.ToString();
        }

        static void Line(string line) { if (!string.IsNullOrEmpty(line)) setupLines.Add(line); }

        static string Gb(int mb) => mb > 0 ? Mathf.Max(1, Mathf.RoundToInt(mb / 1024f)).ToString(CultureInfo.InvariantCulture) + " GB" : "";

        static string Joined(params string[] parts)
        {
            var b = new StringBuilder();
            foreach (string part in parts)
                if (!string.IsNullOrEmpty(part)) b.Append(b.Length > 0 ? ", " : "").Append(part);
            return b.ToString();
        }

        internal static string Cut(string s, int most)
        {
            s = (s ?? "").Trim();
            if (s.Length <= most) return s;
            int keep = most;
            if (keep > 0 && char.IsHighSurrogate(s[keep - 1])) keep--;
            return s.Substring(0, keep);
        }

        // ------------------------------------------------------------ what is sent, shown, copied

        static string Version(string about) => ModOf(about)?.Version ?? "";

        /// <summary>The first line of what is sent with the words, then the setup's lines if it goes too.</summary>
        static string Heading()
        {
            string version = Version(About);
            return KindNames[Mathf.Clamp(Kind, 0, KindNames.Length - 1)] + ": " + About + (version.Length > 0 ? " " + version : "")
                   + (About == Base ? "" : ", Keystone " + Kit.Version) + (Scene().Length > 0 ? ", in " + Scene() : "");
        }

        /// <summary>What goes with the words, as the page shows it.</summary>
        internal static string Preview()
        {
            MakeSetup(false);
            var b = new StringBuilder(512);
            b.Append(Heading());
            if ((Contact ?? "").Trim().Length > 0) b.Append("\nContact: ").Append(Contact.Trim());
            if (WithSetup) foreach (string line in setupLines) b.Append('\n').Append(line);
            else b.Append("\n(no setup)");
            if (Shots.All.Count > 0) b.Append('\n').Append(Shots.All.Count == 1 ? "1 screenshot" : Shots.All.Count + " screenshots").Append(", ").Append(Mathf.Max(1, Shots.Bytes / 1024)).Append(" KB");
            if (Letters.On) b.Append("\nA random code for this message, so the reply can find you");
            return b.ToString();
        }

        /// <summary>The whole message as text, for the clipboard and for a GitHub issue (where the account is the way to answer).</summary>
        static string Text(bool issue)
        {
            MakeSetup(true);
            var b = new StringBuilder(2048);
            b.Append(Heading()).Append("\n\n").Append((Message ?? "").Trim()).Append('\n');
            if (Kind == 0 && (Steps ?? "").Trim().Length > 0) b.Append("\nHow to make it happen:\n").Append(Steps.Trim()).Append('\n');
            if (!issue && (Contact ?? "").Trim().Length > 0) b.Append("\nContact: ").Append(Contact.Trim()).Append('\n');
            if (WithSetup)
            {
                b.Append("\nSetup:\n");
                foreach (string line in setupLines) b.Append("- ").Append(line).Append('\n');
            }
            return b.ToString();
        }

        internal static void Copy()
        {
            GUIUtility.systemCopyBuffer = Text(false);
            State = "Copied";
        }

        /// <summary>
        /// GitHub's page for a new issue, written out, in the player's browser. A link is kept under 2,000 characters (the
        /// system's own limit for one is not much more), so a long message is cut short there; the whole of it goes on the
        /// clipboard as well, to paste over it.
        /// </summary>
        internal static void AsIssue(string gitHub)
        {
            try
            {
                string text = Text(true);
                GUIUtility.systemCopyBuffer = text;
                string first = (Message ?? "").Trim();
                int end = first.IndexOf('\n');
                if (end >= 0) first = first.Substring(0, end);
                string title = KindNames[Mathf.Clamp(Kind, 0, KindNames.Length - 1)] + ": " + Cut(first, 70);
                string head = "https://github.com/" + gitHub + "/issues/new?title=" + Uri.EscapeDataString(title) + "&body=";
                string url = head + Uri.EscapeDataString(text);
                int keep = text.Length;
                for (int tries = 0; url.Length > 2000 && tries < 20 && keep > 0; tries++)
                {
                    keep = (int)(keep * 0.8f);
                    if (keep > 0 && char.IsHighSurrogate(text[keep - 1])) keep--;
                    url = head + Uri.EscapeDataString(text.Substring(0, keep) + "\n\n(cut off, paste the rest here)");
                }
                if (url.Length > 2000) url = head + Uri.EscapeDataString("(paste the message here)");
                Application.OpenURL(url);
                State = "Opened GitHub in your browser and copied the text.";
            }
            catch (Exception ex) { State = "<color=#e0a040>Couldn't open GitHub: " + Host.Safe(ex.Message) + "</color>"; }
        }

        // ------------------------------------------------------------ sending

        /// <summary>Send what is written (dry: the inbox checks it all and writes nothing, for testing).</summary>
        internal static void Send(MonoBehaviour host, bool dry)
        {
            if (Sending || (!dry && !CanSend)) return;
            MakeSetup(true);
            var b = new StringBuilder(4096);
            b.Append('{');
            Pair(b, "client", "Keystone").Append(',');
            Pair(b, "mod", About).Append(',');
            Pair(b, "version", Version(About)).Append(',');
            Pair(b, "keystone", Kit.Version).Append(',');
            Pair(b, "kind", Kinds[Mathf.Clamp(Kind, 0, Kinds.Length - 1)]).Append(',');
            Pair(b, "message", (Message ?? "").Trim()).Append(',');
            Pair(b, "steps", Kind == 0 ? (Steps ?? "").Trim() : "").Append(',');
            Pair(b, "contact", (Contact ?? "").Trim()).Append(',');
            Pair(b, "scene", Scene());
            // (the message's own key, for its answer; and the one it goes on from)
            string key = Letters.On ? Letters.NewKey() : "";
            if (key.Length > 0) Pair(b.Append(','), "key", key);
            if (Back != null) Pair(b.Append(','), "re", Back.Key);
            string about = About, said = (Message ?? "").Trim();
            if (WithSetup) b.Append(",\"setup\":").Append(setupJson);
            // (what the page shows, and nothing else: see Shots)
            if (Shots.All.Count > 0)
            {
                b.Append(",\"pictures\":[");
                for (int n = 0; n < Shots.All.Count; n++) b.Append(n > 0 ? ",\"" : "\"").Append(Convert.ToBase64String(Shots.All[n].Jpg)).Append('"');
                b.Append(']');
            }
            if (dry) b.Append(",\"dry\":true");
            b.Append('}');
            host.StartCoroutine(Post(b.ToString(), dry, () => { if (key.Length > 0) Letters.Keep(key, about, said); }));
        }

        static IEnumerator Post(string body, bool dry, Action taken)
        {
            Sending = true;
            State = "Sending...";
            UnityWebRequest ask = null;
            string failed = null;
            try
            {
                ask = new UnityWebRequest(Address, UnityWebRequest.kHttpVerbPOST);
                ask.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)) { contentType = "application/json" };
                ask.downloadHandler = new DownloadHandlerBuffer();
                ask.timeout = body.Length > 60000 ? 120 : 20;      // (screenshots take a while on a slow line)
                ask.SetRequestHeader("Content-Type", "application/json");
                // (as Online's asking: which mod, and nothing about the player)
                ask.SetRequestHeader("User-Agent", "Keystone-KSP-mod/" + Kit.Version);
            }
            catch (Exception ex) { failed = ex.Message; }
            if (failed != null)
            {
                ask?.Dispose();
                Sending = false;
                State = "<color=#e0a040>Not sent: " + Host.Safe(failed) + "</color>";
                yield break;
            }
            try
            {
                yield return ask.SendWebRequest();
                Heard(ask, dry, taken);
            }
            finally
            {
                ask.Dispose();
                Sending = false;
            }
        }

        static void Heard(UnityWebRequest ask, bool dry, Action taken)
        {
            string text = ask.downloadHandler != null ? ask.downloadHandler.text : "";
            bool ok = false;
            string error = "";
            int kept = Shots.All.Count;
            if (!string.IsNullOrEmpty(text))
            {
                try
                {
                    int at = 0;
                    if (Json.Read(text, ref at) is Dictionary<string, object> said)
                    {
                        ok = said.TryGetValue("ok", out object yes) && "true".Equals(yes as string, StringComparison.OrdinalIgnoreCase);
                        if (said.TryGetValue("error", out object why) && why is string words) error = words;
                        if (said.TryGetValue("pictures", out object many) && many != null && int.TryParse(many.ToString(), out int n)) kept = n;
                    }
                }
                catch (Exception) { }
            }
            if (Web.Unreached(ask))
            {
                State = "<color=#e0a040>Not sent: no connection (" + Host.Safe(ask.error) + "), so try again later.</color>";
                Kit.Log("Keystone", "feedback not sent: " + ask.error);
                return;
            }
            if (ok && !Web.Refused(ask))
            {
                if (dry) { State = "Checked by the inbox; nothing was written."; return; }
                bool lost = kept < Shots.All.Count;
                Shots.Clear();
                sentAt = Time.realtimeSinceStartup;
                Message = "";
                Steps = "";
                Back = null;
                taken();
                State = lost ? "<color=#e0a040>Sent, but the screenshots didn't all go through.</color>" : "<color=#9fd89f>Sent, thanks" + (Letters.On ? ", and replies show up in the game" : "") + ".</color>";
                Kit.Log("Keystone", "feedback sent");
                return;
            }
            State = "<color=#e0a040>Not sent: " + Host.Safe(error.Length > 0 ? error : "error " + ask.responseCode) + "</color>";
            Kit.Log("Keystone", "feedback not sent: " + ask.responseCode + " " + error);
        }

#if DEV
        /// <summary>(Development build) "to http://127.0.0.1:8792/": where messages go from now on (tools/feedback/test/run.py keep); "say Rocket
        /// Smoke|0|words": written on the page as the player would, its kind by number; "send" and "check": the page's buttons, never to the live
        /// inbox; nothing: how it stands.</summary>
        public static string Try(string what)
        {
            what = what ?? "";
            if (what.StartsWith("to ")) Address = what.Substring(3).Trim();
            else if (what.StartsWith("say "))
            {
                string[] p = what.Substring(4).Split(new[] { '|' }, 3);
                About = p[0]; Kind = int.Parse(p[1]); Message = p[2];
            }
            else if (what == "take") Host.Instance.StartCoroutine(Shots.Take());
            else if (what == "look") Host.Instance.StartCoroutine(Shots.Look());
            else if (what.StartsWith("down ")) Host.Instance.PageTo(float.Parse(what.Substring(5)));
            else if (what.StartsWith("save ")) { for (int n = 0; n < Shots.All.Count; n++) System.IO.File.WriteAllBytes(what.Substring(5) + "_" + n + ".jpg", Shots.All[n].Jpg); }
            else if (what.StartsWith("pick ")) Shots.Choose(Shots.Picks[int.Parse(what.Substring(5))]);
            else if (what == "send" || what == "check")
            {
                if (!Address.StartsWith("http://127.0.0.1:")) return "that is the live inbox: nothing sent";
                sentAt = -999f;
                Send(Host.Instance, what == "check");
            }
            return "to " + Address + "; about " + About + ", " + (Message ?? "").Length + " letters written, " + Shots.All.Count + " screenshots (" + Shots.Bytes + " bytes) of " + Shots.Picks.Count + " shown" + (Back != null ? ", going on from \"" + Letters.Short(Back.Words, 40) + "\"" : "")
                + "; " + (Sending ? "sending" : State);
        }

#endif
        // ------------------------------------------------------------ JSON, written by hand

        internal static StringBuilder Pair(StringBuilder b, string key, string value)
        {
            Quoted(b, key);
            b.Append(':');
            Quoted(b, value ?? "");
            return b;
        }

        internal static void Quoted(StringBuilder b, string s)
        {
            b.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\t': b.Append("\\t"); break;
                    default:
                        if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else b.Append(c);
                        break;
                }
            }
            b.Append('"');
        }
    }
}

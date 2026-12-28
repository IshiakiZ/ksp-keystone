using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace Keystone
{
    // (Since 0.14.0: the owner, 2026-12-27, "Make it so I can send messages back from batchly to the user who sent it so they can
    // see it in their game the next time they play".)

    public sealed partial class Host
    {
        // (what a click asked for, done at the start of the next drawing: see FeedbackShown)
        int lettersWanted = -1, answersWanted = -1;
        Letters.Letter backWanted, forgetWanted;
        bool backOffWanted, lettersShown;

        /// <summary>The window opened at what the player has sent, for an answer to be read there whole, or written back to.</summary>
        internal void ShowLetters(Letters.Letter back)
        {
            Open = true;
            lettersWanted = 1;
            if (back != null) backWanted = back;
            Go(FeedbackPage);
        }

        /// <summary>What the clicks on the list of messages asked for (in a laying out, before anything of the page is drawn).</summary>
        void LettersLayout()
        {
            if (lettersWanted >= 0) { lettersShown = lettersWanted == 1; lettersWanted = -1; }
            if (answersWanted >= 0) { Letters.On = answersWanted == 1; answersWanted = -1; }
            if (forgetWanted != null) { Letters.Forget(forgetWanted); if (Feedback.Back == forgetWanted) Feedback.Back = null; forgetWanted = null; }
            if (backWanted != null) { Feedback.GoOn(backWanted); backWanted = null; }
            if (backOffWanted) { Feedback.Back = null; backOffWanted = false; }
        }

        /// <summary>
        /// (Since 0.14.0.) What the player has sent from here, and the author's answers: a part of the feedback page, there once
        /// something has been sent, folded away until it is asked for (or an answer is opened from the main menu).
        /// </summary>
        void LettersShown()
        {
            List<Letters.Letter> all = Letters.All;
            if (all.Count == 0) return;
            int answers = 0;
            foreach (Letters.Letter one in all) answers += one.Answers.Count;
            string words = "Your messages (" + all.Count.ToString(CultureInfo.InvariantCulture) + ")" + (answers > 0 ? ", " + (answers == 1 ? "one answer" : answers.ToString(CultureInfo.InvariantCulture) + " answers") : "");
            GUILayout.BeginHorizontal();
            bool show = GUILayout.Toggle(lettersShown, new GUIContent(words, "What you have sent from here, and the author's answers."), GUI.skin.button, GUILayout.Width(Wide(words)));
            if (show != lettersShown) lettersWanted = show ? 1 : 0;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            if (!lettersShown) { GUILayout.Space(4f); return; }
            for (int n = all.Count - 1; n >= 0; n--)
            {
                Letters.Letter one = all[n];
                GUILayout.Space(4f);
                GUILayout.Label("<b>" + Safe(one.About) + "</b>  <size=11><color=#9a9a9a>" + Letters.Day(one.Sent) + "</color></size>", Rich);
                GUILayout.Label(one.Words, Faint);
                foreach (Letters.Answer answer in one.Answers)
                {
                    GUILayout.Label("<color=#9fd89f><b>" + Letters.Author + "</b></color>  <size=11><color=#9a9a9a>" + Letters.Day(answer.At) + "</color></size>\n" + Safe(answer.Words), Rich);
                    foreach (string link in answer.Links)
                        if (GUILayout.Button(new GUIContent(Letters.Short(link, 60), "Opens " + link + " in your web browser."), GUILayout.ExpandWidth(false))) Application.OpenURL(link);
                }
                GUILayout.BeginHorizontal();
                if (one.Answers.Count == 0) GUILayout.Label(one.Lost ? "The author's inbox no longer has it." : "No answer yet.", Small, GUILayout.ExpandWidth(false));
                GUILayout.FlexibleSpace();
                if (!one.Lost && GUILayout.Button(new GUIContent("Write back", "Write another message that goes on from this one: the author sees the two together."), GUILayout.Width(Wide("Write back")))) backWanted = one;
                if (GUILayout.Button(new GUIContent("Forget it", "Taken out of this list, with its answers, and none is looked for any more. (What you sent stays with the author.)"), GUILayout.Width(Wide("Forget it")))) forgetWanted = one;
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(2f);
            bool on = GUILayout.Toggle(Letters.On, new GUIContent("Look for answers when the game starts", "Keystone then asks the author's inbox at batch-ly.com, once each time the game starts and only while there is a message of yours in this list."));
            if (on != Letters.On) answersWanted = on ? 1 : 0;
            if (Letters.State.Length > 0) GUILayout.Label(Letters.State, Small);
            GUILayout.Space(8f);
        }
    }

    /// <summary>
    /// (Since 0.14.0.) The player's messages to the author, kept so that an answer can be shown in the game.
    ///
    /// A message goes out with a key drawn at random for it alone. The inbox keeps the key's fingerprint beside the message (not
    /// the key), and this file the key itself, with the first words of what was sent. When the game starts, and only while there
    /// is a message here that could have an answer, the inbox is asked once with those keys, and gives the answers to those
    /// messages and to no others: whoever has not the key can ask for nothing. An answer is shown at the main menu (or at the
    /// space centre, for a player who was quicker), and stands on the feedback page from then on; that it was read is told to
    /// the inbox, so that the author sees it. No account, no name, nothing about the player or the computer goes with the asking.
    ///
    /// The server's part: tools/feedback in the mods' repository.
    /// </summary>
    static class Letters
    {
        /// <summary>Who answers, as the player sees it.</summary>
        internal const string Author = "Ishiaki";
        /// <summary>How many messages are kept (the oldest go first), how much of each, and for how many days an answer is looked for.</summary>
        const int Most = 30, WordsMost = 400, DaysAsked = 400;
        /// <summary>How much of an answer the box at the main menu shows; the rest is on the page.</summary>
        const int BoxMost = 700;

        internal sealed class Answer
        {
            internal string Id = "", Words = "";
            internal DateTime At;
            /// <summary>Whether the player has seen it, and whether the inbox has been told so.</summary>
            internal bool Read, Told;
            string[] links;
            /// <summary>The web addresses in it (three at the most, https only), for buttons.</summary>
            internal string[] Links => links ?? (links = LinksIn(Words));
        }

        internal sealed class Letter
        {
            internal string Key = "", About = "", Words = "";
            internal DateTime Sent;
            /// <summary>The inbox no longer knows it (the author has thrown it away): not asked for again.</summary>
            internal bool Lost;
            internal readonly List<Answer> Answers = new List<Answer>();
        }

        static readonly CultureInfo C = CultureInfo.InvariantCulture;
        static readonly List<Letter> letters = new List<Letter>();
        static bool known, asked, asking;
        static GameScenes sceneWas = GameScenes.LOADING, boxScene;
        static float sceneAt;
        static PopupDialog box;
        static Letter boxLetter;
        static Answer boxAnswer;

        /// <summary>What became of the last asking, where that is worth saying on the page.</summary>
        internal static string State { get; private set; } = "";

        internal static List<Letter> All { get { Know(); return letters; } }

        /// <summary>Whether answers are looked for when the game starts (on unless the player says no).</summary>
        internal static bool On
        {
            get => Kit.Own.Kept("answers") != "no";
            set => Kit.Own.Keep("answers", value ? null : "no");
        }

        // ------------------------------------------------------------ a message that has gone out

        /// <summary>A key for a message about to be sent: 256 bits at random.</summary>
        internal static string NewKey()
        {
            var bytes = new byte[32];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            var s = new StringBuilder(64);
            foreach (byte b in bytes) s.Append(b.ToString("x2", C));
            return s.ToString();
        }

        /// <summary>A message the inbox has taken, kept with its key.</summary>
        internal static void Keep(string key, string about, string words)
        {
            Know();
            letters.Add(new Letter { Key = key, About = about, Words = Short(words, WordsMost), Sent = DateTime.UtcNow });
            while (letters.Count > Most) letters.RemoveAt(0);
            Save();
        }

        internal static void Forget(Letter one)
        {
            letters.Remove(one);
            Save();
        }

        // ------------------------------------------------------------ asked for, and shown

        /// <summary>Once a frame, from the window's own host.</summary>
        internal static void Frame(Host host)
        {
            GameScenes scene = HighLogic.LoadedScene;
            if (scene != sceneWas) { sceneWas = scene; sceneAt = Time.realtimeSinceStartup; }
            if (boxAnswer != null && box == null)
            {
                // (shut without one of its buttons: seen, unless the game took it away with its scene, when it comes again)
                if (scene == boxScene) Seen(host, boxAnswer);
                boxAnswer = null;
            }
            if (scene == GameScenes.LOADING || scene == GameScenes.LOADINGBUFFER || Time.realtimeSinceStartup - sceneAt < 2f) return;
            if (!asked)
            {
                asked = true;
                Know();
                if (On) host.StartCoroutine(Ask());
            }
            if (letters.Count == 0 || boxAnswer != null || Reports.Asking || (scene != GameScenes.MAINMENU && scene != GameScenes.SPACECENTER)) return;
            foreach (Letter one in letters)
                foreach (Answer answer in one.Answers)
                    if (!answer.Read) { Show(host, one, answer); return; }
        }

        /// <summary>The inbox asked for answers to every message kept here, and told which of them have been read.</summary>
        static IEnumerator Ask()
        {
            if (asking) yield break;
            // (the messages as they stand now: one sent or forgotten while the inbox is asked does not shift the others' places)
            var about = new List<Letter>();
            foreach (Letter one in letters)
                if (!one.Lost && ((DateTime.UtcNow - one.Sent).TotalDays < DaysAsked || one.Answers.Exists(a => a.Read && !a.Told))) about.Add(one);
            if (about.Count == 0) yield break;
            asking = true;
            var told = new List<Answer>();
            var b = new StringBuilder(4096);
            b.Append('{');
            Feedback.Pair(b, "client", "Keystone").Append(',');
            Feedback.Pair(b, "keystone", Kit.Version).Append(',');
            Feedback.Pair(b, "ask", "answers").Append(",\"keys\":[");
            for (int n = 0; n < about.Count; n++) { if (n > 0) b.Append(','); Feedback.Quoted(b, about[n].Key); }
            b.Append("],\"read\":[");
            foreach (Letter one in about)
                foreach (Answer answer in one.Answers)
                    if (answer.Read && !answer.Told) { if (told.Count > 0) b.Append(','); Feedback.Quoted(b, answer.Id); told.Add(answer); }
            b.Append("]}");
            UnityWebRequest ask = null;
            try
            {
                ask = new UnityWebRequest(Feedback.Address, UnityWebRequest.kHttpVerbPOST);
                ask.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(b.ToString())) { contentType = "application/json" };
                ask.downloadHandler = new DownloadHandlerBuffer();
                ask.timeout = 20;
                ask.SetRequestHeader("Content-Type", "application/json");
                ask.SetRequestHeader("User-Agent", "Keystone-KSP-mod/" + Kit.Version);
            }
            catch (Exception ex) { ask?.Dispose(); asking = false; Kit.Log("Keystone", "answers not asked for: " + ex.Message); yield break; }
            try
            {
                yield return ask.SendWebRequest();
                string text = !Web.Failed(ask) && ask.downloadHandler != null ? ask.downloadHandler.text ?? "" : "";
                int fresh = Heard(text, about, told);
                if (fresh < 0)
                {
                    State = "<color=#9a9a9a>The author's inbox could not be asked for answers (" + Host.Safe(ask.error ?? "it said something else") + "): it is asked again the next time the game starts.</color>";
                    Kit.Log("Keystone", "answers not asked for: " + (ask.error ?? "the inbox said something else"));
                }
                else
                {
                    State = "";
                    if (fresh > 0) Kit.Log("Keystone", fresh == 1 ? "an answer from the author has come" : fresh.ToString(C) + " answers from the author have come");
                }
            }
            finally
            {
                ask.Dispose();
                asking = false;
            }
        }

        /// <summary>What the inbox said: how many answers were new, or -1 where it could not be read.</summary>
        static int Heard(string text, List<Letter> about, List<Answer> told)
        {
            if (string.IsNullOrEmpty(text)) return -1;
            try
            {
                int at = 0;
                if (!(Json.Read(text, ref at) is Dictionary<string, object> said) || !said.TryGetValue("ok", out object ok) || !"true".Equals(ok as string, StringComparison.OrdinalIgnoreCase)) return -1;
                if (!said.TryGetValue("answers", out object list) || !(list is List<object> all)) return -1;
                int fresh = 0;
                var there = new HashSet<string>(StringComparer.Ordinal);
                foreach (object item in all)
                {
                    if (!(item is Dictionary<string, object> one)) continue;
                    string id = Text(one, "id"), words = Text(one, "words").Trim();
                    if (id.Length == 0 || words.Length == 0 || !int.TryParse(Text(one, "n"), NumberStyles.None, C, out int n) || n >= about.Count) continue;
                    there.Add(id);
                    if (about[n].Answers.Exists(a => a.Id == id)) continue;
                    about[n].Answers.Add(new Answer { Id = id, Words = words, At = When(Text(one, "at")) });
                    fresh++;
                }
                // (one the author has taken back before it was read is not shown any more)
                foreach (Letter one in about) one.Answers.RemoveAll(a => !a.Read && !there.Contains(a.Id) && a != boxAnswer);
                if (said.TryGetValue("unknown", out object gone) && gone is List<object> which)
                    foreach (object item in which) if (int.TryParse(item as string ?? "", NumberStyles.None, C, out int n) && n < about.Count) about[n].Lost = true;
                foreach (Answer answer in told) answer.Told = true;
                Save();
                return fresh;
            }
            catch (Exception ex) { Kit.Log("Keystone", "the answers could not be read: " + ex.Message); return -1; }
        }

        static void Show(Host host, Letter one, Answer answer)
        {
            boxLetter = one; boxAnswer = answer; boxScene = HighLogic.LoadedScene;
            string words = Short(answer.Words, BoxMost);
            bool more = words.Length < answer.Words.Length || answer.Links.Length > 0;
            var buttons = new List<DialogGUIBase>
            {
                new DialogGUIButton("Close", () => Seen(host, answer), true),
                new DialogGUIButton("Write back", () => { Seen(host, answer); if (host != null) host.ShowLetters(one); }, true),
            };
            if (more) buttons.Add(new DialogGUIButton(answer.Links.Length > 0 && words.Length == answer.Words.Length ? "Show its links" : "Read all of it", () => { Seen(host, answer); if (host != null) host.ShowLetters(null); }, true));
            box = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new MultiOptionDialog("KeystoneAnswer",
                    "You wrote about " + Host.Safe(one.About) + " on " + Day(one.Sent) + ":\n<color=#a8b0b8><i>" + Host.Safe(Short(one.Words, 160).Replace('\n', ' ')) + "</i></color>\n\n<b>" + Author + " answers:</b>\n" + Host.Safe(words) + "\n",
                    "An answer to your message", HighLogic.UISkin, 460f, buttons.ToArray()),
                false, HighLogic.UISkin);
            if (box == null) boxAnswer = null;
        }

        static void Seen(Host host, Answer answer)
        {
            if (answer.Read) return;
            answer.Read = true;
            boxAnswer = null;
            Save();
            if (host != null) host.StartCoroutine(Ask());
        }

        // ------------------------------------------------------------ words

        internal static string Day(DateTime at) => at.ToLocalTime().ToString("d MMMM yyyy", C);

        /// <summary>No more than so many letters, cut between two words, with dots where something was cut.</summary>
        internal static string Short(string s, int most)
        {
            s = (s ?? "").Trim();
            if (s.Length <= most) return s;
            int at = s.LastIndexOfAny(new[] { ' ', '\n' }, most - 2);
            if (at < most * 2 / 3) at = most - 2;
            if (char.IsHighSurrogate(s[at - 1])) at--;
            return s.Substring(0, at).TrimEnd() + " …";
        }

        static readonly Regex link = new Regex(@"https://[A-Za-z0-9.\-]+(:[0-9]+)?(/[^\s<>""']*)?", RegexOptions.CultureInvariant);

        static string[] LinksIn(string words)
        {
            var found = new List<string>();
            foreach (Match m in link.Matches(words ?? ""))
            {
                string one = m.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')', ']');
                if (!found.Contains(one)) found.Add(one);
                if (found.Count == 3) break;
            }
            return found.ToArray();
        }

        static string Text(Dictionary<string, object> one, string key) => one.TryGetValue(key, out object v) && v is string s ? s : "";

        static DateTime When(string s) => DateTime.TryParse(s, C, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime at) ? at : DateTime.UtcNow;

        // ------------------------------------------------------------ the file

        static string Path => Kit.Folder + "letters.json";

        static void Know()
        {
            if (known) return;
            known = true;
            try
            {
                if (!File.Exists(Path)) return;
                int at = 0;
                if (!(Json.Read(File.ReadAllText(Path), ref at) is Dictionary<string, object> all) || !all.TryGetValue("letters", out object list) || !(list is List<object> those)) return;
                foreach (object item in those)
                {
                    if (!(item is Dictionary<string, object> one) || Text(one, "key").Length != 64) continue;
                    var letter = new Letter { Key = Text(one, "key"), About = Text(one, "about"), Words = Text(one, "words"), Sent = When(Text(one, "sent")), Lost = Text(one, "lost") == "true" };
                    if (one.TryGetValue("answers", out object said) && said is List<object> answers)
                        foreach (object entry in answers)
                            if (entry is Dictionary<string, object> a && Text(a, "id").Length > 0)
                                letter.Answers.Add(new Answer { Id = Text(a, "id"), Words = Text(a, "words"), At = When(Text(a, "at")), Read = Text(a, "read") == "true", Told = Text(a, "told") == "true" });
                    letters.Add(letter);
                }
            }
            catch (Exception ex) { Kit.Log("Keystone", "the messages sent from here could not be read: " + ex.Message); }
        }

        static void Save()
        {
            try
            {
                var b = new StringBuilder(4096);
                b.Append("{\"letters\":[");
                for (int n = 0; n < letters.Count; n++)
                {
                    Letter one = letters[n];
                    b.Append(n > 0 ? ",\n{" : "\n{");
                    Feedback.Pair(b, "key", one.Key).Append(',');
                    Feedback.Pair(b, "about", one.About).Append(',');
                    Feedback.Pair(b, "sent", one.Sent.ToString("yyyy-MM-ddTHH:mm:ssZ", C)).Append(',');
                    Feedback.Pair(b, "words", one.Words);
                    b.Append(",\"lost\":").Append(one.Lost ? "true" : "false").Append(",\"answers\":[");
                    for (int k = 0; k < one.Answers.Count; k++)
                    {
                        Answer a = one.Answers[k];
                        if (k > 0) b.Append(',');
                        b.Append('{');
                        Feedback.Pair(b, "id", a.Id).Append(',');
                        Feedback.Pair(b, "at", a.At.ToString("yyyy-MM-ddTHH:mm:ssZ", C)).Append(',');
                        Feedback.Pair(b, "words", a.Words);
                        b.Append(",\"read\":").Append(a.Read ? "true" : "false").Append(",\"told\":").Append(a.Told ? "true" : "false").Append('}');
                    }
                    b.Append("]}");
                }
                b.Append("\n]}\n");
                Directory.CreateDirectory(Kit.Folder);
                string to = Path + ".new";
                File.WriteAllText(to, b.ToString(), new UTF8Encoding(false));
                if (File.Exists(Path)) File.Replace(to, Path, null);
                else File.Move(to, Path);
            }
            catch (Exception ex) { Kit.Log("Keystone", "the messages sent from here could not be written down: " + ex.Message); }
        }

#if DEV
        /// <summary>(Development build) What is kept, one line a message: for a test to read.</summary>
        public static string Kept()
        {
            Know();
            var b = new StringBuilder();
            foreach (Letter one in letters)
            {
                b.Append(one.About).Append(" | ").Append(Short(one.Words, 40).Replace('\n', ' ')).Append(one.Lost ? " | lost" : "").Append(" | ").Append(one.Answers.Count).Append(" answers");
                foreach (Answer a in one.Answers) b.Append(" [").Append(a.Read ? "read" : "new").Append(a.Told ? ", told" : "").Append(": ").Append(Short(a.Words, 40).Replace('\n', ' ')).Append(']');
                b.Append('\n');
            }
            return (b.Length == 0 ? "none\n" : b.ToString()) + (On ? "looked for at the start" : "not looked for") + (box != null ? "; a box is open" : "") + (State.Length > 0 ? "; " + State : "");
        }

        /// <summary>(Development build) "start": as the game's next start would (the file read afresh, the inbox asked once more); "close", "back": the box's own buttons; "page": the window at the messages.</summary>
        public static string Do(string what)
        {
            if (what == "start") { letters.Clear(); known = asked = false; boxAnswer = null; if (box != null) box.Dismiss(); }
            else if (what == "close" && boxAnswer != null) { Answer a = boxAnswer; if (box != null) box.Dismiss(); Seen(Host.Instance, a); }
            else if (what == "back" && boxAnswer != null) { Letter l = boxLetter; Answer a = boxAnswer; if (box != null) box.Dismiss(); Seen(Host.Instance, a); Host.Instance.ShowLetters(l); }
            else if (what == "page") Host.Instance.ShowLetters(null);
            else if (what == "shut") Host.Instance.Open = false;
            return Kept();
        }
#endif
    }
}

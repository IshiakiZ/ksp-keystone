using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Keystone
{
    /// <summary>
    /// What can be learnt online about the mods installed: whether a newer version is out, and what is new in it.
    /// On as installed since Keystone 0.8 (the owner asked that the mods fetch GitHub for new releases), and a switch
    /// (Keystone's own setting "online"). Then, at most every four hours for each mod,
    /// and one request at a time, it asks two kinds of public address, with plain GET requests that carry nothing about
    /// the player: the copy of a mod's .version file its makers keep online (the address its .version file or CKAN
    /// names, as KSP-AVC asks it), and GitHub's page of a repository's latest release. What it learns is kept in
    /// GameData/Keystone/PluginData/online.json, and shown with each mod. It downloads nothing itself: a mod's newest
    /// release is fetched only when the player presses its Update button (Updater).
    /// Everything else in the window works the same with no network at all.
    /// </summary>
    public static class Online
    {
        const double Hours = 4, Asked = 1.0 / 6; // (a mod is looked at again only after this long; and only after ten minutes where the player asks for it)
        const int Together = 6;                  // so many mods asked about at a time
        const int Longest = 900;                 // characters of a release's notes kept

        static bool looking;
        static DateTime githubResting = DateTime.MinValue;
        static bool older;                          // (what is kept was learnt by another version of Keystone, which may not have looked for all of it: look again)
        static string state = "";

        static string File => Kit.Folder + "online.json";

        /// <summary>Whether the player allows it.</summary>
        public static bool Allowed => Kit.OnlineSwitch != null && Kit.OnlineSwitch.Value;

        /// <summary>What it is doing, or did last, in a few words.</summary>
        public static string State => state;

        /// <summary>Whether it is looking just now.</summary>
        public static bool Looking => looking;

        /// <summary>What was learnt before, from the file: put into the list as it is made.</summary>
        internal static void Remembered(List<Listed> list)
        {
            if (!System.IO.File.Exists(File)) return;
            int at = 0;
            if (!(Json.Read(System.IO.File.ReadAllText(File), ref at) is Dictionary<string, object> kept)) return;
            if (!(kept.TryGetValue("mods", out object mods) && mods is Dictionary<string, object> each)) return;
            older = Text(kept, "by") != Kit.Version;
            foreach (Listed one in list)
            {
                if (!(each.TryGetValue(one.Id, out object found) && found is Dictionary<string, object> learnt)) continue;
                one.Latest = Text(learnt, "latest"); one.LatestNotes = Text(learnt, "notes"); one.LatestPage = Text(learnt, "page"); one.LatestFrom = Text(learnt, "from");
                one.LatestZip = Text(learnt, "zip");
                if (long.TryParse(Text(learnt, "zipBytes"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long bytes)) one.LatestZipBytes = bytes;
                one.LatestWhat = Text(learnt, "what");
                one.Pre = Text(learnt, "pre"); one.PreWhat = Text(learnt, "preWhat"); one.PrePage = Text(learnt, "prePage"); one.PreZip = Text(learnt, "preZip");
                if (long.TryParse(Text(learnt, "preZipBytes"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long preBytes)) one.PreZipBytes = preBytes;
                one.LatestPre = Text(learnt, "titledPre") == "yes"; one.Before = Text(learnt, "before"); one.BeforeZip = Text(learnt, "beforeZip"); one.Left = Text(learnt, "left");
                if (long.TryParse(Text(learnt, "beforeZipBytes"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long beforeBytes)) one.BeforeZipBytes = beforeBytes;
                if (long.TryParse(Text(learnt, "at"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks) && ticks > 0) one.LatestAt = new DateTime(ticks, DateTimeKind.Utc);
            }
            // (when it last looked; not what it found then, which may have been put in since)
            if (kept.TryGetValue("state", out object said) && said is string words && state.Length == 0) { int found = words.IndexOf(": ", StringComparison.Ordinal); state = found > 0 ? words.Substring(0, found) : words; }
        }

        static string Text(Dictionary<string, object> map, string key) => map.TryGetValue(key, out object value) && value is string s ? s : "";

        /// <summary>What is known kept again (Updater, when the player goes back from a pre-release).</summary>
        internal static void KeepNow() => Keep(Listing.All);

        static void Keep(IList<Listed> list)
        {
            try
            {
                var s = new StringBuilder("{\n  \"state\": " + Json.Quote(state) + ",\n  \"by\": " + Json.Quote(older ? "" : Kit.Version) + ",\n  \"mods\": {");
                bool first = true;
                foreach (Listed one in list)
                {
                    if (one.LatestAt == default(DateTime)) continue;
                    s.Append(first ? "\n" : ",\n").Append("    ").Append(Json.Quote(one.Id)).Append(": { \"latest\": ").Append(Json.Quote(one.Latest)).Append(", \"from\": ").Append(Json.Quote(one.LatestFrom))
                     .Append(", \"page\": ").Append(Json.Quote(one.LatestPage)).Append(", \"at\": \"").Append(one.LatestAt.Ticks.ToString(CultureInfo.InvariantCulture)).Append("\", \"notes\": ").Append(Json.Quote(one.LatestNotes))
                     .Append(", \"zip\": ").Append(Json.Quote(one.LatestZip)).Append(", \"zipBytes\": \"").Append(one.LatestZipBytes.ToString(CultureInfo.InvariantCulture)).Append("\"")
                     .Append(", \"what\": ").Append(Json.Quote(one.LatestWhat))
                     .Append(", \"pre\": ").Append(Json.Quote(one.Pre)).Append(", \"preWhat\": ").Append(Json.Quote(one.PreWhat)).Append(", \"prePage\": ").Append(Json.Quote(one.PrePage))
                     .Append(", \"preZip\": ").Append(Json.Quote(one.PreZip)).Append(", \"preZipBytes\": \"").Append(one.PreZipBytes.ToString(CultureInfo.InvariantCulture)).Append("\"")
                     .Append(", \"titledPre\": ").Append(Json.Quote(one.LatestPre ? "yes" : "")).Append(", \"before\": ").Append(Json.Quote(one.Before)).Append(", \"beforeZip\": ").Append(Json.Quote(one.BeforeZip))
                     .Append(", \"beforeZipBytes\": \"").Append(one.BeforeZipBytes.ToString(CultureInfo.InvariantCulture)).Append("\", \"left\": ").Append(Json.Quote(one.Left)).Append(" }");
                    first = false;
                }
                s.Append("\n  }\n}\n");
                Directory.CreateDirectory(Kit.Folder);
                System.IO.File.WriteAllText(File, s.ToString());
            }
            catch (Exception ex) { Kit.Log("Keystone", "could not keep what was learnt online: " + ex.Message); }
        }

        /// <summary>
        /// Look, in the background, if the player allows it: for every mod not looked at in the last few hours (with now: in the last
        /// ten minutes).
        /// </summary>
        internal static void Look(MonoBehaviour host, bool now)
        {
            if (Allowed && !looking && host != null) host.StartCoroutine(Run(host, now));
        }

        /// <summary>(Since 0.16.2, for "Update all": it brought in only what the last look had found, up to a day before.) Every mod looked at now and waited for, but for those looked at in the last ten minutes.</summary>
        internal static IEnumerator Fresh(MonoBehaviour host)
        {
            while (looking) yield return null;
            if (Allowed) yield return host.StartCoroutine(Run(host, true, true));
        }

        /// <summary>One look: the mods it asks about, how far it is and what it found.</summary>
        sealed class Round { public List<Listed> Due; public int Next, Working, Done, Newer, Tests, Failed; }
        static readonly HashSet<string> awaited = new HashSet<string>();
        /// <summary>(Since 0.16.2) Whether this one is still to be looked at in the look going on.</summary>
        public static bool Awaits(Listed one) => looking && one != null && awaited.Contains(one.Id);

        // (Since 0.16.2 several mods at a time: one after another, a second and a half between two questions, a look at forty mods
        // took over two minutes, and until its turn came a mod's page called the version of the day before the newest.)
        static IEnumerator Run(MonoBehaviour host, bool now, bool quiet = false)
        {
            looking = true;
            IList<Listed> list = Listing.All;
            var due = new List<Listed>(); awaited.Clear();
            foreach (Listed one in list)
                if ((Address(one.Remote).Length > 0 || one.GitHub.Length > 0) && (older || (DateTime.UtcNow - one.LatestAt).TotalHours > (now ? Asked : Hours))) { due.Add(one); awaited.Add(one.Id); }
            if (due.Count == 0) { if (now && !quiet) state = "Checked just now, so try again in 10 minutes."; looking = false; yield break; }
            // (those not looked at for longest first: GitHub answers sixty questions an hour)
            due.Sort((a, b) => a.LatestAt.CompareTo(b.LatestAt));
            var round = new Round { Due = due };
            for (int n = 0; n < Together && n < due.Count; n++) { round.Working++; host.StartCoroutine(Several(round)); }
            while (round.Working > 0) { state = "Checking " + Math.Min(round.Done + 1, due.Count) + " of " + due.Count; yield return null; }
            bool every = round.Done == due.Count;                    // (not all: switched off half way)
            int newer = round.Newer, tests = round.Tests, failed = round.Failed; awaited.Clear();
            state = "Checked " + DateTime.Now.ToString("d MMM, HH:mm", CultureInfo.InvariantCulture)
                    + (newer == 0 ? ": up to date" : newer == 1 ? ": 1 update" : ": " + newer + " updates")
                    + (tests > 0 ? ", " + tests + (tests == 1 ? " pre-release" : " pre-releases") : "") + (failed > 0 ? ", " + failed + " failed" : "")
                    + (DateTime.UtcNow < githubResting ? " (GitHub is busy, try again in an hour)" : "");
            if (every) older = false;
            Keep(list);
            looking = false;
        }

        /// <summary>One mod after another, until none is left: a few of these run at a time.</summary>
        static IEnumerator Several(Round round)
        {
            while (Allowed && round.Next < round.Due.Count)
            {
                Listed one = round.Due[round.Next++]; IEnumerator asks = One(one, round);
                while (true)
                {
                    object wait;
                    try { if (!asks.MoveNext()) break; wait = asks.Current; }
                    catch (Exception ex) { round.Failed++; Kit.Log("Keystone", "could not look for a newer " + one.Name + ": " + ex.Message); (asks as IDisposable)?.Dispose(); break; }
                    yield return wait;
                }
                round.Done++; awaited.Remove(one.Id);
            }
            round.Working--;
        }

        /// <summary>(Read beside the game: a mod with long notes has a few hundred thousand letters of them.)</summary>
        static Task<object> Read(string text) => Task.Run(() => { int at = 0; return Json.Read(text, ref at); });

        /// <summary>What is online about one mod.</summary>
        static IEnumerator One(Listed one, Round round)
        {
            string latest = "", notes = "", page = "", from = "", zip = "", what = "";
            string pre = "", preWhat = "", prePage = "", preZip = "";
            long zipBytes = 0, preZipBytes = 0, beforeZipBytes = 0;
            string before = "", beforeZip = "";
            bool heard = false, olderOnly = false, titled = false;
            // Its .version file as its makers keep it online.
            string remote = Address(one.Remote);
            if (remote.Length > 0)
            {
                using (UnityWebRequest ask = Ask(remote, false))
                {
                    yield return ask.SendWebRequest();
                    if (Fine(ask))
                    {
                        Task<object> read = Read(ask.downloadHandler.text); while (!read.IsCompleted) yield return null;
                        if (read.Result is Dictionary<string, object> said)
                        {
                            latest = VersionIn(said);
                            if (latest.Length > 0 && !ForThisGame(said)) { latest = ""; olderOnly = true; }
                            if (latest.Length > 0) { from = "its .version file online"; heard = true; }
                        }
                    }
                }
            }
            // Its releases on GitHub: the latest release's version, what is new in it in a few words, its page and its
            // download. (Since 0.13.0 the list of its newest releases, not only the latest, so that a newer one its makers
            // marked a prerelease is known too: offered on its page as such, never by "Update all".)
            if (one.GitHub.Length > 0 && DateTime.UtcNow > githubResting)
            {
                using (UnityWebRequest ask = Ask("https://api.github.com/repos/" + one.GitHub + "/releases?per_page=10", true))
                {
                    yield return ask.SendWebRequest();
                    if (Fine(ask))
                    {
                        Task<object> read = Read(ask.downloadHandler.text); while (!read.IsCompleted) yield return null;
                        if (read.Result is List<object> releases)
                        {
                            // (newest first: the first that is not a prerelease is what GitHub calls its latest release, and the
                            // first prerelease is the newest one)
                            Dictionary<string, object> full = null, test = null, back = null;
                            foreach (object item in releases)
                            {
                                if (!(item is Dictionary<string, object> release) || Text(release, "draft") == "true" || Text(release, "tag_name").Length == 0) continue;
                                // (A release made before this line of the game came out is for an older game, and no update for
                                // this one. The latest release of the old fork that CKAN's stock configs for EVE name, of 2019 for
                                // KSP 1.8, was called newer than the configs CKAN had installed for EVE Redux.)
                                if (MadeBeforeThisGame(Text(release, "published_at"))) { olderOnly = true; continue; }
                                if (Text(release, "prerelease") == "true") { if (test == null) test = release; }
                                else if (full == null) full = release;
                                // (since 0.16.1: one whose title says it is a pre-release: the newest release before it of an older line, 0.14.4 for 0.15.1)
                                else if (back == null && SaysPre(Text(full, "name")) && Updater.OlderLine(Text(release, "tag_name"), Text(full, "tag_name"))) back = release;
                                if (full != null && test != null && (back != null || !SaysPre(Text(full, "name")))) break;
                            }
                            if (full != null)
                            {
                                string tag = Text(full, "tag_name");
                                if (latest.Length == 0) { latest = tag; from = "GitHub"; }
                                notes = Notes(Text(full, "body"));
                                what = What(Text(full, "body"), Text(full, "name"), one.Name, tag);
                                page = Text(full, "html_url");
                                zip = ZipOf(full, one, out zipBytes);
                                titled = SaysPre(Text(full, "name"));
                                if (back != null) { before = Text(back, "tag_name"); beforeZip = ZipOf(back, one, out beforeZipBytes); }
                                heard = true;
                            }
                            // (a prerelease, only if it is newer than the latest release: an old test of a version since released is not one)
                            if (test != null)
                            {
                                string tag = Text(test, "tag_name");
                                string over = latest.Length > 0 ? latest : one.Version;
                                if (Listing.Newer(Core(tag), Core(over)) > 0)
                                {
                                    pre = tag; preWhat = What(Text(test, "body"), Text(test, "name"), one.Name, tag); prePage = Text(test, "html_url");
                                    preZip = ZipOf(test, one, out preZipBytes);
                                    heard = true;
                                }
                            }
                        }
                    }
                    else if (ask.responseCode == 403 || ask.responseCode == 429)
                        githubResting = DateTime.UtcNow.AddHours(1);              // (GitHub allows sixty such questions an hour from one place without signing in: rest)
                }
            }
            // (all that was found online is for older games: nothing newer for this one)
            if (latest.Length == 0 && olderOnly) { latest = one.Version; from = "online, for older games only"; notes = ""; page = ""; what = ""; heard = true; }
            if (heard)
            {
                one.Latest = Strip(latest); one.LatestNotes = notes; one.LatestPage = page; one.LatestFrom = from; one.LatestAt = DateTime.UtcNow;
                one.LatestZip = zip; one.LatestZipBytes = zipBytes; one.LatestWhat = what;
                one.Pre = Strip(pre); one.PreWhat = preWhat; one.PrePage = prePage; one.PreZip = preZip; one.PreZipBytes = preZipBytes;
                one.LatestPre = titled; one.Before = Strip(before); one.BeforeZip = beforeZip; one.BeforeZipBytes = beforeZipBytes;
                if (one.Behind) round.Newer++;
                else if (one.PreNewer) round.Tests++;
            }
            else round.Failed++;
        }

        /// <summary>An address that may be asked: https only (and, for trying things on a development build, a file on this computer).</summary>
        static string Address(string address)
        {
            address = (address ?? "").Trim();
            if (address.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return address;
#if DEV
            if (address.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) return address;
#endif
            return "";
        }

        static UnityWebRequest Ask(string address, bool github)
        {
            UnityWebRequest ask = UnityWebRequest.Get(address);
            ask.timeout = 20;
            ask.redirectLimit = 5;
            if (!address.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            {
                // (GitHub wants every request to say what is asking; this says which mod, and nothing about the player)
                ask.SetRequestHeader("User-Agent", "Keystone-KSP-mod/" + Kit.Version);
                if (github) ask.SetRequestHeader("Accept", "application/vnd.github+json");
            }
            return ask;
        }

        static bool Fine(UnityWebRequest ask) => !Web.Failed(ask) && ask.downloadHandler != null && !string.IsNullOrEmpty(ask.downloadHandler.text);

        /// <summary>
        /// Whether a .version file online is for this game: by the newest game it names (KSP_VERSION_MAX, else KSP_VERSION),
        /// by major and minor version. A newer version for an older game is no update for this one, as KSP-AVC has it.
        /// </summary>
        static bool ForThisGame(Dictionary<string, object> said)
        {
            object named = said.TryGetValue("KSP_VERSION_MAX", out object max) ? max : said.TryGetValue("KSP_VERSION", out object exact) ? exact : null;
            int major = -1, minor = 0;
            if (named is string text)
            {
                string[] t = text.Trim().Split('.');
                if (!int.TryParse(t[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out major)) major = -1;
                if (t.Length > 1) int.TryParse(t[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out minor);
            }
            else if (named is Dictionary<string, object> parts)
            {
                if (!int.TryParse(Text(parts, "MAJOR"), NumberStyles.Integer, CultureInfo.InvariantCulture, out major)) major = -1;
                int.TryParse(Text(parts, "MINOR"), NumberStyles.Integer, CultureInfo.InvariantCulture, out minor);
            }
            if (major < 0) return true;
            // (since 0.14.0: on KSP Retooled, 1.13, a release for 1.12 is for this game too: Listing.MadeFor)
            return major * 1000 + minor >= Listing.MadeFor;
        }

        /// <summary>
        /// Whether a release was made before this line of the game came out (1.12.0: 24 June 2021; 1.11.0: 17 December 2020):
        /// such a release is for an older game. A GitHub release says nothing of the games it is for; when it was made, it does.
        /// </summary>
        static bool MadeBeforeThisGame(string published)
        {
            if (!DateTime.TryParse(published, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime made)) return false;
            // (1.12's day on KSP Retooled too, 1.13 and on, which runs 1.12's mods: since 0.14.0)
            DateTime began = Versioning.version_major == 1 && Versioning.version_minor >= 12 ? new DateTime(2021, 6, 24, 0, 0, 0, DateTimeKind.Utc)
                : Versioning.version_major == 1 && Versioning.version_minor == 11 ? new DateTime(2020, 12, 17, 0, 0, 0, DateTimeKind.Utc) : DateTime.MinValue;
            return made < began;
        }

        static string VersionIn(Dictionary<string, object> said)
        {
            if (!said.TryGetValue("VERSION", out object value)) return "";
            if (value is string text) return text.Trim();
            if (!(value is Dictionary<string, object> parts)) return "";
            string major = Text(parts, "MAJOR"), minor = Text(parts, "MINOR"), patch = Text(parts, "PATCH"), build = Text(parts, "BUILD");
            if (major.Length == 0) return "";
            return major + "." + (minor.Length > 0 ? minor : "0") + (patch.Length > 0 ? "." + patch : "") + (build.Length > 0 && build != "0" ? "." + build : "");
        }

        /// <summary>(Since 0.16.1) Whether a release's title calls it a pre-release: "Keystone 0.16.0 (prerelease)".</summary>
        static bool SaysPre(string title)
        {
            string t = (title ?? "").Replace("-", "").Replace(" ", "");
            return t.IndexOf("(prerelease)", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static string Strip(string version)
        {
            version = (version ?? "").Trim();
            if (version.Length > 1 && (version[0] == 'v' || version[0] == 'V') && char.IsDigit(version[1])) version = version.Substring(1);
            return version;
        }

        /// <summary>
        /// (Since 0.13.0, the owner: "it should show what's new, at least for our mods, but with no AI subtext gibberish:
        /// literally just the simplest couple words that describe what's in it, and then a link to the GitHub".) What is new
        /// in a release in a few words: a line "&lt;!-- keystone: Smoke as moving air --&gt;" in its notes, which GitHub's
        /// page does not show; else its title, where the title says more than the mod's name, its version and "release";
        /// else nothing, and the link to its page says it all.
        /// </summary>
        internal static string What(string body, string title, string modName, string tag)
        {
            // (the line must stand alone, and of several the last is taken: notes that tell mod authors how to write one, as
            // Keystone 0.13.0's do, hold an example in a sentence, which its first cut showed as its own words in session 382;
            // the real line is put last)
            string found = null;
            foreach (string raw in (body ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length < 7 || !line.StartsWith("<!--", StringComparison.Ordinal) || !line.EndsWith("-->", StringComparison.Ordinal)) continue;
                string inside = line.Substring(4, line.Length - 7).Trim();
                if (inside.StartsWith("keystone:", StringComparison.OrdinalIgnoreCase)) found = inside.Substring("keystone:".Length);
            }
            if (found != null) return Few(found);
            // (the mod's name only where the title begins with it: "Fixed Scatterer's crash" keeps its words)
            string t = (title ?? "").Trim(), name = (modName ?? "").Trim();
            if (name.Length > 0 && t.StartsWith(name, StringComparison.OrdinalIgnoreCase)) t = t.Substring(name.Length);
            t = " " + t + " ";
            foreach (string drop in new[] { tag ?? "", Strip(tag) })
                if (drop.Trim().Length > 0) t = Replace(t, drop.Trim(), " ");
            // (words that say only that it is a release, and version numbers: what is left must say something of its own, in
            // words other than "for KSP" and the like: "Release 187 for KSP 1.12.x" says nothing, "1.4.2 - Bug fixes" does)
            var kept = new StringBuilder();
            int meaning = 0;
            foreach (string word in t.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string bare = word.Trim('-', ':', '|', '(', ')', '[', ']', ',', '.', '_', '/').ToLowerInvariant();
                if (bare.Length == 0 || bare == "release" || bare == "prerelease" || bare == "pre-release" || bare == "version" || VersionLike(bare)) continue;
                kept.Append(kept.Length > 0 ? " " : "").Append(word.Trim('-', ':', '|', ',', '_', '/', ' '));
                if (Array.IndexOf(Empty, bare) < 0) foreach (char c in bare) if (char.IsLetter(c)) meaning++;
            }
            string left = kept.ToString().Trim('-', ':', '|', ',', ' ');
            return meaning >= 3 ? Few(left) : "";
        }

        // (words that say nothing of what is new by themselves)
        static readonly string[] Empty = { "for", "ksp", "ksp1", "kerbal", "space", "program", "and", "the", "of", "to", "a", "an", "in", "on", "with",
                                           "update", "build", "new", "hotfix", "fix", "patch", "x", "rc", "beta", "alpha", "pre", "test", "dev" };

        // ("1.12.1-187", "v0.0878", "2024-05-01", "1.12.x": a version, a date or a number, and no words)
        static bool VersionLike(string word)
        {
            string w = word.Length > 1 && (word[0] == 'v' || word[0] == 'r') && char.IsDigit(word[1]) ? word.Substring(1) : word;
            bool digit = false;
            foreach (char c in w)
            {
                if (char.IsDigit(c)) digit = true;
                else if (c != '.' && c != '-' && c != '_' && c != '+' && c != 'x') return false;
            }
            return digit;
        }

        static string Few(string text)
        {
            text = (text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            return text.Length <= 80 ? text : text.Substring(0, 77).TrimEnd() + "...";
        }

        static string Replace(string text, string what, string with)
        {
            for (int at = text.IndexOf(what, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(what, at + with.Length, StringComparison.OrdinalIgnoreCase))
                text = text.Substring(0, at) + with + text.Substring(at + what.Length);
            return text;
        }

        /// <summary>
        /// A prerelease's tag as the version it comes before: "v0.14.0-pre.1" is a test of 0.14.0, not something newer than
        /// it (the numbers alone, 0.14.0.1, would say it is).
        /// </summary>
        internal static string Core(string tag)
        {
            string v = Strip(tag);
            foreach (string mark in new[] { "-pre", ".pre", "-rc", "-beta", "-alpha", "-dev", "-test" })
            {
                int at = v.IndexOf(mark, StringComparison.OrdinalIgnoreCase);
                if (at > 0) v = v.Substring(0, at);
            }
            return v;
        }

        /// <summary>A release's download, for Updater: the zip named after one of the mod's folders, or the only zip there is.</summary>
        static string ZipOf(Dictionary<string, object> release, Listed one, out long bytes)
        {
            string zip = "";
            bytes = 0;
            if (!(release.TryGetValue("assets", out object assets) && assets is List<object> files)) return "";
            int zips = 0;
            foreach (object f in files)
            {
                if (!(f is Dictionary<string, object> asset)) continue;
                string name = Text(asset, "name"), url = Text(asset, "browser_download_url");
                if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) continue;
                zips++;
                bool named = one.Folders.Exists(folder => folder.Length > 0 && name.StartsWith(folder, StringComparison.OrdinalIgnoreCase));
                if (named || zip.Length == 0)
                {
                    zip = url;
                    long.TryParse(Text(asset, "size"), NumberStyles.Integer, CultureInfo.InvariantCulture, out bytes);
                    if (named) break;
                }
            }
            if (zips > 1 && !one.Folders.Exists(folder => folder.Length > 0 && Path.GetFileName(zip).StartsWith(folder, StringComparison.OrdinalIgnoreCase))) { zip = ""; bytes = 0; }
            return zip;
        }

        /// <summary>The first lines of a release's notes, without the marks that make headings and lists on GitHub.</summary>
        static string Notes(string body)
        {
            var s = new StringBuilder();
            // (since 0.13.0: without the comments GitHub's page does not show, Keystone's line of what is new among them)
            string b = body ?? "";
            for (int i = b.IndexOf("<!--", StringComparison.Ordinal); i >= 0; i = b.IndexOf("<!--", i, StringComparison.Ordinal))
            {
                int j = b.IndexOf("-->", i + 4, StringComparison.Ordinal);
                if (j < 0) break;
                b = b.Substring(0, i) + b.Substring(j + 3);
            }
            foreach (string raw in b.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim().TrimStart('#', '*', '-', '>', ' ').Replace("**", "").Replace("`", "").Trim();
                if (line.Length == 0) continue;
                if (s.Length + line.Length > Longest) { s.Append("..."); break; }
                if (s.Length > 0) s.Append('\n');
                s.Append(line);
            }
            return s.ToString();
        }

#if DEV
        /// <summary>
        /// (For the development build: the whole look, with every request sent to a file on this computer instead of the
        /// network: each mod's own .version file in GameData, as if it were the copy online. Nothing leaves the computer.)
        /// </summary>
        public static string TryOffline()
        {
            // (every address pointed at a file here before the switch goes on: switching it on with the window open looks at once)
            int pointed = 0;
            foreach (Listed one in Listing.All)
            {
                one.GitHub = ""; one.Remote = "";
                foreach (string folder in one.Folders)
                {
                    if (folder.Length == 0) continue;
                    string[] files = Directory.GetFiles(KSPUtil.ApplicationRootPath + "GameData/" + folder, "*.version", SearchOption.AllDirectories);
                    if (files.Length > 0) { one.Remote = "file://" + Path.GetFullPath(files[0]); pointed++; break; }
                }
            }
            foreach (Listed one in Listing.All) one.LatestAt = default(DateTime);
            if (!Allowed) Kit.OnlineSwitch.Value = true;
            Look(Host.Instance, true);
            return "looking at " + pointed + " local .version files as if online";
        }

        /// <summary>(For the development build: what the window's "Look now" does, from outside.)</summary>
        public static string LookNow() { foreach (Listed one in Listing.All) one.LatestAt = default(DateTime); Look(Host.Instance, true); return Allowed ? "looking" : "not allowed: the online switch is off"; }

        /// <summary>(For the development build: after TryOffline, the switch off again, the real addresses back, and what was learnt forgotten.)</summary>
        public static string Forget()
        {
            if (Allowed) Kit.OnlineSwitch.Value = false;
            try { if (System.IO.File.Exists(File)) System.IO.File.Delete(File); } catch (Exception) { }
            state = "";
            Listing.Again();
            return "forgotten";
        }
#endif
    }
}

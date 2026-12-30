using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;

namespace Keystone
{
    /// <summary>
    /// (Since 0.16.0.) Other people's mods that bring out more in Keystone's: BD Armory, whose shells and bombs Volumetric
    /// Explosions draws; TUFX, which Natural Light's film stands on (the owner, 2026-12-28: "if any mods would improve our mods,
    /// they are listed in Keystone. You can download them from their GitHub if they have it there, or from Ckan, with a button in
    /// Keystone").
    ///
    /// The list is a short one kept by hand (friends.json, written by tools/friends/make.py): each mod with what it adds, to which
    /// of Keystone's, and the zips it comes in, with all it needs. A copy of it is inside the library; where the player lets
    /// Keystone look online, the newer one is read from Keystone's own repository, at most once a day.
    ///
    /// Nothing is fetched until the player has pressed the button, been shown what comes from where and how big it is, and
    /// pressed again. Each zip comes from its makers' own releases on GitHub over https and from nowhere else, and goes in only if
    /// it is, byte for byte, the one the list was made with (its SHA-256). It is unpacked outside GameData first. Then all that is
    /// needed goes in or none of it does, and nothing that is there already is written over: what is installed stays as it is. These
    /// are new folders, which the game has nothing open in, so that they need not wait for it to close as an update does; they are
    /// used from the next start, and until then can be taken out again by a button (into Keystone/Replaced, not deleted).
    /// </summary>
    public static partial class Friends
    {
        /// <summary>One zip on its makers' GitHub releases: what of it goes where, and what shows that it is installed already.</summary>
        public sealed class Pack
        {
            public string Id = "", Name = "", Version = "", Address = "", Sha256 = "";
            public long Bytes;
            /// <summary>Each {how: find, path or file; what; the folder in GameData it goes into ("": GameData itself); names left out, "/" between them}.</summary>
            public readonly List<string[]> Put = new List<string[]>();
            public readonly List<string> There = new List<string>();
        }

        /// <summary>One mod of the list.</summary>
        public sealed class One
        {
            public string Id = "", Name = "", By = "", Page = "", Adds = "", Version = "", Licence = "", Big = "";
            /// <summary>The folders of Keystone's mods it goes well with.</summary>
            public readonly List<string> Goes = new List<string>();
            public readonly List<Pack> Packs = new List<Pack>();
            public readonly List<string> There = new List<string>();
            /// <summary>What to mind: {a mod's folder ("": always), the version it is mended in, the words}.</summary>
            public readonly List<string[]> Minds = new List<string[]>();
            /// <summary>What rules it out here: {what is there, " " between them, the words}.</summary>
            public readonly List<string[]> Unless = new List<string[]>();
        }

        const string Address = "https://raw.githubusercontent.com/IshiakiZ/ksp-keystone/main/src/Keystone/friends.json";
        const long Biggest = 400L * 1024 * 1024;

        static List<One> ones;
        static string made = "";
        static bool asking;
        static DateTime askedAt = DateTime.MinValue;

        static string Root => Path.GetFullPath(KSPUtil.ApplicationRootPath);
        static string GameData => Path.Combine(Root, "GameData");
        static string Kept => Kit.Folder + "friends-online.json";

        /// <summary>The day the list in use was made.</summary>
        public static string Made { get { Load(); return made; } }

        /// <summary>Every mod of the list, the strongest first.</summary>
        public static IList<One> All { get { Load(); return ones; } }

        // ---------------------------------------------------------------- the list

        static void Load()
        {
            if (ones != null) return;
            ones = new List<One>();
            try { ones = Read(Built, out made); }
            catch (Exception ex) { Kit.Log("Keystone", "the list of mods that go well with these could not be read: " + ex.Message); }
            try
            {
                if (!File.Exists(Kept)) return;
                List<One> newer = Read(File.ReadAllText(Kept), out string day);
                if (string.CompareOrdinal(day, made) > 0 && newer.Count > 0) { ones = newer; made = day; }
            }
            catch (Exception ex) { Kit.Log("Keystone", "the newer list of mods kept from online could not be read: " + ex.Message); }
        }

        /// <summary>
        /// The list out of its text. Anything in it that is not as it must be (a zip anywhere but on a GitHub release, no SHA-256, a
        /// place outside GameData) leaves that mod without a button; a form this version does not know is no list at all.
        /// </summary>
        static List<One> Read(string text, out string day)
        {
            int at = 0;
            var all = Json.Read(text, ref at) as Dictionary<string, object>;
            if (all == null || Number(all, "form") != 1) throw new Exception("not a list this version can read");
            day = Words(all, "made");
            var packs = new Dictionary<string, Pack>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, object> pair in all["packs"] as Dictionary<string, object>)
            {
                var said = pair.Value as Dictionary<string, object>;
                var p = new Pack { Id = pair.Key, Name = Words(said, "name"), Version = Words(said, "version"), Address = Words(said, "zip"), Sha256 = Words(said, "sha256"), Bytes = Number(said, "bytes") };
                foreach (object one in Many(said, "put"))
                {
                    var rule = one as Dictionary<string, object>;
                    string how = Words(rule, "find").Length > 0 ? "find" : Words(rule, "path").Length > 0 ? "path" : "file";
                    var skip = new List<string>();
                    foreach (object name in Many(rule, "skip")) skip.Add(name as string ?? "");
                    p.Put.Add(new[] { how, Words(rule, how), Words(rule, "to"), string.Join("/", skip.ToArray()) });
                }
                foreach (object there in Many(said, "there")) p.There.Add(there as string ?? "");
                if (Sound(p)) packs[p.Id] = p;
            }
            var list = new List<One>();
            foreach (object item in Many(all, "mods"))
            {
                var said = item as Dictionary<string, object>;
                var one = new One { Id = Words(said, "id"), Name = Words(said, "name"), By = Words(said, "by"), Page = Words(said, "page"), Adds = Words(said, "adds"),
                                    Version = Words(said, "version"), Licence = Words(said, "licence"), Big = Words(said, "big") };
                foreach (object goes in Many(said, "goes")) one.Goes.Add(goes as string ?? "");
                foreach (object there in Many(said, "there")) one.There.Add(there as string ?? "");
                bool whole = true;
                foreach (object name in Many(said, "packs")) if (packs.TryGetValue(name as string ?? "", out Pack p)) one.Packs.Add(p); else whole = false;
                if (!whole) one.Packs.Clear();
                foreach (object mind in Many(said, "minds")) { var m = mind as Dictionary<string, object>; one.Minds.Add(new[] { Words(m, "mod"), Words(m, "before"), Words(m, "say") }); }
                foreach (object not in Many(said, "unless"))
                {
                    var n = not as Dictionary<string, object>;
                    var what = new List<string>();
                    foreach (object there in Many(n, "there")) what.Add(there as string ?? "");
                    one.Unless.Add(new[] { string.Join(" ", what.ToArray()), Words(n, "say") });
                }
                if (one.Id.Length > 0 && one.Name.Length > 0 && one.Page.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) list.Add(one);
            }
            return list;
        }

        static bool Sound(Pack p)
        {
            if (!FromReleases(p.Address) || p.Bytes <= 0 || p.Bytes > Biggest || p.Put.Count == 0 || p.There.Count == 0 || p.Sha256.Length != 64) return false;
            foreach (char c in p.Sha256) if (!Uri.IsHexDigit(c)) return false;
            foreach (string[] rule in p.Put)
            {
                if (rule[1].Length == 0) return false;
                foreach (string part in (rule[1] + "/" + rule[2]).Split('/')) if (part == ".." || part.IndexOfAny(new[] { ':', '\\' }) >= 0) return false;
            }
            return true;
        }

        /// <summary>A file of a GitHub release, over https (and, on the development build, a file on this computer, for trying it).</summary>
        static bool FromReleases(string address)
        {
#if DEV
            if (address.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) return true;
#endif
            return address.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase) && address.IndexOf("/releases/download/", StringComparison.OrdinalIgnoreCase) > 0
                   && address.IndexOf("..", StringComparison.Ordinal) < 0;
        }

        static string Words(Dictionary<string, object> map, string key) => map != null && map.TryGetValue(key, out object value) && value is string s ? s : "";
        static long Number(Dictionary<string, object> map, string key)
        {
            if (map == null || !map.TryGetValue(key, out object value) || value == null) return 0;
            return long.TryParse(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out long n) ? n : 0;
        }
        static List<object> Many(Dictionary<string, object> map, string key) => map != null && map.TryGetValue(key, out object value) && value is List<object> list ? list : new List<object>();

        /// <summary>The page was opened: the list read again from Keystone's repository, where the player lets Keystone look online, once a day.</summary>
        public static void Look(MonoBehaviour host)
        {
            Load();
            if (!Online.Allowed || asking || host == null || (DateTime.UtcNow - askedAt).TotalHours < 1.0) return;
            try { if (File.Exists(Kept) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(Kept)).TotalHours < 20.0) return; } catch (Exception) { }
            host.StartCoroutine(Ask());
        }

        static IEnumerator Ask()
        {
            asking = true; askedAt = DateTime.UtcNow;
            using (UnityWebRequest ask = UnityWebRequest.Get(Address))
            {
                ask.timeout = 20;
                ask.SetRequestHeader("User-Agent", "Keystone-KSP-mod/" + Kit.Version);
                yield return ask.SendWebRequest();
                if (!Web.Failed(ask) && ask.downloadHandler != null)
                    try
                    {
                        string text = ask.downloadHandler.text;
                        List<One> newer = Read(text, out string day);
                        if (newer.Count > 0)
                        {
                            File.WriteAllText(Kept, text);
                            if (string.CompareOrdinal(day, made) > 0) { ones = newer; made = day; }
                        }
                    }
                    catch (Exception ex) { Kit.Log("Keystone", "the list of mods online could not be read: " + ex.Message); }
            }
            asking = false;
        }

        // ---------------------------------------------------------------- what is there

        /// <summary>Whether something of this is installed: "folder:Name" in GameData, "library:Name" loaded by the game, "file:Name*" loose in GameData.</summary>
        static bool There(string what)
        {
            int colon = what.IndexOf(':');
            if (colon < 0) return false;
            string kind = what.Substring(0, colon), name = what.Substring(colon + 1);
            if (kind == "library")
            {
                foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
                    try { if (a.assembly != null && string.Equals(a.assembly.GetName().Name, name, StringComparison.OrdinalIgnoreCase)) return true; } catch (Exception) { }
                return false;
            }
            try
            {
                if (kind == "file") return Directory.GetFiles(GameData, name).Length > 0;
                // (whatever its letters' case, where the disk minds it)
                foreach (string f in Directory.GetDirectories(GameData)) if (string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch (Exception) { }
            return false;
        }

        static bool Any(List<string> what) { foreach (string w in what) if (There(w)) return true; return false; }

        /// <summary>Whether the mod is installed (or was put in from here, to be used from the next start).</summary>
        public static bool Installed(One one) => Any(one.There);

        /// <summary>What of it is still to be fetched.</summary>
        public static List<Pack> Missing(One one)
        {
            var list = new List<Pack>();
            foreach (Pack p in one.Packs) if (!Any(p.There)) list.Add(p);
            return list;
        }

        /// <summary>Why it is not for this game ("" if nothing stands against it).</summary>
        public static string Against(One one)
        {
            foreach (string[] not in one.Unless) foreach (string what in not[0].Split(' ')) if (what.Length > 0 && There(what)) return not[1];
            return "";
        }

        /// <summary>What to mind of it here, a sentence each.</summary>
        public static List<string> Minds(One one)
        {
            var list = new List<string>();
            foreach (string[] mind in one.Minds)
            {
                if (mind[0].Length == 0) { list.Add(mind[2]); continue; }
                foreach (Listed l in Listing.All)
                    if (l.Folders.Contains(mind[0]) && Listing.Newer(mind[1], l.Version) > 0) { list.Add(mind[2]); break; }
            }
            return list;
        }

        /// <summary>Those of Keystone's mods it goes well with that are installed, by their names.</summary>
        public static List<string> With(One one)
        {
            var list = new List<string>();
            foreach (string folder in one.Goes)
                foreach (Listed l in Listing.All)
                    if ((l.ModName != null || l.Base) && l.Folders.Contains(folder) && !list.Contains(l.Name)) { list.Add(l.Name); break; }
            return list;
        }

        // ---------------------------------------------------------------- fetching it

        static One at;
        static volatile string doing = "";
        static float share;
        static volatile bool stop;
        static readonly Dictionary<string, string> said = new Dictionary<string, string>();
        static readonly Dictionary<string, List<string>> put = new Dictionary<string, List<string>>();       // (what went in from here since the game started, by mod: its places)

        public static bool Busy => at != null;
        public static bool Fetching(One one) => at == one;
        public static string Doing => doing;
        public static float Share => share;
        public static void Stop() => stop = true;
        public static string Said(One one) => said.TryGetValue(one.Id, out string words) ? words : "";
        /// <summary>Whether it was put in from here since the game started: it can be taken out again.</summary>
        public static bool PutIn(One one) => put.ContainsKey(one.Id);

        /// <summary>The player has seen what will be fetched and said yes.</summary>
        public static void Get(MonoBehaviour host, One one)
        {
            if (Busy || host == null || one == null || one.Packs.Count == 0) return;
            host.StartCoroutine(Fetch(one));
        }

        static IEnumerator Fetch(One one)
        {
            at = one; stop = false; share = 0f; doing = "Starting..."; said.Remove(one.Id); gameDataFor = GameData; stagesFor = Stages;
            List<Pack> need = Missing(one);
            string stage = Path.Combine(Stages, Safe(one.Id) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            string wrong = need.Count == 0 ? "you have it already" : "";
            long all = 0, before = 0;
            foreach (Pack p in need) all += p.Bytes;
            if (wrong.Length == 0)
            {
                double free = -1.0;
                bool windows = Application.platform == RuntimePlatform.WindowsPlayer;
                string stages = Stages;
                var first = new Aside(() =>
                {
                    // (what a fetch left when the game was closed in the middle of it, or when a file of it was still held)
                    if (Directory.Exists(stages)) foreach (string old in Directory.GetDirectories(stages)) Tidy(old);
                    Directory.CreateDirectory(stage);
                    free = Room(stage, windows);
                });
                float from = Time.realtimeSinceStartup;
                while (!first.Done && Time.realtimeSinceStartup - from < 15f) yield return null;
                if (first.Trouble != null) wrong = first.Trouble;
                // (the zip, what it holds and room to spare; a disk that does not say is not waited for)
                else if (free >= 0.0 && free < 5.0 * all + 200.0 * 1024.0 * 1024.0) wrong = "not enough disk space";
            }
            var zips = new List<string>();
            for (int n = 0; n < need.Count && wrong.Length == 0; n++)
            {
                Pack p = need[n];
                string zip = Path.Combine(stage, Safe(p.Id) + ".zip");
                using (var ask = new UnityWebRequest(p.Address, UnityWebRequest.kHttpVerbGET))
                {
                    ask.downloadHandler = new DownloadHandlerFile(zip) { removeFileOnAbort = true };
                    ask.redirectLimit = 6;
                    if (!p.Address.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) ask.SetRequestHeader("User-Agent", "Keystone-KSP-mod/" + Kit.Version);
                    UnityWebRequestAsyncOperation going = ask.SendWebRequest();
                    ulong had = 0;
                    float last = Time.realtimeSinceStartup;
                    while (!going.isDone)
                    {
                        if (ask.downloadedBytes != had) { had = ask.downloadedBytes; last = Time.realtimeSinceStartup; }
                        // (stopped by the player; nothing more for forty seconds; or more than the file can be)
                        if (stop) wrong = "stopped";
                        else if (Time.realtimeSinceStartup - last > 40f) wrong = "nothing more came of " + p.Name;
                        else if (had > (ulong)p.Bytes + 65536UL) wrong = p.Name + " is not the file it should be (it is bigger)";
                        if (wrong.Length > 0) { ask.Abort(); break; }
                        share = all > 0 ? (float)((before + (double)had) / all) : 0f;
                        doing = "Downloading " + Updater.Size(before + (long)had) + " of " + Updater.Size(all);
                        yield return null;
                    }
                    if (wrong.Length == 0 && Web.Failed(ask)) wrong = "could not fetch " + p.Name + ": " + (ask.error ?? "no answer");
                }
                before += p.Bytes;
                zips.Add(zip);
            }
            var laid = new List<string[]>();
            if (wrong.Length == 0)
            {
                // (aside: tens of megabytes to read through and unpack, which would hold the game still for seconds)
                share = 1f; doing = "Unpacking...";
                List<string> places = null;
                var work = new Aside(() =>
                {
                    for (int n = 0; n < need.Count; n++)
                    {
                        Unpack(need[n], zips[n], Path.Combine(stage, Safe(need[n].Id)), laid);
                        File.Delete(zips[n]);                                          // (Keystone's own copy of the download)
                        if (stop) throw new Exception("stopped");
                    }
                    doing = "Installing...";
                    places = GoIn(laid);
                });
                while (!work.Done) yield return null;
                if (work.Trouble != null) wrong = work.Trouble;
                else
                {
                    if (!put.TryGetValue(one.Id, out List<string> had)) put[one.Id] = had = new List<string>();
                    had.AddRange(places);
                }
            }
            var tidied = new Aside(() => Tidy(stage));
            while (!tidied.Done) yield return null;
            if (wrong.Length > 0)
            {
                said[one.Id] = wrong == "stopped" ? "Stopped" : "Not installed: " + wrong.TrimEnd('.');
                Kit.Log("Keystone", one.Name + " was not put in: " + wrong);
            }
            else
            {
                var names = new List<string>();
                foreach (Pack p in need) names.Add(p.Name + " " + p.Version);
                said[one.Id] = "Installed. Restart the game to use it.";
                Kit.Log("Keystone", one.Name + " put in from its makers' releases: " + string.Join(", ", names.ToArray()) + "; " + string.Join(", ", put[one.Id].ToArray()));
                Listing.Again();
            }
            doing = ""; at = null;
        }

        /// <summary>
        /// Work done on a thread of its own while the game runs on; Trouble: what went wrong (null: nothing). No question to a disk is
        /// asked on the game's own thread here: in the first try of this page the game stood still for 21 s twice over, at the question
        /// how much room was left (Room).
        /// </summary>
        sealed class Aside
        {
            public string Trouble;
            bool done;
            public bool Done => Volatile.Read(ref done);
            public Aside(Action work)
            {
                new Thread(() =>
                {
                    try { work(); }
                    catch (Exception ex) { Trouble = ex.Message; }
                    Volatile.Write(ref done, true);
                }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
            }
        }

        /// <summary>One zip read through and unpacked into a folder of its own, outside GameData; laid: each {what was unpacked, its place}.</summary>
        static void Unpack(Pack p, string zip, string into, List<string[]> laid)
        {
            byte[] z = File.ReadAllBytes(zip);
            using (SHA256 hash = SHA256.Create())
            {
                var sum = new StringBuilder();
                foreach (byte b in hash.ComputeHash(z)) sum.Append(b.ToString("x2"));
                if (!string.Equals(sum.ToString(), p.Sha256, StringComparison.OrdinalIgnoreCase)) throw new Exception(p.Name + " is not the file the list was made with (its SHA-256 is another)");
            }
            List<Zip.Entry> files = Zip.Read(z);
            var names = new List<string>();
            foreach (Zip.Entry e in files)
            {
                string name = e.Name.Replace('\\', '/');
                if (name.StartsWith("/") || name.Contains(":") || Array.IndexOf(name.Split('/'), "..") >= 0) throw new Exception("a file in " + p.Name + " is named " + name);
                names.Add(name);
            }
            foreach (string[] rule in p.Put)
            {
                string from = Topmost(names, rule[0], rule[1]);
                if (from == null) throw new Exception(p.Name + "'s download holds no " + rule[1]);
                string leaf = from.Substring(from.LastIndexOf('/') + 1), to = rule[2].Length > 0 ? rule[2] + "/" + leaf : leaf;
                if (string.Equals(to.Split('/')[0], "Squad", StringComparison.OrdinalIgnoreCase) || string.Equals(to.Split('/')[0], "SquadExpansion", StringComparison.OrdinalIgnoreCase)) throw new Exception(p.Name + "'s download holds the game's own files");
                string[] skip = rule[3].Split('/');
                int count = 0;
                for (int n = 0; n < files.Count; n++)
                {
                    string name = names[n];
                    if (name.EndsWith("/") || files[n].Folder || !(name == from || name.StartsWith(from + "/", StringComparison.Ordinal))) continue;
                    string rest = name.Substring(from.Length);
                    bool left = false;
                    foreach (string part in rest.Split('/')) if (part.Length > 0 && Array.Exists(skip, s => string.Equals(s, part, StringComparison.OrdinalIgnoreCase))) left = true;
                    if (left) continue;
                    string file = Path.GetFullPath(Path.Combine(into, (to + rest).Replace('/', Path.DirectorySeparatorChar)));
                    if (!file.StartsWith(Path.GetFullPath(into) + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new Exception("a file in " + p.Name + " would go outside its folder: " + name);
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    File.WriteAllBytes(file, Zip.Bytes(z, files[n]));
                    count++;
                }
                if (count == 0) throw new Exception(p.Name + "'s download holds nothing in " + rule[1]);
                string way = to.Replace('/', Path.DirectorySeparatorChar);
                laid.Add(new[] { Path.Combine(into, way), Path.Combine(GameDataFor, way) });
            }
        }

        // (the game's folders asked for once on the game's own thread: Unity answers on no other)
        static string gameDataFor, stagesFor;
        static string GameDataFor => gameDataFor;

        /// <summary>The place in the zip a rule means, as CKAN reads it: the topmost folder so named (find; its name may be two folders deep), exactly that (path), or the topmost loose file so named (file, * for any letters).</summary>
        internal static string Topmost(List<string> names, string how, string what)
        {
            string best = null;
            int depth = int.MaxValue;
            string[] want = what.Split('/');
            foreach (string name in names)
            {
                string[] parts = name.TrimEnd('/').Split('/');
                bool folder = name.EndsWith("/");
                if (how == "file")
                {
                    if (folder || parts.Length >= depth || !Like(parts[parts.Length - 1], what)) continue;
                    best = name; depth = parts.Length;
                    continue;
                }
                int last = (folder ? parts.Length : parts.Length - 1) - want.Length;
                for (int k = 0; k <= (how == "path" ? Math.Min(0, last) : last); k++)
                {
                    bool same = true;
                    for (int m = 0; m < want.Length && same; m++) same = string.Equals(parts[k + m], want[m], StringComparison.OrdinalIgnoreCase);
                    if (!same) continue;
                    if (k + want.Length < depth) { depth = k + want.Length; best = string.Join("/", parts, 0, depth); }
                    break;
                }
            }
            return best;
        }

        static bool Like(string name, string pattern)
        {
            string[] parts = pattern.Split('*');
            if (parts.Length == 1) return string.Equals(name, pattern, StringComparison.OrdinalIgnoreCase);
            if (!name.StartsWith(parts[0], StringComparison.OrdinalIgnoreCase) || !name.EndsWith(parts[parts.Length - 1], StringComparison.OrdinalIgnoreCase)) return false;
            int from = parts[0].Length;
            for (int n = 1; n < parts.Length - 1; n++) { int k = name.IndexOf(parts[n], from, StringComparison.OrdinalIgnoreCase); if (k < 0) return false; from = k + parts[n].Length; }
            return from <= name.Length - parts[parts.Length - 1].Length;
        }

        /// <summary>All of it moved into GameData, or none: where one cannot go in, those before it are taken back out. The places it has gone to. (Aside.)</summary>
        static List<string> GoIn(List<string[]> laid)
        {
            var moved = new List<string[]>();
            try
            {
                foreach (string[] way in laid)
                {
                    // (never over what is there)
                    if (Directory.Exists(way[1]) || File.Exists(way[1])) { Kit.Log("Keystone", "left as it was: " + way[1]); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(way[1]));
                    Moved(way[0], way[1], true);
                    moved.Add(way);
                }
            }
            catch (Exception)
            {
                foreach (string[] way in moved) try { Moved(way[1], way[0], false); } catch (Exception back) { Kit.Log("Keystone", way[1] + " could not be taken back out: " + back.Message); }
                throw;
            }
            var places = new List<string>();
            foreach (string[] way in moved) places.Add(way[1]);
            return places;
        }

        /// <summary>
        /// A folder or a file moved. A virus scanner reads through what has just been written, and Windows moves no folder in which a
        /// file is open ("Access to the path is denied": three of the first twelve mods this page fetched, 2026-12-28): tried again
        /// for twenty seconds, and then, if copy, copied instead. (Aside: it waits.)
        /// </summary>
        static void Moved(string from, string to, bool copy)
        {
            for (int n = 0; ; n++)
                try { if (File.Exists(from)) File.Move(from, to); else Directory.Move(from, to); return; }
                catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && (n < 80 || copy))
                {
                    if (n >= 80) break;
                    if (n == 6) doing = "Files are busy, trying again...";
                    Thread.Sleep(250);
                }
            Copied(from, to);
        }

        /// <summary>Copied file by file, which another program that reads them does not hinder. Where that fails as well, what was copied goes again; what it was copied from is left to Tidy.</summary>
        static void Copied(string from, string to)
        {
            if (File.Exists(to) || Directory.Exists(to)) throw new IOException(Path.GetFileName(to) + " is there already");
            try
            {
                if (File.Exists(from)) { File.Copy(from, to); return; }
                Directory.CreateDirectory(to);
                foreach (string d in Directory.GetDirectories(from, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(Path.Combine(to, d.Substring(from.Length).TrimStart('/', '\\')));
                foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) File.Copy(file, Path.Combine(to, file.Substring(from.Length).TrimStart('/', '\\')));
            }
            catch (Exception)
            {
                try { if (File.Exists(to)) File.Delete(to); else if (Directory.Exists(to)) Directory.Delete(to, true); } catch (Exception) { }
                throw;
            }
        }

        /// <summary>What was put in for this mod since the game started taken out again, into Keystone/Replaced: the game has nothing of it open. (What another mod put in from here needs too stays.)</summary>
        public static void TakeOut(MonoBehaviour host, One one)
        {
            if (Busy || host == null || one == null || !put.ContainsKey(one.Id)) return;
            host.StartCoroutine(Out(one));
        }

        static IEnumerator Out(One one)
        {
            at = one; stop = false; share = 1f; doing = "Removing..."; said.Remove(one.Id);
            List<string> places = put[one.Id];
            bool others = put.Count > 1;
            var still = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (One other in All)
                if (other != one && put.ContainsKey(other.Id))
                    foreach (Pack p in other.Packs) foreach (string there in p.There) if (there.StartsWith("folder:")) still.Add(there.Substring(7));
            string aside = Path.Combine(Path.Combine(Path.Combine(Root, "Keystone"), "Replaced"), Safe(one.Id) + "-taken-out-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            var stuck = new List<string>();
            int left = 0;
            var work = new Aside(() =>
            {
                for (int n = places.Count - 1; n >= 0; n--)
                {
                    string name = Path.GetFileName(places[n]);
                    if (still.Contains(name) || name.StartsWith("ModuleManager", StringComparison.OrdinalIgnoreCase) && others) { left++; continue; }
                    try { Directory.CreateDirectory(aside); Moved(places[n], Path.Combine(aside, name), false); places.RemoveAt(n); }
                    catch (Exception ex) { stuck.Add(name + ": " + ex.Message); }
                }
            });
            while (!work.Done) yield return null;
            if (work.Trouble != null) stuck.Add(work.Trouble);
            if (stuck.Count == 0) put.Remove(one.Id);
            said[one.Id] = stuck.Count > 0 ? "Couldn't remove all of it: " + string.Join("; ", stuck.ToArray()).TrimEnd('.') : "Removed";
            Kit.Log("Keystone", one.Name + " taken out again into " + aside + (stuck.Count > 0 ? "; not " + string.Join("; ", stuck.ToArray()) : ""));
            Listing.Again();
            doing = ""; at = null;
        }

        /// <summary>
        /// The room left on a folder's disk, in bytes (less than nought: not known). Mono's DriveInfo first asks every drive what it is,
        /// and a mapped network drive whose server is away takes 21 s to answer (Cinema Camera met it before: Bodies.cs, Room): on
        /// Windows only this disk is asked, of Windows itself. (Aside.)
        /// </summary>
        static double Room(string folder, bool windows)
        {
            try
            {
                if (windows) return GetDiskFreeSpaceEx(folder, out ulong mine, out ulong size, out ulong left) ? mine : -1.0;
                return new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace;
            }
            catch (Exception) { return -1.0; }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern bool GetDiskFreeSpaceEx(string directory, out ulong freeToCaller, out ulong size, out ulong totalFree);

        /// <summary>Where the downloads are kept and unpacked: a folder of this page's own, beside the updates that wait there.</summary>
        static string Stages => Path.Combine(Path.Combine(Path.Combine(Root, "Keystone"), "Updates"), "More-mods");

        /// <summary>The folder it was unpacked in, this page's own, gone again with what is left in it. (Aside.)</summary>
        static void Tidy(string stage)
        {
            try
            {
                string own = Path.GetFullPath(stagesFor) + Path.DirectorySeparatorChar;
                if (Path.GetFullPath(stage).StartsWith(own, StringComparison.Ordinal) && Directory.Exists(stage)) Directory.Delete(stage, true);
                if (Directory.Exists(stagesFor) && Directory.GetFileSystemEntries(stagesFor).Length == 0) Directory.Delete(stagesFor);
            }
            catch (Exception) { }
        }

        static string Safe(string text)
        {
            var s = new StringBuilder();
            foreach (char c in text ?? "") s.Append(char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_' ? c : '_');
            return s.Length > 0 ? s.ToString() : "_";
        }

        // ---------------------------------------------------------------- CKAN

        static int ckan = -1;

        /// <summary>
        /// Whether a link of the form ckan://name opens CKAN here at that mod. On Windows CKAN asks its user before it takes such links,
        /// and one it took may point to a copy that has gone since: looked up. On Linux it takes them by itself; on a Mac never.
        /// </summary>
        public static bool CkanOpens
        {
            get
            {
                if (ckan < 0)
                {
                    ckan = 0;
                    try
                    {
                        if (Application.platform == RuntimePlatform.LinuxPlayer) ckan = Listing.UsesCkan ? 1 : 0;
                        else if (Application.platform == RuntimePlatform.WindowsPlayer)
                            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"ckan\shell\open\command"))
                            {
                                string command = key != null ? key.GetValue("") as string : null;
                                if (!string.IsNullOrEmpty(command))
                                {
                                    string program = command[0] == '"' && command.IndexOf('"', 1) > 1 ? command.Substring(1, command.IndexOf('"', 1) - 1) : command.Split(' ')[0];
                                    if (File.Exists(program)) ckan = 1;
                                }
                            }
                    }
                    catch (Exception) { ckan = 0; }
                }
                return ckan == 1;
            }
        }

#if DEV
        /// <summary>(Development build.) "say": how the list stands here; "get ID": fetched and put in as the button does, without being asked; "out ID"; "stop"; "said"; "zip PACK FILE": that pack's zip from this computer.</summary>
        public static string Try(string words)
        {
            Load();
            string[] w = (words ?? "say").Trim().Split(new[] { ' ' }, 3);
            One one = null;
            if (w.Length > 1) foreach (One o in ones) if (string.Equals(o.Id, w[1], StringComparison.OrdinalIgnoreCase) || string.Equals(o.Name.Replace(" ", ""), w[1], StringComparison.OrdinalIgnoreCase)) one = o;
            if (w[0] == "get" && one != null) { Get(Host.Instance, one); return Busy ? "fetching " + one.Name : "not begun: " + Said(one); }
            if (w[0] == "out" && one != null) { TakeOut(Host.Instance, one); return Busy ? "taking out " + one.Name : "not begun"; }
            if (w[0] == "stop") { Stop(); return "asked to stop"; }
            if (w[0] == "zip" && w.Length == 3)
            {
                int n = 0;
                foreach (One o in ones) foreach (Pack p in o.Packs) if (string.Equals(p.Id, w[1], StringComparison.OrdinalIgnoreCase)) { p.Address = new Uri(w[2]).AbsoluteUri; n++; }
                return n > 0 ? w[1] + " from " + w[2] : "no such zip";
            }
            var s = new StringBuilder("the list of " + made + (Busy ? "; busy: " + doing + " " + (100f * share).ToString("F0") + "%" : "") + "; CKAN's links " + (CkanOpens ? "open" : "do not open") + "\n");
            foreach (One o in ones)
            {
                var need = new List<string>();
                foreach (Pack p in Missing(o)) need.Add(p.Id);
                s.Append(o.Id).Append(": ").Append(Installed(o) ? "installed" : "not installed").Append("; with ").Append(string.Join(", ", With(o).ToArray())).Append("; to fetch ").Append(string.Join(", ", need.ToArray()));
                if (Against(o).Length > 0) s.Append("; against: ").Append(Against(o));
                foreach (string m in Minds(o)) s.Append("; mind: ").Append(m);
                if (Said(o).Length > 0) s.Append("; said: ").Append(Said(o));
                s.Append('\n');
            }
            return s.ToString();
        }
#endif
    }
}

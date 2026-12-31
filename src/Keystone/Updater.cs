using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Keystone
{
    /// <summary>
    /// A mod brought up to its newest release from inside the game, by a button on its page (the owner, 2026-10-13: "make
    /// it so all the mods fetch GitHub for new releases, so that you can just press an update button in-game and it'll
    /// download the new version").
    ///
    /// Only when the player presses the button, and only for a mod whose own .version file names its GitHub repository: the
    /// zip of that repository's latest release (as Online found it), fetched over https from github.com and nowhere else,
    /// is read through before anything is touched. Every file in it must lie in the mod's own folders (or be a note beside
    /// them, which is left out); a name that climbs out of its folder, a folder that is not the mod's, a zip that cannot be
    /// read, or one bigger than any mod: and nothing is done. It is unpacked outside GameData (the game would load a copy of
    /// a library it finds there), and then put in place of the mod's folders. The folders it replaces are kept, never
    /// deleted, in Keystone/Replaced beside GameData; what the old ones kept in their PluginData that the new ones lack (the
    /// player's settings, caches) is carried over.
    ///
    /// When: a library the game has loaded cannot be replaced on Windows while the game runs. There the new version waits,
    /// unpacked, and is put in after the game has closed, by a small script Keystone starts as the game quits. On a Mac or
    /// Linux it is put in at once. Either way it is used from the next start. A mod CKAN installed is left to CKAN, which
    /// keeps a record of every file it put in (its page says to update it there).
    /// </summary>
    public static class Updater
    {
        const long Biggest = 120L * 1024 * 1024;           // no mod's download is near this: anything bigger is not one

        static readonly Dictionary<string, string> said = new Dictionary<string, string>();
        static readonly HashSet<string> done = new HashSet<string>();      // (brought up to date this session: the button is not shown again)
        static readonly List<string[]> waiting = new List<string[]>();     // (Windows: {staged folder, its place in GameData, where the old goes}) to be put in when the game has closed
        static bool busy, allBusy;
        static string allSaid = "";

        static string Root => Path.GetFullPath(KSPUtil.ApplicationRootPath);
        static string Updates => Path.Combine(Path.Combine(Root, "Keystone"), "Updates");
        static string Replaced => Path.Combine(Path.Combine(Root, "Keystone"), "Replaced");

        /// <summary>Whether it is busy with a mod just now (or with every mod, one after another: BeginAll).</summary>
        public static bool Busy => busy || allBusy;

        /// <summary>Whether it is bringing every mod it can up to date, one after another, just now.</summary>
        public static bool AllBusy => allBusy;

        /// <summary>What it last said of bringing every mod up to date ("" if that was not asked for).</summary>
        public static string AllSaid => allSaid;

        /// <summary>(Since 0.14.0, for the page of updates.) Whether this mod was brought up to its newest release this game.</summary>
        public static bool Done(Listed one) => one != null && done.Contains(one.Id);

        /// <summary>What it last said about a mod ("" if nothing).</summary>
        public static string Said(Listed one) => one != null && said.TryGetValue(one.Id, out string words) ? words : "";

        /// <summary>Whether this mod could be brought up to its newest release from here.</summary>
        public static bool CanUpdate(Listed one, out string why)
        {
            why = "";
            if (one == null || !one.Behind) return false;
            if (done.Contains(one.Id)) { why = Said(one); return false; }
            if (one.ByCkan) { why = "Update this one in CKAN."; return false; }
            if (one.LatestZip.Length == 0) { why = "Get this one from its GitHub page."; return false; }
            if (!FromItsRepository(one, one.LatestZip)) { why = "Get this one from its GitHub page."; return false; }
            if (OwnFolders(one).Count == 0) { why = "Get this one from its GitHub page."; return false; }
            return true;
        }

        /// <summary>The mod's own folders in GameData (not GameData itself, and not a folder another mod also names).</summary>
        static List<string> OwnFolders(Listed one)
        {
            var own = new List<string>();
            foreach (string f in one.Folders)
                if (f.Length > 0 && f.IndexOfAny(new[] { '/', '\\', ':' }) < 0 && f != "." && f != ".." && !string.Equals(f, "Squad", StringComparison.OrdinalIgnoreCase) && !string.Equals(f, "SquadExpansion", StringComparison.OrdinalIgnoreCase))
                    own.Add(f);
            return own;
        }

        /// <summary>A download from the mod's own GitHub repository's releases, over https (and, on the development build, a file on this computer, for trying it).</summary>
        static bool FromItsRepository(Listed one, string address)
        {
#if DEV
            if (address.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) return true;
#endif
            return one.GitHub.Length > 0 && address.StartsWith("https://github.com/" + one.GitHub + "/releases/download/", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// (Since 0.13.0, the owner: "make it so that we can tag a release as pre-release in Keystone, so that if someone does
        /// want to update, it notifies them that it's pre-release and there may be bugs".) Whether this mod could be brought
        /// up to a newer release its makers marked a prerelease on GitHub: only from its own page, after the player is told
        /// what that means; never by "Update all".
        /// </summary>
        public static bool CanUpdatePre(Listed one, out string why)
        {
            why = "";
            if (one == null || !one.PreNewer) return false;
            if (done.Contains(one.Id)) { why = Said(one); return false; }
            if (one.ByCkan) { why = "Installed with CKAN, which has no pre-releases."; return false; }
            if (one.PreZip.Length == 0) { why = "Get this one from its GitHub page."; return false; }
            if (!FromItsRepository(one, one.PreZip)) { why = "Get this one from its GitHub page."; return false; }
            if (OwnFolders(one).Count == 0) { why = "Get this one from its GitHub page."; return false; }
            return true;
        }

        /// <summary>
        /// (Since 0.16.0, the owner: "a button to revert to last stable version if they want".) Whether the pre-release that is
        /// installed can be changed back for the mod's newest release that is not one.
        /// </summary>
        public static bool CanGoBack(Listed one, out string why)
        {
            why = "";
            if (one == null || !one.OnPre) return false;
            if (done.Contains(one.Id)) { why = Said(one); return false; }
            if (one.ByCkan) return false;
            if (one.BackZip.Length == 0 || !FromItsRepository(one, one.BackZip) || OwnFolders(one).Count == 0) { why = "Get " + one.Back + " from its GitHub page."; return false; }
            string by = NeededBy(one, one.Back);
            if (by.Length > 0) { why = by + " needs this version."; return false; }
            return true;
        }

        static readonly Dictionary<string, string> neededBy = new Dictionary<string, string>();

        /// <summary>A mod whose library asks the game for a newer version of this one than the one given ("": none). Only where a mod's library goes by the mod's own version numbers.</summary>
        static string NeededBy(Listed one, string version)
        {
            string key = one.Id + " " + version;
            if (neededBy.TryGetValue(key, out string known)) return known;
            string by = "";
            try
            {
                int[] to = Two(version), has = Two(one.Version);
                foreach (System.Reflection.Assembly own in one.Assemblies)
                    foreach (System.Reflection.CustomAttributeData a in own.GetCustomAttributesData())
                    {
                        if (a.AttributeType.Name != "KSPAssembly" || a.ConstructorArguments.Count < 3) continue;
                        string name = a.ConstructorArguments[0].Value as string;
                        if (!(a.ConstructorArguments[1].Value is int m) || !(a.ConstructorArguments[2].Value is int n) || m != has[0] || n != has[1]) continue;
                        foreach (Listed other in Listing.All)
                        {
                            if (other == one || by.Length > 0) continue;
                            foreach (System.Reflection.Assembly its in other.Assemblies)
                                foreach (System.Reflection.CustomAttributeData d in its.GetCustomAttributesData())
                                    if (d.AttributeType.Name == "KSPAssemblyDependency" && d.ConstructorArguments.Count >= 3 && d.ConstructorArguments[0].Value as string == name
                                        && d.ConstructorArguments[1].Value is int dm && d.ConstructorArguments[2].Value is int dn && (dm > to[0] || dm == to[0] && dn > to[1])) by = other.Name;
                        }
                    }
            }
            catch (Exception) { }
            return neededBy[key] = by;
        }

        /// <summary>(Since 0.16.1) Whether a version is of an older line than another: by their first two numbers (0.14.4 and 0.15.1).</summary>
        internal static bool OlderLine(string version, string than)
        {
            int[] a = Two(version), b = Two(than);
            return a[0] < b[0] || a[0] == b[0] && a[1] < b[1];
        }

        /// <summary>A version's first two numbers.</summary>
        static int[] Two(string version)
        {
            string[] p = (version ?? "").TrimStart('v', 'V').Split('.', '-');
            int.TryParse(p[0], out int a); int b = 0; if (p.Length > 1) int.TryParse(p[1], out b);
            return new[] { a, b };
        }

        /// <summary>
        /// The player pressed the button: fetch, read through, unpack, and put in (or, on Windows, ready to be put in when the
        /// game closes). With pre, the newer prerelease (CanUpdatePre) in place of the newest release; with goBack, the newest release in
        /// place of the prerelease installed (CanGoBack).
        /// </summary>
        public static void Begin(MonoBehaviour host, Listed one, bool pre = false, bool goBack = false)
        {
            if (Busy || host == null || !(goBack ? CanGoBack(one, out string _) : pre ? CanUpdatePre(one, out string _) : CanUpdate(one, out string _))) return;
            host.StartCoroutine(Run(one, pre && !goBack, goBack));
        }

        /// <summary>(Since 0.16.1) Whether "Update all" takes this one: not to a pre-release the player went back from.</summary>
        public static bool InAll(Listed one) => CanUpdate(one, out string _) && (one.Left.Length == 0 || Listing.Newer(one.Latest, one.Left) > 0);

        /// <summary>Of the mods listed, those "Update all" brings up to their newest releases (InAll).</summary>
        public static List<Listed> Updatable(IList<Listed> all)
        {
            var list = new List<Listed>();
            if (all != null) foreach (Listed one in all) if (InAll(one)) list.Add(one);
            return list;
        }

        /// <summary>
        /// (Since 0.12.0: the owner, "also add an update all button to keystone".) The player pressed
        /// "Update all": every mod that can be brought up to its newest release, one after another, each as its own button on
        /// its page would (Run: fetched, read through, unpacked outside GameData, put in or left waiting for the game to close).
        /// One that fails is left as it was and the rest go on.
        /// </summary>
        public static void BeginAll(MonoBehaviour host, IList<Listed> all, bool look = true)
        {
            if (Busy || host == null) return;
            host.StartCoroutine(RunAll(host, all, look));
        }

        static IEnumerator RunAll(MonoBehaviour host, IList<Listed> all, bool look)
        {
            allBusy = true;
            // (since 0.16.2: looked online first, so that a release of the last few hours is in it)
            if (look) { allSaid = "Checking..."; yield return host.StartCoroutine(Online.Fresh(host)); }
            List<Listed> ones = Updatable(all);
            // (Keystone first: the others may need the new one)
            int first = ones.FindIndex(l => l.Base);
            if (first > 0) { Listed own = ones[first]; ones.RemoveAt(first); ones.Insert(0, own); }
            var put = new List<string>();
            var failed = new List<string>();
            for (int n = 0; n < ones.Count; n++)
            {
                Listed one = ones[n];
                // (each looked at again as its turn comes: one the player brought up to date by its own button meanwhile is done)
                if (!CanUpdate(one, out string _)) continue;
                allSaid = "Updating " + (n + 1) + " of " + ones.Count + ": " + one.Name + "...";
                yield return host.StartCoroutine(Run(one, false));
                if (done.Contains(one.Id)) put.Add(one.Name + " " + one.Latest);
                else failed.Add(one.Name + ": " + Said(one));
            }
            bool windows = Application.platform == RuntimePlatform.WindowsPlayer;
            var s = new StringBuilder();
            if (put.Count > 0)
                s.Append(put.Count == 1 ? "1 update" : put.Count + " updates").Append(windows ? (put.Count == 1 ? " installs" : " install") + " when you close the game." : " installed, restart the game to use " + (put.Count == 1 ? "it." : "them."));
            if (failed.Count > 0) s.Append(s.Length > 0 ? "\n" : "").Append("Failed: ").Append(string.Join("; ", failed.ToArray()));
            allSaid = s.Length > 0 ? s.ToString() : "Everything is up to date.";
            Kit.Log("Keystone", "update all: " + allSaid);
            allBusy = false;
        }

        static IEnumerator Run(Listed one, bool pre = false, bool back = false)
        {
            busy = true;
            string id = one.Id, version = back ? one.Back : pre ? one.Pre : one.Latest, address = back ? one.BackZip : pre ? one.PreZip : one.LatestZip;
            long bytes = back ? one.BackZipBytes : pre ? one.PreZipBytes : one.LatestZipBytes;
            said[id] = "Downloading" + (bytes > 0 ? " " + Size(bytes) : "") + "...";
            byte[] zip = null;
            using (UnityWebRequest ask = UnityWebRequest.Get(address))
            {
                ask.timeout = 120;
                ask.redirectLimit = 6;
                if (!address.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) ask.SetRequestHeader("User-Agent", "Keystone-KSP-mod/" + Kit.Version);
                yield return ask.SendWebRequest();
                if (Web.Failed(ask) || ask.downloadHandler == null) { said[id] = "Download failed: " + (ask.error ?? "no answer"); busy = false; yield break; }
                zip = ask.downloadHandler.data;
            }
            if (zip == null || zip.Length == 0 || zip.Length > Biggest) { said[id] = "Download failed: not a mod's zip"; busy = false; yield break; }
            // (Since 0.16.2: and a newer Keystone first, where this version of the mod asks for one. Without it the game leaves the mod out and says so only in its log: a player had
            // Natural Weather 0.9.0 beside Keystone 0.15 and found it among other people's mods, without its settings, 2026-12-30.)
            string along = "";
            int[] asks = one.Base ? null : AsksIn(zip);
            Listed own = null;
            foreach (Listed l in Listing.All) if (l.Base) own = l;
            if (AsksMore(asks, own != null && done.Contains(own.Id) ? own.Latest : Kit.Version))
            {
                if (own != null && AsksMore(asks, own.Latest)) yield return Host.Instance.StartCoroutine(Online.Fresh(Host.Instance));
                if (own != null && !AsksMore(asks, own.Latest) && CanUpdate(own, out string _)) { said[id] = "Getting Keystone " + own.Latest + "..."; yield return Host.Instance.StartCoroutine(Run(own)); busy = true; }
                if (own == null || !done.Contains(own.Id) || AsksMore(asks, own.Latest)) { said[id] = "Needs Keystone " + asks[0] + "." + asks[1] + " or newer, so get that first."; busy = false; yield break; }
                along = own.Latest;
            }
            try
            {
                said[id] = Put(one, version, zip, along);
                done.Add(id);
                if (back || one.Left.Length > 0) { one.Left = back ? one.Latest : ""; Online.KeepNow(); }
            }
            catch (Exception ex)
            {
                said[id] = "Not installed: " + ex.Message;
                Kit.Log("Keystone", "the update of " + one.Name + " failed: " + ex);
            }
            busy = false;
        }

        // What KSPAssemblyDependency("Keystone", 0, 16) leaves in a library: 1 and 0, how many letters the name has and the name, and then the two numbers, four bytes each.
        static readonly byte[] AsksMark = { 1, 0, 8, (byte)'K', (byte)'e', (byte)'y', (byte)'s', (byte)'t', (byte)'o', (byte)'n', (byte)'e' };

        /// <summary>(Since 0.16.2) The Keystone a library asks the game for, by its first two numbers, read off the library's bytes; null where it asks for none.</summary>
        internal static int[] Asks(byte[] library)
        {
            int[] most = null;
            for (int i = Array.IndexOf(library, (byte)1); i >= 0 && i + AsksMark.Length + 8 <= library.Length; i = Array.IndexOf(library, (byte)1, i + 1))
            {
                int k = 1;
                while (k < AsksMark.Length && library[i + k] == AsksMark[k]) k++;
                if (k < AsksMark.Length) continue;
                int m = BitConverter.ToInt32(library, i + k), n = BitConverter.ToInt32(library, i + k + 4);
                if (m >= 0 && m < 100 && n >= 0 && n < 1000 && (most == null || m > most[0] || m == most[0] && n > most[1])) most = new[] { m, n };
            }
            return most;
        }

        /// <summary>Whether that is newer than a version of Keystone.</summary>
        internal static bool AsksMore(int[] asks, string than)
        {
            if (asks == null) return false;
            int[] has = Two(than);
            return asks[0] > has[0] || asks[0] == has[0] && asks[1] > has[1];
        }

        /// <summary>The newest Keystone that any library in a download asks for, or null.</summary>
        static int[] AsksIn(byte[] zip)
        {
            int[] most = null;
            try
            {
                foreach (Zip.Entry e in Zip.Read(zip))
                {
                    if (e.Folder || !e.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
                    int[] asks = Asks(Zip.Bytes(zip, e));
                    if (asks != null && (most == null || asks[0] > most[0] || asks[0] == most[0] && asks[1] > most[1])) most = asks;
                }
            }
            catch (Exception) { }                                                      // (a broken zip: Put says so)
            return most;
        }

        /// <summary>Read the zip through, unpack it outside GameData, and put it in place (or leave it waiting, what to show the player). With along, the Keystone that came with it.</summary>
        static string Put(Listed one, string version, byte[] zip, string along = "")
        {
            List<string> own = OwnFolders(one);
            var files = Zip.Read(zip);
            // Every file must lie in one of the mod's own folders, or be a note beside them (README, LICENSE: left out).
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int kept = 0;
            foreach (Zip.Entry e in files)
            {
                string name = e.Name.Replace('\\', '/');
                if (name.Length == 0 || name.StartsWith("/") || name.Contains(":") || Array.IndexOf(name.Split('/'), "..") >= 0) throw new Exception("the zip has a bad file name (" + name + ")");
                string top = name.Split('/')[0];
                if (name.IndexOf('/') < 0) continue;                                   // (a note beside the folders)
                // (a GameData folder anywhere in it: packed as a whole game's folder, or a mod's folder with GameData inside it, as
                // Keystone's mods were until 2026-10-10: put in as it is, the game would load the copies of libraries in it)
                if (Array.Exists(name.Split('/'), part => string.Equals(part, "GameData", StringComparison.OrdinalIgnoreCase))) throw new Exception("the zip has a GameData folder in it");
                string match = own.Find(f => string.Equals(f, top, StringComparison.OrdinalIgnoreCase));
                if (match == null) throw new Exception("the zip has another mod's folder in it (" + top + ")");
                folders.Add(match);
                if (!e.Folder) kept++;
            }
            if (kept == 0) throw new Exception("the zip has none of the mod's files");

            // Unpacked outside GameData.
            string stage = Path.Combine(Updates, Safe(one.Id) + "-" + Safe(version));
            if (Directory.Exists(stage)) Directory.Move(stage, stage + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(stage);
            foreach (Zip.Entry e in files)
            {
                string name = e.Name.Replace('\\', '/');
                if (name.IndexOf('/') < 0 || e.Folder) continue;
                string to = Path.GetFullPath(Path.Combine(stage, name.Replace('/', Path.DirectorySeparatorChar)));
                if (!to.StartsWith(Path.GetFullPath(stage) + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new Exception("the zip has a bad file name (" + name + ")");
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.WriteAllBytes(to, Zip.Bytes(zip, e));
            }

            string gameData = Path.Combine(Root, "GameData");
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            bool windows = Application.platform == RuntimePlatform.WindowsPlayer;
            var swaps = new List<string[]>();
            foreach (string f in folders)
                swaps.Add(new[] { Path.Combine(stage, f), Path.Combine(gameData, f), Path.Combine(Replaced, f + "-" + Safe(one.Version) + "-" + stamp) });
            if (windows)
            {
                lock (waiting) waiting.AddRange(swaps);
                Kit.Log("Keystone", one.Name + " " + version + " unpacked in " + stage + ": to be put in when the game closes");
                return version + (along.Length > 0 ? " and Keystone " + along + " install when you close the game" : " installs when you close the game");
            }
            foreach (string[] s in swaps) Swap(s[0], s[1], s[2]);
            // (the staging folder, empty now that its folders have gone in: Keystone's own, and nothing in it)
            try { if (Directory.GetFileSystemEntries(stage).Length == 0) Directory.Delete(stage); } catch (Exception) { }
            Kit.Log("Keystone", one.Name + " brought up to " + version + "; the old folders kept in " + Replaced);
            return version + (along.Length > 0 ? " and Keystone " + along + " installed, restart the game to use them." : " installed, restart the game to use it.");
        }

        /// <summary>The new folder put in place of the old, the old kept aside, and what the old kept in its PluginData that the new lacks carried over.</summary>
        static void Swap(string fresh, string place, string aside)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(aside));
            if (Directory.Exists(place)) Directory.Move(place, aside);
            Directory.Move(fresh, place);
            string oldData = Path.Combine(aside, "PluginData"), newData = Path.Combine(place, "PluginData");
            if (!Directory.Exists(oldData)) return;
            foreach (string file in Directory.GetFiles(oldData, "*", SearchOption.AllDirectories))
            {
                string to = Path.Combine(newData, file.Substring(oldData.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (File.Exists(to)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(file, to);
            }
        }

        /// <summary>
        /// The game is closing (Host): on Windows, what is waiting is put in by a small script once the game's process has gone
        /// (its libraries are let go only then). It moves the old folders aside, the new ones in, carries over what the old
        /// PluginData kept that the new lacks, and deletes itself.
        /// </summary>
        public static void Closing()
        {
            string[][] swaps;
            lock (waiting) { if (waiting.Count == 0) return; swaps = waiting.ToArray(); waiting.Clear(); }
            try
            {
                int pid = Process.GetCurrentProcess().Id;
                var s = new StringBuilder();
                s.Append("@echo off\r\n");
                // (the script is written as UTF-8 and cmd is told so: read in the console's old code page, as it would be, a folder
                // with a letter outside English in its name, the game's or a mod's, is not found. 2026-10-18, the PC)
                s.Append("chcp 65001 >nul\r\n");
                s.Append("rem Keystone: mods brought up to their newest releases, put in now that the game has closed.\r\n");
                s.Append(":wait\r\n");
                s.Append("tasklist /FI \"PID eq ").Append(pid).Append("\" 2>nul | find \"").Append(pid).Append("\" >nul && (timeout /t 1 /nobreak >nul & goto wait)\r\n");
                int k = 0;
                foreach (string[] w in swaps)
                {
                    string fresh = w[0], place = w[1], aside = w[2];
                    s.Append("if not exist \"").Append(Path.GetDirectoryName(aside)).Append("\" mkdir \"").Append(Path.GetDirectoryName(aside)).Append("\"\r\n");
                    // (The old folder aside first, tried for ten seconds: a virus scanner or a backup may hold one of its files a moment.
                    // If it cannot be moved, the new one is not put in: moved to where a folder still stands, it goes inside it, and the
                    // game loads both copies of the mod (seen on the PC, 2026-10-18, with a file of the old folder held open). It waits in
                    // Keystone/Updates, and the mod's page offers the update again at the next start.)
                    s.Append("for /l %%i in (1,1,10) do if exist \"").Append(place).Append("\" (move \"").Append(place).Append("\" \"").Append(aside).Append("\" >nul 2>&1 & if exist \"").Append(place).Append("\" timeout /t 1 /nobreak >nul)\r\n");
                    s.Append("if exist \"").Append(place).Append("\" goto kept").Append(k).Append("\r\n");
                    // (The new folder is tried as long, and longer: a scanner reads through what has just been unpacked, and until it is
                    // done Windows moves no folder in which a file is open, as the page of other people's mods met three times in its
                    // first twelve, 2026-12-28. If it cannot go in at all the old folder goes back, and the update is offered again.)
                    s.Append("for /l %%i in (1,1,40) do if not exist \"").Append(place).Append("\" (move \"").Append(fresh).Append("\" \"").Append(place).Append("\" >nul 2>&1 & if not exist \"").Append(place).Append("\" timeout /t 1 /nobreak >nul)\r\n");
                    s.Append("if not exist \"").Append(place).Append("\" (move \"").Append(aside).Append("\" \"").Append(place).Append("\" >nul 2>&1 & goto kept").Append(k).Append(")\r\n");
                    s.Append("if exist \"").Append(Path.Combine(aside, "PluginData")).Append("\" robocopy \"").Append(Path.Combine(aside, "PluginData")).Append("\" \"").Append(Path.Combine(place, "PluginData")).Append("\" /E /XC /XN /XO >nul\r\n");
                    // (the staging folder, empty once its last folder has gone in, as the Mac's way leaves none)
                    s.Append("rd \"").Append(Path.GetDirectoryName(fresh)).Append("\" 2>nul\r\n");
                    s.Append(":kept").Append(k++).Append("\r\n");
                }
                s.Append("del \"%~f0\"\r\n");
                Directory.CreateDirectory(Updates);
                string script = Path.Combine(Updates, "put-in-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".cmd");
                File.WriteAllText(script, s.ToString());
                var start = new ProcessStartInfo("cmd.exe", "/c \"" + script + "\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Updates };
                Process.Start(start);
                Kit.Log("Keystone", "the updates waiting are put in by " + script + " once the game has closed");
            }
            catch (Exception ex) { Kit.Log("Keystone", "the updates waiting could not be put in: " + ex.Message + " (they are in " + Updates + ")"); }
        }

        static string Safe(string text)
        {
            var s = new StringBuilder();
            foreach (char c in text ?? "") s.Append(char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_' ? c : '_');
            return s.Length > 0 ? s.ToString() : "_";
        }

        internal static string Size(long bytes) => bytes >= 1024 * 1024 ? (bytes / (1024.0 * 1024.0)).ToString("F1") + " MB" : (bytes / 1024.0).ToString("F0") + " KB";

#if DEV
        /// <summary>(Development build: the whole update tried with a zip on this computer standing for the newest release: "Folder fileOfZip version".)</summary>
        public static string Try(string words)
        {
            // (the folder first and the version last; the path between them may have spaces in it)
            string all = (words ?? "").Trim();
            int first = all.IndexOf(' '), last = all.LastIndexOf(' ');
            if (first < 0 || last <= first) return "give: the mod's folder, the zip's full path, the version it stands for";
            string[] w = { all.Substring(0, first), all.Substring(first + 1, last - first - 1).Trim(), all.Substring(last + 1) };
            Listed one = null;
            foreach (Listed l in Listing.All) if (l.Folders.Contains(w[0])) one = l;
            if (one == null) return "no mod in GameData/" + w[0];
            one.LatestZip = new Uri(w[1]).AbsoluteUri; one.LatestZipBytes = File.Exists(w[1]) ? new FileInfo(w[1]).Length : 0; one.Latest = w[2]; one.LatestAt = DateTime.UtcNow; one.LatestFrom = "a test";
            if (!CanUpdate(one, out string why)) return "cannot: " + why;
            Begin(Host.Instance, one);
            return "updating " + one.Name + " from " + w[1];
        }

        public static string Says(string folder)
        {
            foreach (Listed l in Listing.All) if (l.Folders.Contains(folder)) return l.Name + ": " + Said(l) + (busy ? " (busy)" : "");
            return "no such mod";
        }

        /// <summary>
        /// (Development build: "Update all" tried with zips on this computer standing for the newest releases: "Folder fileOfZip
        /// version | Folder fileOfZip version | ...". Each mod is set up as Try sets one up, and then every one that can be is brought
        /// up to date as the button does.) "said": what it says of them.
        /// </summary>
        public static string TryAll(string words)
        {
            string all = (words ?? "").Trim();
            if (all == "said") return (allBusy ? "(busy) " : "") + allSaid;
            // ("set ...": the mods set up only, for the button to be seen before it is pressed; "begin": then as the button does)
            if (all == "begin") { BeginAll(Host.Instance, Listing.All, false); return allBusy ? "begun" : "not begun"; }
            bool only = all.StartsWith("set ");
            if (only) all = all.Substring(4).Trim();
            var set = new List<string>();
            foreach (string part in all.Split('|'))
            {
                string p = part.Trim();
                int first = p.IndexOf(' '), last = p.LastIndexOf(' ');
                if (first < 0 || last <= first) return "give: the mod's folder, the zip's full path, the version it stands for, | between mods";
                string folder = p.Substring(0, first), zip = p.Substring(first + 1, last - first - 1).Trim(), version = p.Substring(last + 1);
                Listed one = null;
                foreach (Listed l in Listing.All) if (l.Folders.Contains(folder)) one = l;
                if (one == null) return "no mod in GameData/" + folder;
                one.LatestZip = new Uri(zip).AbsoluteUri; one.LatestZipBytes = File.Exists(zip) ? new FileInfo(zip).Length : 0; one.Latest = version; one.LatestAt = DateTime.UtcNow; one.LatestFrom = "a test";
                set.Add(one.Name + (CanUpdate(one, out string why) ? "" : " (cannot: " + why + ")"));
            }
            int can = Updatable(Listing.All).Count;
            if (!only) BeginAll(Host.Instance, Listing.All, false);
            return "set up: " + string.Join(", ", set.ToArray()) + "; " + can + " to update" + (only ? ", the button left to be pressed" : allBusy ? ", begun" : ", not begun");
        }

        /// <summary>(Development build: what waits to be put in when the game closes forgotten, so that a test leaves GameData as it was. The unpacked folders stay in Keystone/Updates.)</summary>
        public static string Forget()
        {
            int n;
            lock (waiting) { n = waiting.Count; waiting.Clear(); }
            return n + " folders no longer waiting; unpacked in " + Updates;
        }
#endif
    }

    /// <summary>Just enough of a reader for zip files to unpack a mod's download (stored or deflated files; no encryption, no zip64).</summary>
    static class Zip
    {
        public struct Entry { public string Name; public int Method; public long Packed, Size, Local; public bool Folder; }

        public static List<Entry> Read(byte[] z)
        {
            // (the end of the central directory: its signature, looked for from the end, past any comment)
            int end = -1;
            for (int i = z.Length - 22; i >= Math.Max(0, z.Length - 22 - 65535); i--)
                if (z[i] == 0x50 && z[i + 1] == 0x4b && z[i + 2] == 0x05 && z[i + 3] == 0x06) { end = i; break; }
            if (end < 0) throw new Exception("not a zip file");
            int count = U16(z, end + 10);
            long at = U32(z, end + 16);
            var list = new List<Entry>();
            for (int n = 0; n < count; n++)
            {
                if (at + 46 > z.Length || U32(z, (int)at) != 0x02014b50) throw new Exception("the zip is broken");
                int p = (int)at;
                int flags = U16(z, p + 8);
                if ((flags & 1) != 0) throw new Exception("the zip has a password");
                var e = new Entry { Method = U16(z, p + 10), Packed = U32(z, p + 20), Size = U32(z, p + 24), Local = U32(z, p + 42) };
                int nameLen = U16(z, p + 28), extraLen = U16(z, p + 30), commentLen = U16(z, p + 32);
                e.Name = Encoding.UTF8.GetString(z, p + 46, nameLen);
                e.Folder = e.Name.EndsWith("/");
                if (e.Method != 0 && e.Method != 8) throw new Exception("a file in it is packed in a way this cannot read (" + e.Method + ")");
                if (e.Size > 200L * 1024 * 1024) throw new Exception("a file in it is too large");
                list.Add(e);
                at = p + 46 + nameLen + extraLen + commentLen;
            }
            return list;
        }

        public static byte[] Bytes(byte[] z, Entry e)
        {
            int p = (int)e.Local;
            if (p + 30 > z.Length || U32(z, p) != 0x04034b50) throw new Exception("a file in it is broken: " + e.Name);
            int start = p + 30 + U16(z, p + 26) + U16(z, p + 28);
            if (start + e.Packed > z.Length) throw new Exception("a file in it is cut short: " + e.Name);
            if (e.Method == 0) { var copy = new byte[e.Size]; Buffer.BlockCopy(z, start, copy, 0, (int)e.Size); return copy; }
            var output = new byte[e.Size];
            using (var input = new MemoryStream(z, start, (int)e.Packed))
            using (var inflate = new DeflateStream(input, CompressionMode.Decompress))
            {
                int got = 0;
                while (got < output.Length)
                {
                    int read = inflate.Read(output, got, output.Length - got);
                    if (read <= 0) break;
                    got += read;
                }
                if (got != output.Length) throw new Exception("a file in it did not unpack whole: " + e.Name);
            }
            return output;
        }

        static int U16(byte[] z, int i) => z[i] | (z[i + 1] << 8);
        static long U32(byte[] z, int i) => (uint)(z[i] | (z[i + 1] << 8) | (z[i + 2] << 16) | (z[i + 3] << 24));
    }
}

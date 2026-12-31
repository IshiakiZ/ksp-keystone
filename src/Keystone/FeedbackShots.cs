using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Keystone
{
    /// <summary>
    /// (0.17.0) The screenshots that go with a message on the feedback page ("Make it so you can send screenshots in feedback", a player, 2026-12-31): up to three, taken from here or picked from the game's
    /// Screenshots folder. The page shows them, and only what it shows is sent, when the player presses Send. Each is made anew from the picture's points, no wider than 1920, as a JPEG: nothing else a file held
    /// goes along.
    /// </summary>
    static class Shots
    {
        internal const int Most = 3;
        const int Long = 1920, Thumb = 360, Heaviest = 1400000, Newest = 9;

        internal sealed class Shot { internal byte[] Jpg; internal Texture2D Small; }
        internal sealed class Pick { internal string Path; internal Texture2D Small; }

        internal static readonly List<Shot> All = new List<Shot>();
        internal static readonly List<Pick> Picks = new List<Pick>();
        /// <summary>Keystone's own window stays out of a picture being taken.</summary>
        internal static bool Aside { get; private set; }
        internal static bool Busy { get; private set; }
        internal static bool Open { get; private set; }
        internal static string Said = "";

        static string Folder => Path.Combine(KSPUtil.ApplicationRootPath, "Screenshots");
        internal static int Bytes { get { int n = 0; foreach (Shot s in All) n += s.Jpg.Length; return n; } }

        /// <summary>The screen as it is, without Keystone's window.</summary>
        internal static IEnumerator Take()
        {
            if (Busy || All.Count >= Most) yield break;
            Busy = Aside = true; Said = "";
            yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D seen = null;
            try { seen = ScreenCapture.CaptureScreenshotAsTexture(); Add(seen); }
            catch (Exception ex) { Said = "Couldn't take it: " + ex.Message; }
            if (seen != null) UnityEngine.Object.Destroy(seen);
            Busy = Aside = false;
        }

        /// <summary>The newest pictures of the Screenshots folder, small, one a frame.</summary>
        internal static IEnumerator Look()
        {
            if (Busy) yield break;
            Busy = Open = true; Said = "";
            Forget();
            var found = new List<FileInfo>();
            try
            {
                if (Directory.Exists(Folder))
                    foreach (FileInfo f in new DirectoryInfo(Folder).GetFiles())
                    {
                        string e = f.Extension.ToLowerInvariant();
                        if (e == ".png" || e == ".jpg" || e == ".jpeg") found.Add(f);
                    }
                found.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            }
            catch (Exception ex) { Said = "Couldn't open the Screenshots folder: " + ex.Message; }
            if (found.Count == 0 && Said.Length == 0) Said = "No screenshots yet. F1 takes one in the game.";
            for (int n = 0; n < found.Count && n < Newest && Open; n++)
            {
                Texture2D whole = Read(found[n].FullName);
                if (whole != null)
                {
                    Picks.Add(new Pick { Path = found[n].FullName, Small = Smaller(whole, Thumb) });
                    UnityEngine.Object.Destroy(whole);
                }
                yield return null;
            }
            Busy = false;
        }

        internal static void Close() { Open = false; Forget(); Said = ""; }

        /// <summary>One of those, for the message.</summary>
        internal static void Choose(Pick one)
        {
            if (All.Count >= Most) return;
            Texture2D whole = Read(one.Path);
            if (whole == null) { Said = "Couldn't open that one."; return; }
            try { Add(whole); }
            finally { UnityEngine.Object.Destroy(whole); }
        }

        internal static void Remove(int n)
        {
            if (n < 0 || n >= All.Count) return;
            if (All[n].Small != null) UnityEngine.Object.Destroy(All[n].Small);
            All.RemoveAt(n);
        }

        internal static void Clear() { while (All.Count > 0) Remove(All.Count - 1); Close(); }

        static void Forget()
        {
            foreach (Pick p in Picks) if (p.Small != null) UnityEngine.Object.Destroy(p.Small);
            Picks.Clear();
        }

        static Texture2D Read(string path)
        {
            Texture2D t = null;
            try
            {
                t = new Texture2D(2, 2, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
                if (ImageConversion.LoadImage(t, File.ReadAllBytes(path))) return t;
            }
            catch (Exception) { }
            if (t != null) UnityEngine.Object.Destroy(t);
            return null;
        }

        static void Add(Texture2D whole)
        {
            Texture2D one = Smaller(whole, Long);
            byte[] jpg = null;
            foreach (int quality in new[] { 82, 65, 45 }) { jpg = ImageConversion.EncodeToJPG(one, quality); if (jpg != null && jpg.Length <= Heaviest) break; }
            UnityEngine.Object.Destroy(one);
            if (jpg == null || jpg.Length > Heaviest) { Said = "That one is too big to send."; return; }
            All.Add(new Shot { Jpg = jpg, Small = Smaller(whole, Thumb) });
        }

        /// <summary>A picture no longer than that on its longer side, each point the mean of what it covers (on the processor, so that no color setting of the game's changes it).</summary>
        static Texture2D Smaller(Texture2D from, int longest)
        {
            int W = from.width, H = from.height;
            float k = Mathf.Min(1f, (float)longest / Mathf.Max(W, H));
            int w = Mathf.Max(1, Mathf.RoundToInt(W * k)), h = Mathf.Max(1, Mathf.RoundToInt(H * k));
            Color32[] a = from.GetPixels32(), b = a;
            if (w != W || h != H)
            {
                // (across first, then down)
                var mid = new Vector3[w * H];
                for (int x = 0; x < w; x++)
                {
                    float x0 = (float)x * W / w, x1 = (float)(x + 1) * W / w;
                    int i0 = (int)x0, i1 = Mathf.Min(W - 1, Mathf.CeilToInt(x1) - 1);
                    for (int y = 0; y < H; y++)
                    {
                        float r = 0f, g = 0f, bl = 0f, all = 0f;
                        for (int i = i0; i <= i1; i++) { float t = Mathf.Min(i + 1, x1) - Mathf.Max(i, x0); Color32 c = a[y * W + i]; r += t * c.r; g += t * c.g; bl += t * c.b; all += t; }
                        mid[y * w + x] = new Vector3(r, g, bl) / all;
                    }
                }
                b = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    float y0 = (float)y * H / h, y1 = (float)(y + 1) * H / h;
                    int j0 = (int)y0, j1 = Mathf.Min(H - 1, Mathf.CeilToInt(y1) - 1);
                    for (int x = 0; x < w; x++)
                    {
                        Vector3 s = Vector3.zero; float all = 0f;
                        for (int j = j0; j <= j1; j++) { float t = Mathf.Min(j + 1, y1) - Mathf.Max(j, y0); s += t * mid[j * w + x]; all += t; }
                        s /= all; b[y * w + x] = new Color32((byte)(s.x + 0.5f), (byte)(s.y + 0.5f), (byte)(s.z + 0.5f), 255);
                    }
                }
            }
            var small = new Texture2D(w, h, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            small.SetPixels32(b); small.Apply(false, false);
            return small;
        }
    }

    public sealed partial class Host
    {
        // (how many there are is taken once for each laying out: a page must not change half way through one)
        int shotsNow, picksNow, shotGone = -1, pickWanted = -1;
        bool picksOpen;

#if DEV
        /// <summary>(Development.) The page scrolled so far down.</summary>
        internal void PageTo(float y) { pageScroll.y = y; }
#endif

        void ShotsLayout()
        {
            if (shotGone >= 0) { Shots.Remove(shotGone); shotGone = -1; }
            if (pickWanted >= 0) { if (pickWanted < Shots.Picks.Count) Shots.Choose(Shots.Picks[pickWanted]); pickWanted = -1; }
            shotsNow = Shots.All.Count; picksNow = Shots.Picks.Count; picksOpen = Shots.Open;
        }

        /// <summary>The page's part for them: what goes along, each with a button that takes it out, and the newest of the folder to pick from.</summary>
        void ShotsShown()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Screenshots <size=11><color=#9a9a9a>(optional)</color></size>", Rich);
            GUILayout.FlexibleSpace();
            bool could = GUI.enabled;
            GUI.enabled = could && !Shots.Busy && !Feedback.Sending && shotsNow < Shots.Most;
            if (GUILayout.Button("Take one", GUILayout.Width(Wide("Take one")))) StartCoroutine(Shots.Take());
            GUI.enabled = could && !Shots.Busy;
            if (GUILayout.Button(picksOpen ? "Close" : "Pick one", GUILayout.Width(Wide("Pick one")))) { if (picksOpen) Shots.Close(); else StartCoroutine(Shots.Look()); }
            GUI.enabled = could;
            GUILayout.EndHorizontal();
            float wide = Mathf.Floor(Mathf.Min(200f, (PageWide - 24f) / 3f)), high = Mathf.Round(wide * 9f / 16f);
            if (shotsNow > 0)
            {
                GUILayout.BeginHorizontal();
                for (int n = 0; n < shotsNow; n++)
                {
                    GUILayout.BeginVertical(GUILayout.Width(wide));
                    Rect at = GUILayoutUtility.GetRect(wide, high, GUILayout.Width(wide), GUILayout.Height(high));
                    if (n < Shots.All.Count && Shots.All[n].Small != null) GUI.DrawTexture(at, Shots.All[n].Small, ScaleMode.ScaleToFit);
                    if (GUILayout.Button("Remove", GUILayout.Width(wide)) && !Feedback.Sending) shotGone = n;
                    GUILayout.EndVertical();
                }
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            if (picksOpen && picksNow > 0)
                for (int n = 0; n < picksNow; n += 3)
                {
                    GUILayout.BeginHorizontal();
                    for (int m = n; m < n + 3 && m < picksNow; m++)
                    {
                        Rect at = GUILayoutUtility.GetRect(wide, high, GUILayout.Width(wide), GUILayout.Height(high));
                        if (GUI.Button(at, GUIContent.none) && shotsNow < Shots.Most) pickWanted = m;
                        if (m < Shots.Picks.Count && Shots.Picks[m].Small != null) GUI.DrawTexture(new Rect(at.x + 3f, at.y + 3f, at.width - 6f, at.height - 6f), Shots.Picks[m].Small, ScaleMode.ScaleToFit);
                    }
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                }
            GUILayout.Label(Shots.Said.Length > 0 ? "<color=#e0a040>" + Safe(Shots.Said) + "</color>" : " ", Small);
        }
    }
}

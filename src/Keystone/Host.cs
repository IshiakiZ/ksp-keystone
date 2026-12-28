using System;
using System.Collections.Generic;
using System.Text;
using KSP.UI.Screens;
using UnityEngine;

namespace Keystone
{
    /// <summary>
    /// The one window for mods. It opens from a button on the game's toolbar (a keystone) or with the modifier key
    /// and K (Option-K on a Mac, Alt-K elsewhere; the key can be changed on Keystone's page), in every scene of the
    /// game, on a list of every mod installed: Keystone's own mods first, each with its switch and a line on how it is
    /// doing, then every other mod in GameData with what can be known of it (see Listing). A click on a mod opens its
    /// page: for Keystone's mods their settings, drawn from what each registered, and anything more it draws there
    /// itself; for every mod, who made it, its addresses, what it needs and what needs it, and its folders.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public sealed partial class Host : MonoBehaviour
    {
        public static Host Instance { get; private set; }

        public const float LabelWidth = 150f, NumberWidth = 78f;
        const float Box = 26f;
        // (since 0.9.0 as wide as the player has made it, by the grip at its corner, and kept with its place: see Kept)
        static float Width = 440f;
        const float Narrowest = 380f, Widest = 960f;
        /// <summary>How wide a page's settings may be, beside the bar it scrolls by.</summary>
        internal static float PageWide => Width - 44f;
        const string Lock = "KeystoneWindow", TypingLock = "KeystoneTyping";
        /// <summary>What the name of every box that can be typed in begins with (see Typed): while one of them has the keyboard, the game's own keys are held off.</summary>
        public const string TypedName = "keystone:";
        const string SearchName = TypedName + "search";
        static readonly int WindowId = "Keystone settings".GetHashCode();
        static readonly int GripHint = "Keystone grip".GetHashCode();

        bool open, typing;
        bool carried; Vector2 carriedBy;                 // the window is held by its top edge, and where on it the pointer has hold
        bool sizing; Vector2 sizedFrom; float sizedWide, sizedTall;   // (since 0.9.0) the window is held by its grip, being made larger or smaller
        float tall;                                      // how tall the part that scrolls is to be, as the player made it (nought: as tall as suits the screen)
        Listed shown;                                    // the mod whose page is open (nothing: the list)
        Listed wanted; bool going;                       // where a click asked to go: gone to at the start of the next drawing (a page must not change half way through one)
        int filter, filterWanted;                        // 0 every mod, 1 those with settings here, 2 those with a newer version out
        string search = "", searchTyped = "";
        // (since 0.13.0: the mods whose "Try the pre-release" was pressed, now asking the player to say yes knowing what it is)
        readonly HashSet<string> preAsked = new HashSet<string>();
        // (since 0.12.0: the list by CKAN's tags, asked for in Keystone's issue 1) whether the list is
        // grouped by them, and whether it can be; the headings that are shut; and a heading clicked, shut or opened at the start
        // of the next drawing
        bool byTag, byTagWanted, tagsShown;
        readonly HashSet<string> folded = new HashSet<string>(Listing.MadeOf);
        string foldWanted;
        /// <summary>The heading of the mods with no tags, among those that are shut.</summary>
        const string NoTags = "(none)";
        Rect window = new Rect(-1f, 80f, Width, 0f);
        Vector2 listScroll, pageScroll;
        float listHigh, pageHigh, room = 300f, chrome = 150f, partShown, drawnHigh;
        bool listScrolls, pageScrolls;
        string tip = "";
        int measure;                                     // begin measuring (1) or end it (-1), in the next Update
        /// <summary>The page of what each mod costs (not a mod: a place in the window).</summary>
        static readonly Listed CostsPage = new Listed { Id = ":costs", Name = "What each mod costs" };
        /// <summary>(Since 0.9.0.) The page of every mod's keys (not a mod: a place in the window).</summary>
        static readonly Listed KeysPage = new Listed { Id = ":keys", Name = "Every mod's keys" };
        ApplicationLauncherButton button;
        Texture2D icon;

        static GUIStyle rich, number, small, plain, row, title, faint, link;
        static Texture2D white;

        /// <summary>The window's own ways of writing: for a page that draws something itself. (Only inside a page's drawing.)</summary>
        public static GUIStyle Rich => rich ?? (rich = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true });
        public static GUIStyle Number => number ?? (number = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, wordWrap = false });
        public static GUIStyle Small => small ?? (small = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true, fontSize = 11 });
        /// <summary>(Words kept on one line, however little room there is.)</summary>
        public static GUIStyle Plain => plain ?? (plain = new GUIStyle(GUI.skin.label) { wordWrap = false });
        static Texture2D Flat(float grey, float alpha)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, new Color(grey, grey * 1.04f, grey * 1.1f, alpha));
            t.Apply();
            return t;
        }

        /// <summary>A mod's line in the list: dark, so that white words and coloured marks can be read on it, lighter under the pointer.</summary>
        static GUIStyle RowStyle
        {
            get
            {
                if (row == null)
                {
                    row = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, richText = true, wordWrap = true, fixedHeight = 0f, stretchHeight = false };
                    row.padding = new RectOffset(8, 6, 4, 5);
                    row.border = new RectOffset(0, 0, 0, 0);
                    row.margin = new RectOffset(2, 2, 1, 1);
                    row.normal.background = Flat(0.16f, 0.88f); row.hover.background = Flat(0.25f, 0.92f); row.active.background = Flat(0.32f, 0.95f);
                    row.onNormal.background = row.normal.background; row.onHover.background = row.hover.background; row.onActive.background = row.active.background;
                    row.normal.textColor = row.hover.textColor = row.active.textColor = Color.white;
                }
                return row;
            }
        }

        static Texture2D backdrop;
        static GUIStyle Title => title ?? (title = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true });
        static GUIStyle line;
        /// <summary>(Rich, on one line: for short words that must not be broken, as the interface's size changes how wide each letter is reckoned.)</summary>
        static GUIStyle Line => line ?? (line = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = false });
        /// <summary>(Not rich: words from elsewhere, a release's notes, shown as they are.)</summary>
        static GUIStyle Faint => faint ?? (faint = new GUIStyle(GUI.skin.label) { richText = false, wordWrap = true, fontSize = 11, normal = { textColor = new Color(0.72f, 0.72f, 0.72f) } });
        static GUIStyle Link => link ?? (link = new GUIStyle(GUI.skin.button) { fontSize = 11, wordWrap = false });

        static float UiScale => Mathf.Clamp(GameSettings.UI_SCALE, 0.5f, 2.5f);

        /// <summary>Whether the window is showing.</summary>
        public bool Open
        {
            get => open;
            set
            {
                bool was = open;
                open = value;
                if (!open) { Unlock(); Hotkey.Choosing = null; if (Meter.Best != null && Meter.Best.Running) measure = -1; }
                if (open && !was) Online.Look(this, false);
                if (button != null)
                {
                    if (open) button.SetTrue(false);
                    else button.SetFalse(false);
                }
            }
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            drawing = gameObject.AddComponent<Drawing>();
            drawing.host = this;
            drawing.enabled = false;
            Kept(true);
            Camera.onPreCull += BeforeDrawing;
            Kit.OnlineSwitch.Changed += OnlineChanged;
        }

        void OnlineChanged()
        {
            if (Kit.OnlineSwitch.Value && open) Online.Look(this, false);
        }

        int filmed = -1;

        /// <summary>Once a frame, before the first camera draws: what the mods have asked of the film is put together and handed on (see Film).</summary>
        void BeforeDrawing(Camera cam)
        {
            if (filmed == Time.frameCount) return;
            filmed = Time.frameCount;
#if DEV
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            Film.Apply();
            ownFilm += System.Diagnostics.Stopwatch.GetTimestamp() - began;
#else
            Film.Apply();
#endif
        }

        void OnDestroy()
        {
            Camera.onPreCull -= BeforeDrawing;
            Kit.OnlineSwitch.Changed -= OnlineChanged;
            foreach (Mod mod in Kit.All()) mod.SaveIfDue(true);
            Unlock();
            if (button != null && ApplicationLauncher.Instance != null) ApplicationLauncher.Instance.RemoveModApplication(button);
            if (icon != null) Destroy(icon);
            if (Instance == this) Instance = null;
        }

        void OnApplicationQuit()
        {
            Reports.Write(true, true);
            foreach (Mod mod in Kit.All()) mod.SaveIfDue(true);
            // (on Windows, a mod brought up to date waits for the game to close to be put in: Updater)
            Updater.Closing();
        }

        /// <summary>
        /// (Since 0.9.0.) What the window is drawn from: a component of its own, switched on only while the window is open. The game
        /// calls every switched-on component's drawing for each event of its interface, several a frame (laying out, painting, each
        /// key and move of the pointer), and a shut window was still called for all of them, to say it had nothing to draw.
        /// </summary>
        sealed class Drawing : MonoBehaviour
        {
            internal Host host;
#if DEV
            void OnGUI()
            {
                long began = System.Diagnostics.Stopwatch.GetTimestamp();
                if (host != null) host.Draw();
                ownDraw += System.Diagnostics.Stopwatch.GetTimestamp() - began;
                ownDraws++;
            }
#else
            void OnGUI() { if (host != null) host.Draw(); }
#endif
        }
        Drawing drawing;

        void Update()
        {
#if DEV
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            try { Work(); }
            finally { ownUpdate += System.Diagnostics.Stopwatch.GetTimestamp() - began; }
        }

        void Work()
        {
#endif
            if (drawing != null) { bool shows = open && Kit.Mods.Count > 0; if (drawing.enabled != shows) drawing.enabled = shows; }
            for (int n = 0; n < Kit.Mods.Count; n++) Kit.Mods[n].SaveIfDue();
            Kit.Own.SaveIfDue();
            Reports.Frame(this);
            Letters.Frame(this);
            bool loading = HighLogic.LoadedScene == GameScenes.LOADING || HighLogic.LoadedScene == GameScenes.LOADINGBUFFER;
            Pointer(open && !loading && Kit.Mods.Count > 0 && drawnHigh > 0f);
            if (loading) return;
            Engines.Ahead();
            if (Kit.WindowKey.Pressed) Open = !open;
            // (measuring is begun and ended here, outside the window's drawing: setting it up wraps that drawing's own methods too)
            if (measure != 0)
            {
                IMeter meter = Meter.Best;
                try
                {
                    if (meter != null && measure > 0 && open && !meter.Running) meter.Start();
                    else if (meter != null && measure < 0 && meter.Running) meter.Stop();
                }
                catch (Exception ex) { Kit.Log("Keystone", "measuring: " + ex.Message); }
                measure = 0;
            }
            if (button == null && Kit.Mods.Count > 0 && ApplicationLauncher.Ready && ApplicationLauncher.Instance != null)
            {
                if (icon == null) icon = Icon();
                button = ApplicationLauncher.Instance.AddModApplication(() => Open = true, () => Open = false, null, null, null, null, ApplicationLauncher.AppScenes.ALWAYS, icon);
                if (open) button.SetTrue(false);
            }
        }

        void Draw()
        {
            if (!open || Kit.Mods.Count == 0) return;
            if (HighLogic.LoadedScene == GameScenes.LOADING || HighLogic.LoadedScene == GameScenes.LOADINGBUFFER) return;
            if (HighLogic.Skin != null) GUI.skin = HighLogic.Skin;
            // A key being chosen for one of the keys on a page: the key pressed is for that, and for nothing else.
            Event e = Event.current;
            if (Hotkey.Choosing != null && e.type == EventType.KeyDown && Hotkey.Choosing.Take(e)) e.Use();
            // (drawn at the size the player has set for the rest of the game's interface)
            float scale = UiScale;
            Matrix4x4 before = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float wide = Screen.width / scale, high = Screen.height / scale;
            if (window.x < 0f) window.x = Mathf.Max(0f, 0.5f * (wide - Width) - 140f);
            // (kept on the screen: all of it, where it fits)
            window.x = Mathf.Clamp(window.x, 0f, Mathf.Max(0f, wide - Width));
            window.y = Mathf.Clamp(window.y, 0f, Mathf.Max(0f, high - Mathf.Min(drawnHigh, high)));
            // How tall it is to be is found afresh in every laying out (a height of nought asks for that): what is in it
            // changes from page to page. In the laying out only. Asked in every event, as it first was, the nought came
            // back as the window's height in every frame in which the game had itself moved the window (its own dragging,
            // GUI.DragWindow, and the wheel over it): the window was drawn with no height then, and so blinked for as long
            // as it was being dragged. (Seen with the pointer: 8 drawings of 8 in a drag; none since.)
            // Where it is, is this mod's alone to say: it is carried by hand (see Pointer).
            window.width = Width;
            window.height = e.type == EventType.Layout ? 0f : drawnHigh;
            Rect given = GUILayout.Window(WindowId, window, Draw, "Mods", GUILayout.Width(Width));
            if (e.type == EventType.Repaint && given.height > 0f) drawnHigh = given.height;
#if DEV
            if (tracing > 0) Trace(e.type + " asked " + window.height.ToString("F0") + " given " + given.height.ToString("F0") + " at " + given.x.ToString("F0") + "," + given.y.ToString("F0") + (e.isMouse ? " mouse " + e.mousePosition.x.ToString("F0") + "," + e.mousePosition.y.ToString("F0") : "") + (InputLockManager.IsLocked(ControlTypes.CAMERACONTROLS) ? " locked" : " free"));
#endif
            // While something is being typed into the window, or a key chosen, the keys are for the window: an M must not open the map.
            bool typed = (GUI.GetNameOfFocusedControl() ?? "").StartsWith(TypedName, StringComparison.Ordinal) || Hotkey.Choosing != null;
            if (typed && !typing) { InputLockManager.SetControlLock(ControlTypes.KEYBOARDINPUT, TypingLock); typing = true; }
            else if (!typed && typing) { InputLockManager.RemoveControlLock(TypingLock); typing = false; }
            GUI.matrix = before;
        }

        /// <summary>
        /// The pointer and the window, once a frame and before the game's cameras look at the wheel. While the pointer is
        /// over the window, or has hold of it, a click or the wheel is for the window and not for what lies under it; and
        /// a window held by its top edge goes with the pointer.
        ///
        /// (Once a frame, from where the window was last drawn. As it first was this was seen to in every event of the
        /// drawing, from the place the game gave back. In a laying out that place has no height yet, so the hold on the
        /// cameras was let go there and taken again at the drawing, twice a frame; and a turn of the wheel over the window
        /// is handed to the window's own drawing alone, the rest is not run for it, so the hold stayed let go and the
        /// camera took the wheel as well: 48 m to 62 m from the rocket on one turn, as seen.)
        /// </summary>
        void Pointer(bool shows)
        {
            float scale = UiScale;
            Vector2 pointer = PointerAt();
            if (carried && (!shows || !Input.GetMouseButton(0))) { carried = false; Keep(); }
            if (sizing && (!shows || !Input.GetMouseButton(0))) { sizing = false; Keep(); }
            if (sizing)
            {
                float high = Screen.height / scale;
                Width = Mathf.Clamp(sizedWide + (pointer.x - sizedFrom.x), Narrowest, Mathf.Min(Widest, Screen.width / scale - window.x));
                tall = Mathf.Clamp(sizedTall + (pointer.y - sizedFrom.y), 110f, Mathf.Max(110f, high - 12f - chrome - window.y));
            }
            if (carried)
            {
                window.x = Mathf.Clamp(pointer.x - carriedBy.x, 0f, Mathf.Max(0f, Screen.width / scale - Width));
                window.y = Mathf.Clamp(pointer.y - carriedBy.y, 0f, Mathf.Max(0f, Screen.height / scale - Mathf.Min(drawnHigh, Screen.height / scale)));
            }
            bool over = shows && (carried || sizing || new Rect(window.x, window.y, Width, drawnHigh).Contains(pointer));
            // (asked of the game itself, not remembered: the game lets every hold go at times, from its pause menu for one)
            bool held = InputLockManager.lockStack.ContainsKey(Lock);
            if (over && !held) InputLockManager.SetControlLock(ControlTypes.CAMERACONTROLS | ControlTypes.KSC_ALL | ControlTypes.EDITOR_SOFT_LOCK, Lock);
            else if (!over && held) InputLockManager.RemoveControlLock(Lock);
        }

        /// <summary>Where the pointer is, in the game's interface units from the top left of the screen.</summary>
        static Vector2 PointerAt()
        {
            float scale = UiScale;
            return new Vector2(Input.mousePosition.x / scale, (Screen.height - Input.mousePosition.y) / scale);
        }

        void Unlock(bool all = true)
        {
            InputLockManager.RemoveControlLock(Lock);
            carried = false;
            if (all && typing)
            {
                InputLockManager.RemoveControlLock(TypingLock);
                typing = false;
                GUIUtility.keyboardControl = 0;
            }
        }

        /// <summary>Go to a mod's page (nothing: the list), at the start of the next drawing.</summary>
        void Go(Listed one)
        {
            wanted = one;
            going = true;
        }

        void Draw(int id)
        {
            Event e = Event.current;
            // (the game's window is see-through; a little more darkness behind the words, so that what lies under the window does not show through them)
            if (e.type == EventType.Repaint)
            {
                if (backdrop == null) backdrop = Flat(0.03f, 0.5f);
                if (drawnHigh > 30f) GUI.DrawTexture(new Rect(3f, 20f, Width - 6f, drawnHigh - 23f), backdrop);
            }
            if (e.type == EventType.Layout)
            {
                // (what a click asked for is done here, before anything is laid out: the page is then the same from the laying out to the drawing)
                if (going)
                {
                    shown = wanted; going = false;
                    pageScroll = Vector2.zero; pageHigh = 0f;
                    Hotkey.Choosing = null;
                    if (GUI.GetNameOfFocusedControl() != SearchName) GUIUtility.keyboardControl = 0;
                }
                if (shown != null && shown != CostsPage && shown != KeysPage && shown != FeedbackPage && shown != UpdatesPage && shown != ReportsPage && !Listing.All.Contains(shown)) shown = Find(shown.Id);
                filter = filterWanted;
                search = searchTyped;
                tagsShown = Listing.HasTags;
                byTag = byTagWanted && tagsShown;
                if (foldWanted != null)
                {
                    if (!folded.Remove(foldWanted)) folded.Add(foldWanted);
                    foldWanted = null;
                    Keep();
                }
                // (the page's view changed only between one drawing and the next, as the page itself is)
                if (viewWanted >= 0) { Kit.AdvancedShown.Value = viewWanted == 1; viewWanted = -1; }
                float high = Screen.height / UiScale;
                room = Mathf.Max(110f, Mathf.Min(tall > 0f ? tall : high * 0.62f, high - 12f - chrome));
            }
            try
            {
                if (shown == null) List(); else if (shown == CostsPage) Costs(); else if (shown == KeysPage) Keys(); else if (shown == FeedbackPage) FeedbackShown();
                else if (shown == UpdatesPage) UpdatesShown(); else if (shown == ReportsPage) ReportsShown(); else Page(shown);
            }
            catch (ExitGUIException) { throw; }
            catch (Exception ex) { GUILayout.Label(ex.GetType().Name + ": " + ex.Message, Small); }
            if (e.type == EventType.Repaint) tip = GUI.tooltip ?? "";
            GUILayout.Label(string.IsNullOrEmpty(tip) ? " " : tip, Small, GUILayout.MinHeight(30f));
            GUILayout.BeginHorizontal();
            Mod settings = shown == null ? null : shown.Mod ?? (shown.Base ? Kit.Own : null);
            if (settings != null) { if (GUILayout.Button("Defaults", GUILayout.Width(90f))) settings.Reset(); }
            else GUILayout.Space(90f);
            GUILayout.FlexibleSpace();
            GUILayout.Label("<size=10><color=#909090>Keystone " + Kit.Version + (Kit.WindowKey.Code != KeyCode.None ? "  ·  " + Kit.WindowKey.Shown : "") + "</color></size>", Line);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close", GUILayout.Width(90f))) Open = false;
            GUILayout.EndHorizontal();
            // (how tall everything but the part that scrolls is, from this one drawing: the foot's bottom, less that part)
            if (e.type == EventType.Repaint) chrome = Mathf.Clamp(GUILayoutUtility.GetLastRect().yMax + 12f - partShown, 60f, 500f);
            // Carried by its top edge. By hand (Pointer does the carrying): the game's own way of it, GUI.DragWindow, moves
            // the window behind this mod's back, and that is what made it blink (see where it is drawn).
            bool pressed = e.type == EventType.MouseDown;
            if (Held(new Rect(0f, 0f, Width, 24f), GripHint, out Vector2 _) && pressed)
            {
                carriedBy = PointerAt() - new Vector2(window.x, window.y);
                carried = true;
            }
            // (Since 0.9.0.) Made larger or smaller by the grip in its lower right corner: wider, and its list or page taller.
            if (drawnHigh > 40f)
            {
                Rect grip = new Rect(Width - 19f, drawnHigh - 19f, 17f, 17f);
                if (e.type == EventType.Repaint) GUI.DrawTexture(grip, GripMark());
                GUI.Label(grip, new GUIContent("", "Drag to make the window wider or narrower, taller or shorter."));
                if (pressed && grip.Contains(e.mousePosition))
                {
                    sizing = true; sizedFrom = PointerAt(); sizedWide = Width; sizedTall = room;
                    e.Use();
                }
            }
        }

        /// <summary>
        /// (Since 0.9.0.) Where the window is and how large, kept from one game to the next: in Keystone's folder, in a file of its
        /// own (not among the settings: nothing to set by hand), written when the player lets go of it; and whether the list is
        /// by tag, with the headings that are shut, written as each is clicked.
        /// </summary>
        void Kept(bool read)
        {
            string path = Kit.Folder + "window.cfg";
            try
            {
                if (read)
                {
                    if (!System.IO.File.Exists(path)) return;
                    ConfigNode n = ConfigNode.Load(path);
                    if (n == null) return;
                    float x = window.x, y = window.y, w = Width, t = tall;
                    if (n.TryGetValue("x", ref x) && n.TryGetValue("y", ref y)) { window.x = x; window.y = y; }
                    if (n.TryGetValue("width", ref w)) Width = Mathf.Clamp(w, Narrowest, Widest);
                    if (n.TryGetValue("tall", ref t)) tall = Mathf.Max(0f, t);
                    window.width = Width;
                    n.TryGetValue("byTag", ref byTagWanted);
                    string were = "";
                    if (n.TryGetValue("shut", ref were))
                    {
                        folded.Clear();
                        foreach (string tag in were.Split(',')) if (tag.Trim().Length > 0 && tag.Trim() != "nothing") folded.Add(tag.Trim());
                    }
                    return;
                }
                System.IO.Directory.CreateDirectory(Kit.Folder);
                var o = new ConfigNode();
                o.AddValue("x", window.x.ToString("F0", System.Globalization.CultureInfo.InvariantCulture));
                o.AddValue("y", window.y.ToString("F0", System.Globalization.CultureInfo.InvariantCulture));
                o.AddValue("width", Width.ToString("F0", System.Globalization.CultureInfo.InvariantCulture));
                o.AddValue("tall", tall.ToString("F0", System.Globalization.CultureInfo.InvariantCulture));
                o.AddValue("byTag", byTagWanted);
                var shut = new List<string>(folded);
                o.AddValue("shut", shut.Count > 0 ? string.Join(",", shut.ToArray()) : "nothing");
                o.Save(path);
            }
            catch (Exception ex) { Kit.Log("Keystone", "could not " + (read ? "read" : "keep") + " where the window is: " + ex.Message); }
        }

        void Keep() => Kept(false);

        static Texture2D gripMark;
        /// <summary>The grip: three short lines across the corner, grey, as a window's corner is marked to be taken hold of.</summary>
        static Texture2D GripMark()
        {
            if (gripMark != null) return gripMark;
            const int S = 17;
            gripMark = new Texture2D(S, S, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    // (y counts up from the bottom in a texture: the corner is where x is large and y small, and the lines run from its
                    // lower left to its upper right, x - y the same along each)
                    int d = x - y;
                    bool on = d >= 1 && (d % 5 == 1 || d % 5 == 2) && x < S - 1 && y > 0;
                    px[y * S + x] = on ? new Color32(160, 168, 178, 230) : new Color32(0, 0, 0, 0);
                }
            gripMark.SetPixels32(px);
            gripMark.Apply();
            return gripMark;
        }

        static Listed Find(string id)
        {
            foreach (Listed one in Listing.All) if (one.Id == id) return one;
            return null;
        }

        // ---------------------------------------------------------------- the list of mods

        /// <summary>The mods the list shows just now, as filtered and searched.</summary>
        List<Listed> Showing()
        {
            var list = new List<Listed>();
            string looked = search.Trim();
            foreach (Listed one in Listing.All)
            {
                if (filter == 1 && one.ModName == null && !one.Base) continue;
                if (filter == 2 && !one.Behind) continue;
                if (looked.Length > 0 && !Matches(one, looked)) continue;
                list.Add(one);
            }
            return list;
        }

        static bool Matches(Listed one, string words)
        {
            if (SettingsMatching(one, words).Count > 0) return true;
            foreach (string word in words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                // ("#" and a tag, or the beginning of one: a mod with that tag, whatever else it says of itself)
                bool found = false;
                if (word[0] == '#')
                {
                    foreach (string tag in one.Tags) if (Asked(word, tag)) found = true;
                    if (!found) return false;
                    continue;
                }
                foreach (string text in new[] { one.Name, one.Author, one.About, one.Id, string.Join(" ", one.Folders.ToArray()) })
                    if (text != null && text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) found = true;
                foreach (string tag in one.Tags)
                    if (tag.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 || Listing.TagName(tag).IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) found = true;
                if (!found) return false;
            }
            return true;
        }

        /// <summary>Whether a word of the search that begins with "#" asks for a tag: its beginning, as it is typed.</summary>
        static bool Asked(string word, string tag) => tag.StartsWith(word.Substring(1), StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The settings of a mod (of Keystone's, or Keystone's own) whose name, or whose words when pointed at, have every word
        /// searched for: a setting can be looked for by what it does without knowing which mod has it ("shadow", "exposure").
        /// </summary>
        static List<Setting> SettingsMatching(Listed one, string words)
        {
            matched.Clear();
            Mod mod = one.Mod ?? (one.Base ? Kit.Own : null);
            string[] wanted = words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (mod == null || wanted.Length == 0) return matched;
            foreach (Setting setting in mod.Settings)
            {
                bool all = true;
                foreach (string word in wanted)
                    if ((setting.Label ?? "").IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0 && (setting.Hint ?? "").IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) { all = false; break; }
                if (all) matched.Add(setting);
            }
            return matched;
        }
        static readonly List<Setting> matched = new List<Setting>();

        void List()
        {
            IList<Listed> all = Listing.All;
            bool anyNewer = false;
            foreach (Listed one in all) if (one.Behind) anyNewer = true;
            GUILayout.BeginHorizontal();
            SearchBox();
            GUILayout.Space(4f);
            // (whether there is a filter for newer versions is settled in the frame's layout, the same in its every event: the filters
            // are a button each, and a newer version learnt between two events would make one more control than was laid out)
            if (Event.current.type == EventType.Layout) newerShown = anyNewer;
            string[] filters = newerShown ? new[] { "All", "With settings", "Newer" } : new[] { "All", "With settings" };
            // (no newer versions any more: the filter for them goes, and the list is the whole list again)
            if (filter >= filters.Length) filterWanted = 0;
            // (each filter as wide as its name: in a toolbar of equal parts "With settings" was cut short, 2026-11-06)
            int at = Mathf.Min(filter, filters.Length - 1);
            for (int n = 0; n < filters.Length; n++)
                if (GUILayout.Toggle(n == at, filters[n], GUI.skin.button, GUILayout.Width(Wide(filters[n]))) && n != at) filterWanted = n;
            // (since 0.11.0: the page of every key at the head of the list, where it is seen; it was a small button at the foot,
            // and the owner asked for the keys "in the Keystone menu", 2026-11-06)
            GUILayout.Space(4f);
            if (GUILayout.Button(new GUIContent("Keys", "Every key of every mod in one list: what each does, and where one is also another mod's or the game's own."), GUILayout.Width(Wide("Keys")))) Go(KeysPage);
            GUILayout.EndHorizontal();
            // (the switch for the list by tag beside the game's line, not among the filters: with "Newer" the first line has no room
            // for it in the narrowest window)
            // (since 0.14.0, the owner: "add an update page": its button here, on every list, whatever there is to do)
            if (tagsShown)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("<size=11><color=#9a9a9a>" + Listing.Game + "</color></size>", Rich, GUILayout.ExpandWidth(true));
                UpdatesButton(all);
                bool asked = GUILayout.Toggle(byTag, new GUIContent("By tag", "The mods under what CKAN says each is about: graphics, parts, physics and so on. A mod with several tags is under each of them. To search for one, type # and its name: #graphics"), GUI.skin.button, GUILayout.Width(Wide("By tag")));
                if (asked != byTag) { byTagWanted = asked; Keep(); }
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("<size=11><color=#9a9a9a>" + Listing.Game + "</color></size>", Rich, GUILayout.ExpandWidth(true));
                UpdatesButton(all);
                GUILayout.EndHorizontal();
            }
            UpdateAll(all);

            List<Listed> showing = Showing();
            if (Event.current.type == EventType.Layout) listScrolls = listHigh > room + 1f;
            if (listScrolls) listScroll = GUILayout.BeginScrollView(listScroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(room));
            GUILayout.BeginVertical();
            if (byTag) ByTag(showing);
            bool ours = false, theirs = false;
            foreach (Listed one in showing)
            {
                if (byTag) break;
                bool mine = one.ModName != null || one.Base;
                if (mine && !ours) { ours = true; Heading("With settings here", "Keystone's mods: the switch is each mod's own, as on its page. Click a mod for its settings."); }
                if (!mine && !theirs) { theirs = true; if (ours) GUILayout.Space(6f); Heading("Every other mod installed", "As each describes itself: in what CKAN recorded when it installed it, in its .version file, and in its libraries. Click one for more."); }
                RowFor(one);
            }
            if (showing.Count == 0) GUILayout.Label(all.Count == 0 ? "No mods found." : "Nothing matches.", Small);
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint) listHigh = GUILayoutUtility.GetLastRect().height;
            if (listScrolls) GUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint) partShown = GUILayoutUtility.GetLastRect().height;
            OnlineLine();
        }

        /// <summary>
        /// The mods under CKAN's tags: those that say what a mod is about, by name; then those that say what it is made of, which
        /// most mods have; then the mods with none. Each heading opens and shuts, and says how many are under it. A mod with
        /// several tags is under each. Where a tag is searched for ("#graphics"), its heading alone, open.
        /// </summary>
        void ByTag(List<Listed> showing)
        {
            var asked = new List<string>();
            foreach (string word in search.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) if (word[0] == '#' && word.Length > 1) asked.Add(word);
            var tags = new List<string>();
            int none = 0;
            foreach (Listed one in showing)
            {
                if (one.Tags.Count == 0) none++;
                foreach (string tag in one.Tags)
                    if (!tags.Contains(tag) && (asked.Count == 0 || asked.Exists(word => Asked(word, tag)))) tags.Add(tag);
            }
            tags.Sort((a, b) =>
            {
                int made = (Array.IndexOf(Listing.MadeOf, a) >= 0 ? 1 : 0) - (Array.IndexOf(Listing.MadeOf, b) >= 0 ? 1 : 0);
                return made != 0 ? made : string.Compare(Listing.TagName(a), Listing.TagName(b), StringComparison.OrdinalIgnoreCase);
            });
            foreach (string tag in tags)
            {
                int under = 0;
                foreach (Listed one in showing) if (one.Tags.Contains(tag)) under++;
                string means = Listing.TagMeans(tag);
                bool open = asked.Count > 0 || !folded.Contains(tag);
                if (TagHeading(Listing.TagName(tag), under, open, (means.Length > 0 ? char.ToUpperInvariant(means[0]) + means.Substring(1) + ". " : "") + "CKAN's tag for it is " + tag + ".") && asked.Count == 0) foldWanted = tag;
                if (open) foreach (Listed one in showing) if (one.Tags.Contains(tag)) RowFor(one);
            }
            if (none > 0)
            {
                bool open = !folded.Contains(NoTags);
                if (TagHeading("No tags", none, open, "Not installed by CKAN, or given no tags there.")) foldWanted = NoTags;
                if (open) foreach (Listed one in showing) if (one.Tags.Count == 0) RowFor(one);
            }
        }

        /// <summary>A tag's heading: whether it is open, its name, and how many mods are under it. True: clicked.</summary>
        static bool TagHeading(string name, int under, bool open, string hint)
        {
            return GUILayout.Button(new GUIContent(" <b>" + Safe(name) + "</b>  <color=#9a9a9a>" + under + "</color>", FoldMark(open), hint + (open ? " Click to shut it." : " Click to open it.")), Fold, GUILayout.ExpandWidth(true));
        }

        static GUIStyle fold;
        static GUIStyle Fold
        {
            get
            {
                if (fold == null)
                {
                    fold = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = false, alignment = TextAnchor.MiddleLeft, imagePosition = ImagePosition.ImageLeft };
                    fold.padding = new RectOffset(5, 4, 4, 3);
                    fold.margin = new RectOffset(2, 2, 4, 1);
                    fold.border = new RectOffset(0, 0, 0, 0);
                    fold.hover.background = Flat(0.25f, 0.6f); fold.active.background = Flat(0.32f, 0.7f);
                    fold.hover.textColor = fold.active.textColor = fold.normal.textColor = Color.white;
                }
                return fold;
            }
        }

        static Texture2D foldShut, foldOpen;
        /// <summary>The mark by a heading: a small triangle pointing down where it is open, to the right where it is shut.</summary>
        static Texture2D FoldMark(bool open)
        {
            Texture2D made = open ? foldOpen : foldShut;
            if (made != null) return made;
            const int S = 11, Fine = 4;
            made = new Texture2D(S, S, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    // (how much of the point is inside, from sixteen places in it: y counts up from the bottom in a texture)
                    int inside = 0;
                    for (int k = 0; k < Fine * Fine; k++)
                    {
                        float a = (x + (k % Fine + 0.5f) / Fine) / S, b = (y + (k / Fine + 0.5f) / Fine) / S;
                        // (along the way it points, and across that from its middle)
                        float along = open ? 1f - b : a, across = Mathf.Abs((open ? a : b) - 0.5f);
                        if (along > 0.2f && along < 0.85f && across < (0.85f - along) / 0.65f * 0.45f) inside++;
                    }
                    px[y * S + x] = new Color32(190, 198, 208, (byte)(255 * inside / (Fine * Fine)));
                }
            made.SetPixels32(px);
            made.Apply();
            if (open) foldOpen = made; else foldShut = made;
            return made;
        }

        bool newerShown;

        // (since 0.12.0: the owner, "also add an update all button to keystone")
        int updatable;
        bool allButton, allWords;

        /// <summary>
        /// Under the head of the list, where there is a mod with a newer version that Keystone can put in (Updater.CanUpdate): a
        /// button that brings every one of them up to it, one after another, as each one's own button on its page would
        /// (Updater.BeginAll), and what it said of them. Whether the button and its words are there is settled in the frame's
        /// layout, the same in its every event, as the filters are.
        /// </summary>
        void UpdateAll(IList<Listed> all)
        {
            if (Event.current.type == EventType.Layout)
            {
                if (!Updater.AllBusy) updatable = Updater.Updatable(all).Count;
                allButton = updatable > 0 || Updater.AllBusy;
                allWords = Updater.AllSaid.Length > 0;
            }
            if (allButton)
            {
                string label = Updater.AllBusy ? "Updating..." : "Update all (" + updatable + ")";
                GUILayout.BeginHorizontal();
                GUI.enabled = !Updater.Busy;
                if (GUILayout.Button(new GUIContent(label, "Brings every mod with a newer version up to it, one after another, as each one's own button on its page does: its newest release fetched from its GitHub page, checked to hold only its own folders, and put in their place (on Windows, when you close the game). The old versions are kept in Keystone/Replaced. A mod CKAN installed is left to CKAN, and a pre-release to its own page."), GUILayout.Width(Wide(label))) && !Updater.Busy)
                    Updater.BeginAll(this, all);
                GUI.enabled = true;
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            if (allWords) GUILayout.Label(Safe(Updater.AllSaid), Small);
        }

        /// <summary>A button just wide enough for its words.</summary>
        static float Wide(string words) => Mathf.Ceil(GUI.skin.button.CalcSize(new GUIContent(words)).x) + 6f;

        static void Heading(string words, string hint)
        {
            GUILayout.Label(new GUIContent("<b>" + words + "</b>", hint), Line);
        }

        void SearchBox()
        {
            bool had = GUI.GetNameOfFocusedControl() == SearchName;
            Event e = Event.current;
            if (had && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { searchTyped = ""; GUIUtility.keyboardControl = 0; e.Use(); }
            GUI.SetNextControlName(SearchName);
            searchTyped = GUILayout.TextField(searchTyped, 40, GUILayout.MinWidth(60f), GUILayout.MaxWidth(160f), GUILayout.ExpandWidth(true));
            if (searchTyped.Length == 0 && !had && e.type == EventType.Repaint)
            {
                Rect at = GUILayoutUtility.GetLastRect();
                GUI.Label(new Rect(at.x + 6f, at.y, at.width - 6f, at.height), "<size=11><color=#8a8a8a>search</color></size>", Rich);
            }
            if (had && e.type == EventType.MouseDown && !GUILayoutUtility.GetLastRect().Contains(e.mousePosition)) GUIUtility.keyboardControl = 0;
        }

        void RowFor(Listed one)
        {
            Mod mod = one.Mod;
            Toggle on = mod?.Switch;
            GUILayout.BeginHorizontal();
            Rect box = GUILayoutUtility.GetRect(Box, Box, GUILayout.Width(Box), GUILayout.ExpandHeight(true));
            bool clicked = GUILayout.Button(new GUIContent(RowText(one, mod, on), RowHint(one, mod)), RowStyle, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            if (on != null)
            {
                bool had = on.Value;
                bool now = GUI.Toggle(new Rect(box.x + 3f, box.y + 0.5f * box.height - 10f, Box - 4f, 20f), had, new GUIContent("", on.Hint ?? ""));
                if (now != had) on.Value = now;
            }
            if (clicked) Go(one);
        }

        internal static string Safe(string text) => (text ?? "").Replace("<", "< ");

        static string RowText(Listed one, Mod mod, Toggle on)
        {
            var s = new StringBuilder();
            bool off = on != null && !on.Value;
            s.Append("<b>").Append(Safe(one.Name)).Append("</b>");
            if (one.Version.Length > 0) s.Append("  <size=11><color=").Append(one.Behind ? "#e0b050" : "#a8b0b8").Append(">").Append(Safe(one.Version)).Append("</color></size>");
            Badges(one, s);
            string second = Second(one, mod, on);
            if (second.Length > 0) s.Append("\n<size=11><color=").Append(off ? "#e8a860" : "#c4cad0").Append(">").Append(second).Append("</color></size>");
            // (searching: the settings of it that match, by name)
            string looked = Instance != null ? Instance.search.Trim() : "";
            if (looked.Length > 0)
            {
                List<Setting> found = SettingsMatching(one, looked);
                if (found.Count > 0)
                {
                    s.Append("\n<size=11><color=#9fc8ff>");
                    for (int i = 0; i < found.Count && i < 4; i++) s.Append(i > 0 ? ", " : "").Append(Safe(found[i].Label.Trim()));
                    if (found.Count > 4) s.Append(" and ").Append(found.Count - 4).Append(" more");
                    s.Append("</color></size>");
                }
            }
            return s.ToString();
        }

        static void Badges(Listed one, StringBuilder s)
        {
            if (one.Behind) s.Append("  <size=11><color=#86d086>newer: ").Append(Safe(one.Latest)).Append("</color></size>");
            // (since 0.13.0: a newer release its makers marked a prerelease, to try on its page)
            if (one.PreNewer) s.Append("  <size=11><color=#e0b050>pre-release: ").Append(Safe(one.Pre)).Append("</color></size>");
            // (since 0.9.0: errors its own code has logged this run)
            int errors = one.Mod != null ? one.Mod.Errors : 0;
            if (errors > 0) s.Append("  <size=11><color=#ff8a70>").Append(errors == 1 ? "an error" : errors + " errors").Append("</color></size>");
            if (one.Note.StartsWith("its library did not load", StringComparison.Ordinal)) s.Append("  <size=11><color=#ff8a70>did not load</color></size>");
            foreach (Need need in one.Needs)
                if (need.Met == null && !need.Game) { s.Append("  <size=11><color=#ff8a70>needs ").Append(Safe(need.Name.Replace("|", " or "))).Append("</color></size>"); break; }
            string range = one.OutOfRange;
            if (range.Length > 0) s.Append("  <size=11><color=#e0b050>").Append(range).Append("</color></size>");
            if (one.Library && !one.Base) s.Append("  <size=11><color=#8c8c8c>library</color></size>");
            // (while measuring: what it costs the game's main thread)
            IMeter meter = Meter.Best;
            if (meter != null && meter.Running)
                foreach (Cost cost in meter.Costs)
                    if (cost.Who == one) { s.Append("  <size=11><color=#9fc8ff>").Append(Ms(cost.Ms)).Append(" ms</color></size>"); break; }
        }

        static string Ms(double ms) => ms.ToString(ms < 0.095 ? "F3" : ms < 9.95 ? "F2" : "F1", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The line under a mod's name: how it is doing (Keystone's mods), or what it is.</summary>
        static string Second(Listed one, Mod mod, Toggle on)
        {
            if (mod != null)
            {
                if (on != null && !on.Value) return "off";
                string said = null;
                if (mod.Status != null)
                {
                    try { said = mod.Status(); }
                    catch (Exception ex) { said = ex.GetType().Name; }
                }
                if (!string.IsNullOrEmpty(said)) return Short(Safe(said), 110);
                int changed = mod.Changes;
                return changed == 0 ? "settings as installed" : changed + (changed == 1 ? " setting changed" : " settings changed");
            }
            if (one.Base) return "the base the mods above stand on" + (Kit.Own.Changes > 0 ? "; " + Kit.Own.Changes + (Kit.Own.Changes == 1 ? " setting changed" : " settings changed") : "");
            if (one.About.Length > 0) return Short(Safe(one.About), 110);
            if (one.Note.Length > 0) return Safe(one.Note);
            return one.Folders.Count > 0 && one.Folders[0].Length > 0 ? "in GameData/" + Safe(string.Join(", ", one.Folders.ToArray())) : "";
        }

        static string Short(string text, int most) => text.Length <= most ? text : text.Substring(0, most - 3).TrimEnd() + "...";

        static string RowHint(Listed one, Mod mod)
        {
            string about = mod != null ? mod.About : one.About;
            // (and with a newer version out: what is new in it in a few words, as its makers put it for Keystone; since 0.13.0
            // those words and no more, where it was the first line of its notes)
            string news = "";
            if (one.Behind && one.LatestWhat.Length > 0) news = "\nNew in " + one.Latest + ": " + one.LatestWhat;
            if (one.PreNewer) news += "\nPre-release " + one.Pre + (one.PreWhat.Length > 0 ? ": " + one.PreWhat : "") + " (for testing: it may have bugs)";
            // (and the last error its own code logged, if any: the whole of it is in KSP.log)
            string error = mod != null && mod.Errors > 0 ? "\nLast error: " + Short(mod.LastError, 160) + " (KSP.log has the rest)" : "";
            return (string.IsNullOrEmpty(about) ? one.Name : about) + (one.Author.Length > 0 ? "  (" + one.Author + ")" : "") + news + error;
        }

        /// <summary>The foot of the list: what the mods cost, and looking online for newer versions, which is the player's to allow.</summary>
        void OnlineLine()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("What each mod costs", "How much of each frame every mod takes, and what each loaded from its folder."), GUILayout.Width(160f))) Go(CostsPage);
            // (since 0.12.0: a bug, an idea or a word of thanks, to the author's inbox)
            if (GUILayout.Button(new GUIContent("Send feedback", "Write to the author of Keystone's mods: a bug, an idea, what you liked or a question. It goes to the author's inbox."), GUILayout.Width(Wide("Send feedback")))) FeedbackOn(null);
            // (since 0.14.0: in versions that have them)
            if (Reports.Offered && GUILayout.Button(new GUIContent("Reports", "Small anonymous reports to the mods' author (errors, crashes, how fast the game runs): off unless you switch them on, and all that is in one is shown there."), GUILayout.Width(Wide("Reports")))) Go(ReportsPage);
            IMeter meter = Meter.Best;
            if (meter != null && meter.Running)
            {
                double all = 0;
                foreach (Cost cost in meter.Costs) all += cost.Ms;
                GUILayout.Label("<size=11><color=#9fc8ff>measuring: mods take " + Ms(all) + " ms of a " + meter.Frame.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " ms frame</color></size>", Rich);
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            Toggle allowed = Kit.OnlineSwitch;
            GUILayout.BeginHorizontal();
            bool now = GUILayout.Toggle(allowed.Value, new GUIContent(allowed.Label, allowed.Hint));
            if (now != allowed.Value) allowed.Value = now;
            GUILayout.FlexibleSpace();
            if (allowed.Value && GUILayout.Button(new GUIContent(Online.Looking ? "looking" : "Look now", "Ask now for every mod, not only those not looked at today."), GUILayout.Width(90f)) && !Online.Looking) Online.Look(this, true);
            GUILayout.EndHorizontal();
            if (allowed.Value && Online.State.Length > 0) GUILayout.Label("<size=11><color=#9a9a9a>" + Safe(Online.State) + "</color></size>", Rich);
        }

        // ---------------------------------------------------------------- what each mod costs

        static readonly GUILayoutOption NameWide = GUILayout.Width(150f), FigureWide = GUILayout.Width(52f);

        static void Figures(string name, string a, string b, string c, string d, bool heading = false)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(heading ? "<size=11><color=#9a9a9a>" + name + "</color></size>" : "<size=11>" + name + "</size>", Title, NameWide);
            foreach (string figure in new[] { a, b, c, d })
                GUILayout.Label("<size=11>" + (heading ? "<color=#9a9a9a>" + figure + "</color>" : figure) + "</size>", NumberRich, FigureWide);
            GUILayout.EndHorizontal();
        }

        static GUIStyle numberRich;
        static GUIStyle NumberRich => numberRich ?? (numberRich = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, wordWrap = false, richText = true });

        void Costs()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("All mods", "Back to the list of every mod."), GUILayout.Width(80f))) Go(null);
            GUILayout.Space(6f);
            GUILayout.Label("<b>What each mod costs</b>", Title, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            if (Event.current.type == EventType.Layout) pageScrolls = pageHigh > room + 1f;
            if (pageScrolls) pageScroll = GUILayout.BeginScrollView(pageScroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(room));
            GUILayout.BeginVertical();
            var culture = System.Globalization.CultureInfo.InvariantCulture;

            IMeter meter = Meter.Best;
            if (meter == null) GUILayout.Label("<color=#e0b050>" + Safe(Meter.WhyNot) + "</color>", Small);
            else
            {
                bool running = meter.Running;
                bool wants = GUILayout.Toggle(measure > 0 || (running && measure == 0), new GUIContent("Measure the game's main thread",
                    "While this is on, every mod's methods that the game or Unity calls (each frame's Update and the rest, its coroutines, what it hangs on events, its patches of the game) are timed. Turning it on holds the game still for a moment while that is set up. It goes off by itself when this window is closed."));
                if (wants && !running && measure == 0) measure = 1;
                if (!wants && running && measure == 0) measure = -1;
                if (running && meter.Frame > 0.01)
                {
                    double all = 0;
                    foreach (Cost cost in meter.Costs) all += cost.Ms;
                    GUILayout.Label("A frame takes " + meter.Frame.ToString("F1", culture) + " ms (" + (1000.0 / meter.Frame).ToString("F0", culture) + " a second). The mods' own work: " + Ms(all) + " ms of it ("
                                    + (100.0 * all / meter.Frame).ToString("F0", culture) + "%). The measuring itself adds about " + Ms(meter.Itself) + " ms.", Small);
                    bool bytes = meter.Costs.Count > 0 && meter.Costs[0].Bytes >= 0;
                    Figures("on average, over 3 s", "ms", "% frame", "worst ms", bytes ? "KB made" : "calls", true);
                    foreach (Cost cost in meter.Costs)
                    {
                        if (cost.Ms < 0.0005 && cost.Calls < 0.01) continue;
                        string name = cost.Who != null ? Safe(cost.Who.Name) : "<color=#9a9a9a>not any mod's</color>";
                        Figures(name, Ms(cost.Ms), (100.0 * cost.Ms / meter.Frame).ToString(cost.Ms / meter.Frame < 0.1 ? "F1" : "F0", culture), Ms(cost.Worst),
                                bytes ? (cost.Bytes / 1024.0).ToString("F1", culture) : cost.Calls.ToString(cost.Calls < 10 ? "F1" : "F0", culture));
                    }
                    GUILayout.Label("<color=#9a9a9a>" + Safe(meter.Report) + ".</color>", Small);
                }
                else if (running || measure > 0) GUILayout.Label("Measuring: the first figures come in a second.", Small);
                GUILayout.Label("<color=#9a9a9a>Only the game's main thread is timed. What a mod does on threads of its own (the explosions' smoke is worked out on one) is not in these figures, and nor is the graphics card's time. What the game itself does for a mod's parts (physics, drawing them) is the game's.</color>", Small);
            }

            GUILayout.Space(6f);
            GUILayout.Label("<b>Loaded from each mod's folder</b>", Rich);
            IList<Meter.Load> loads = Meter.Loaded;
            if (loads.Count == 0) GUILayout.Label("Nothing.", Small);
            else
            {
                Figures("pictures, models and sounds", "pictures", "models", "sounds", "memory", true);
                long sum = 0;
                foreach (Meter.Load load in loads)
                {
                    sum += load.Bytes;
                    Figures(Safe(load.Who.Name), load.Pictures.ToString(culture), load.Models.ToString(culture), load.Sounds.ToString(culture), Meter.Size(load.Bytes));
                }
                GUILayout.Label("<color=#9a9a9a>" + Meter.Size(sum) + " in all, estimated from each thing's size and form, through the game's own database. What a mod makes for itself while it runs is not counted. Managed memory in use by everything, game and mods together: "
                                + Meter.Size(GC.GetTotalMemory(false)) + ".</color>", Small);
            }
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint) pageHigh = GUILayoutUtility.GetLastRect().height;
            if (pageScrolls) GUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint) partShown = GUILayoutUtility.GetLastRect().height;
        }

        /// <summary>
        /// (Since 0.9.0.) Every key of every mod, in one list: each with what it does, whose it is, and where it is also another
        /// mod's or the game's own (its bindings as the player has them in its settings). A click on one goes to its mod's page,
        /// where it can be changed.
        /// </summary>
        void Keys()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("All mods", "Back to the list of every mod."), GUILayout.Width(80f))) Go(null);
            GUILayout.Space(6f);
            GUILayout.Label("<b>Every mod's keys</b>", Title, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            // (since 0.11.0: what is said of them all at the head, not the foot, and the keys under each mod's name, 2026-11-06)
            keyRows.Clear();
            int clashes = 0;
            foreach (Mod mod in Kit.All())
            {
                foreach (Setting setting in mod.Settings)
                {
                    if (!(setting is Hotkey key)) continue;
                    string clash = key.Clash() ?? key.GameClash();
                    if (clash != null) clashes++;
                    keyRows.Add(new KeyLine { Mod = mod, Shown = key.Code == KeyCode.None ? "no key" : key.Shown, Does = key.Label, Clash = clash, Hint = (key.Hint ?? "") + " Its key can be changed on " + mod.Name + "'s page.", Settable = true });
                }
                // (and the keys it reads by itself, not settings: listed and checked the same, but changed only in the mod, if at all)
                List<Mod.FixedKey> keys = mod.FixedKeys;
                for (int n = 0; n < keys.Count; n++)
                {
                    string clash = Hotkey.Clash(keys[n].Code, keys[n].Modifier, mod, null, n) ?? Hotkey.GameClash(keys[n].Code, keys[n].Modifier);
                    if (clash != null) clashes++;
                    keyRows.Add(new KeyLine { Mod = mod, Shown = Hotkey.Spoken(keys[n].Code, keys[n].Modifier), Does = keys[n].Does, Clash = clash, Hint = "A key " + mod.Name + " reads by itself: it cannot be changed here." });
                }
            }
            int count = keyRows.Count;
            GUILayout.Label(count == 0 ? "No mod has a key of its own." : count + (count == 1 ? " key" : " keys") + (clashes == 0 ? ", none the same as another's or the game's." : ", <color=#e0a040>" + clashes + " the same as another's or the game's</color>: a click goes to the mod, where it can be changed."), Small);
            GUILayout.Label("<color=#9a9a9a>" + Safe(Hotkey.ModifierName) + " is the game's modifier key: a key with it is pressed with it held. It is set in the game's settings (Input, \"Modifier key\"). A key in brackets is a setting, changed on its mod's page.</color>", Small);
            GUILayout.Space(4f);
            if (Event.current.type == EventType.Layout) pageScrolls = pageHigh > room + 1f;
            if (pageScrolls) pageScroll = GUILayout.BeginScrollView(pageScroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(room));
            GUILayout.BeginVertical();
            Mod under = null;
            foreach (KeyLine one in keyRows)
            {
                if (one.Mod != under)
                {
                    if (under != null) GUILayout.Space(4f);
                    under = one.Mod;
                    Heading(Safe(under.Name), "Click a key to go to " + under.Name + "'s page.");
                }
                KeyRow(one);
            }
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint) pageHigh = GUILayoutUtility.GetLastRect().height;
            if (pageScrolls) GUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint) partShown = GUILayoutUtility.GetLastRect().height;
        }

        struct KeyLine { public Mod Mod; public string Shown, Does, Clash, Hint; public bool Settable; }
        readonly List<KeyLine> keyRows = new List<KeyLine>();

        /// <summary>One key on the page of every key, its name in brackets when it is a setting (changed on the mod's page): a click
        /// goes to its mod's page.</summary>
        void KeyRow(KeyLine one)
        {
            var line = new StringBuilder();
            line.Append(Safe(one.Does));
            if (one.Clash != null) line.Append("\n<size=11><color=#e0a040>also ").Append(Safe(one.Clash)).Append("</color></size>");
            GUILayout.BeginHorizontal();
            string cap = one.Settable ? "<color=#ffe08a>[" + Safe(one.Shown) + "]</color>" : "<b>" + Safe(one.Shown) + "</b>";
            bool clicked = GUILayout.Button(new GUIContent(cap, one.Hint), RowStyle, GUILayout.Width(KeyCapWide));
            clicked |= GUILayout.Button(new GUIContent(line.ToString(), one.Hint), RowStyle, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            if (clicked)
            {
                Listed at = null;
                foreach (Listed listed in Listing.All) if (listed.Mod == one.Mod || (one.Mod == Kit.Own && listed.Base)) { at = listed; break; }
                if (at != null) Go(at);
            }
        }
        const float KeyCapWide = 128f;

        // ---------------------------------------------------------------- a mod's page

        void Page(Listed one)
        {
            Mod mod = one.Mod ?? (one.Base ? Kit.Own : null);
            List<Listed> order = Showing();
            int at = order.IndexOf(one);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("All mods", "Back to the list of every mod."), GUILayout.Width(80f))) Go(null);
            GUILayout.Space(6f);
            // (a long name goes onto a second line rather than pushing the buttons out of the window)
            GUILayout.Label("<b>" + Safe(one.Name) + "</b>  <size=11><color=#a0a0a0>" + Safe(one.Version) + "</color></size>", Title, GUILayout.ExpandWidth(true));
            // (since 0.12.0: for Keystone's own mods, which have one author, a message to that author about this one)
            if (mod != null && GUILayout.Button(new GUIContent("Feedback", "Write to the author about " + one.Name + ": a bug, an idea, what you liked or a question."), GUILayout.Width(Wide("Feedback")))) FeedbackOn(mod);
            if (order.Count > 1)
            {
                if (GUILayout.Button(new GUIContent("<", "The mod before this one in the list."), GUILayout.Width(26f))) Go(order[at <= 0 ? order.Count - 1 : at - 1]);
                if (GUILayout.Button(new GUIContent(">", "The mod after this one in the list."), GUILayout.Width(26f))) Go(order[at < 0 || at >= order.Count - 1 ? 0 : at + 1]);
            }
            GUILayout.EndHorizontal();
            string about = mod != null && !one.Base ? mod.About : one.About;
            if (!string.IsNullOrEmpty(about)) GUILayout.Label(Safe(about), Small);
            GUILayout.Space(4f);

            // The page is as tall as what is on it; only one too tall for the screen is given a bar to scroll by.
            if (Event.current.type == EventType.Layout) pageScrolls = pageHigh > room + 1f;
            if (pageScrolls) pageScroll = GUILayout.BeginScrollView(pageScroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(room));
            GUILayout.BeginVertical();
            if (mod != null)
            {
                // (since 0.11.0) A mod with fine details has a switch at its head: the settings most worth knowing, or every one. A
                // search shows what it found of them in either.
                int fine = mod.FineCount;
                bool every = Kit.AdvancedShown.Value;
                if (fine > 0)
                {
                    int was = every ? 1 : 0, now = GUILayout.Toolbar(was, Views, GUILayout.Width(180f));
                    if (now != was) viewWanted = now;
                }
                string looked = search.Trim();
                List<Setting> sought = fine > 0 && !every && looked.Length > 0 ? new List<Setting>(SettingsMatching(one, looked)) : null;
                int hidden = 0;
                for (int n = 0; n < mod.Settings.Count; n++)
                {
                    Setting setting = mod.Settings[n];
                    if (setting.Fine && !every && (sought == null || !sought.Contains(setting))) { if (setting.Key != null) hidden++; continue; }
                    try { setting.Draw(); }
                    catch (ExitGUIException) { throw; }
                    catch (Exception ex) { GUILayout.Label(setting.Label + ": " + ex.Message); }
                }
                if (hidden > 0) GUILayout.Label("<color=#9a9a9a>" + hidden + (hidden == 1 ? " more setting" : " more settings") + ", finer details, in Advanced at the head of the page.</color>", Small);
                // (since 0.11.0) The keys the mod reads by itself, which are not settings and so were on no page but the page of every
                // key: Alt+N was not on Kerbal News's page but in its words at the top, 2026-11-06.
                List<Mod.FixedKey> fixedKeys = mod.FixedKeys;
                if (fixedKeys.Count > 0)
                {
                    GUILayout.Space(4f);
                    GUILayout.Label(new GUIContent("<b>Keys</b>", "Keys " + mod.Name + " reads by itself: they cannot be changed here. Every mod's keys are in one list from the head of the list of mods."), Rich);
                    for (int n = 0; n < fixedKeys.Count; n++)
                    {
                        string clash = Hotkey.Clash(fixedKeys[n].Code, fixedKeys[n].Modifier, mod, null, n) ?? Hotkey.GameClash(fixedKeys[n].Code, fixedKeys[n].Modifier);
                        GUILayout.Label("<b>" + Safe(Hotkey.Spoken(fixedKeys[n].Code, fixedKeys[n].Modifier)) + "</b>  " + Safe(fixedKeys[n].Does) + (clash != null ? "  <color=#e0a040>also " + Safe(clash) + "</color>" : ""), Small);
                    }
                }
                if (mod.Panel != null)
                {
                    try { mod.Panel(); }
                    catch (ExitGUIException) { throw; }
                    catch (Exception ex) { GUILayout.Label(ex.GetType().Name + ": " + ex.Message, Small); }
                }
                GUILayout.Space(8f);
            }
            AboutIt(one, mod != null);
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint) pageHigh = GUILayoutUtility.GetLastRect().height;
            if (pageScrolls) GUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint) partShown = GUILayoutUtility.GetLastRect().height;
        }

        static readonly GUIContent[] Views = { new GUIContent("Simple", "The settings most worth knowing."), new GUIContent("Advanced", "Every setting, down to the finest details. The same for every mod's page.") };
        int viewWanted = -1;

        static string Ago(DateTime at)
        {
            TimeSpan since = DateTime.UtcNow - at;
            if (since.TotalMinutes < 2) return "just now";
            if (since.TotalHours < 2) return (int)since.TotalMinutes + " minutes ago";
            if (since.TotalDays < 2) return (int)since.TotalHours + " hours ago";
            return (int)since.TotalDays + " days ago";
        }

        /// <summary>What is known of a mod: who made it, its addresses, what it needs and what needs it, what game it is made for, where it is.</summary>
        void AboutIt(Listed one, bool hasSettings)
        {
            if (hasSettings) GUILayout.Label("<b>About it</b>", Rich);
            var said = new StringBuilder();
            if (one.Author.Length > 0) said.Append("By ").Append(Safe(one.Author)).Append(". ");
            if (one.Licence.Length > 0) said.Append("Licence: ").Append(Safe(one.Licence)).Append(". ");
            if (said.Length > 0) GUILayout.Label(said.ToString(), Small);
            if (one.Note.Length > 0) GUILayout.Label("<color=#e0b050>" + Safe(one.Note) + "</color>", Small);

            if (one.Links.Count > 0)
            {
                var names = new GUIContent[one.Links.Count];
                for (int n = 0; n < names.Length; n++) names[n] = new GUIContent(one.Links[n][0], "Opens " + one.Links[n][1] + " in your web browser.");
                int clicked = GUILayout.SelectionGrid(-1, names, Mathf.Min(names.Length, 4), Link);
                if (clicked >= 0 && clicked < one.Links.Count) Application.OpenURL(one.Links[clicked][1]);
            }

            if (one.Needs.Count > 0)
            {
                var needs = new StringBuilder("Needs: ");
                for (int n = 0; n < one.Needs.Count; n++)
                {
                    Need need = one.Needs[n];
                    if (n > 0) needs.Append(", ");
                    if (need.Met != null) needs.Append(Safe(need.Met.Name)).Append(need.Met.Version.Length > 0 ? " " + Safe(need.Met.Version) : "");
                    else if (need.Game) needs.Append(Safe(need.Name.Replace("-DLC", "")).Replace("MakingHistory", "Making History").Replace("BreakingGround", "Breaking Ground")).Append(" (part of the game)");
                    else needs.Append("<color=#ff8a70>").Append(Safe(need.Name.Replace("|", " or "))).Append(", which is not installed</color>");
                    if (need.Version.Length > 0 && need.Met != null) needs.Append(" (asks for ").Append(Safe(need.Version)).Append(")");
                }
                GUILayout.Label(needs.ToString(), Small);
            }
            if (one.NeededBy.Count > 0)
            {
                var by = new List<string>();
                foreach (Listed other in one.NeededBy) by.Add(Safe(other.Name));
                GUILayout.Label("Needed by: " + string.Join(", ", by.ToArray()), Small);
            }
            if (one.KspMin.Length > 0 || one.KspMax.Length > 0)
            {
                // (a version of the game given as two numbers is any of its kind: "1.12" is 1.12.x)
                string most = one.KspMax.Split('.').Length == 2 ? one.KspMax + ".x" : one.KspMax, least = one.KspMin;
                string range = least == one.KspMax || least.Length == 0 ? most : one.KspMax.Length == 0 ? least + " or later" : least + " to " + most;
                bool outside = one.OutOfRange.Length > 0;
                GUILayout.Label((outside ? "<color=#e0b050>" : "") + "Made for KSP " + Safe(range) + " (this game is " + Listing.GameVersion + ")" + (outside ? "</color>" : ""), Small);
            }
            string how = one.ByCkan ? (one.AsDependency ? "Installed by CKAN, because another mod needed it." : "Installed by CKAN.") : Listing.UsesCkan ? "Not installed by CKAN." : "";
            string where = one.Folders.Count > 0 && (one.Folders.Count > 1 || one.Folders[0].Length > 0) ? "In GameData/" + Safe(string.Join(", GameData/", one.Folders.ToArray())) + ". " : "";
            string libraries = one.Libraries.Count > 0 ? "Libraries: " + Safe(string.Join(", ", one.Libraries.ToArray())) + "." : "";
            if (how.Length + where.Length + libraries.Length > 0) GUILayout.Label("<color=#a8a8a8>" + where + libraries + (how.Length > 0 ? " " + how : "") + "</color>", Small);

            // Its tags, each a button that shows every mod with it.
            if (one.Tags.Count > 0)
            {
                var tagged = new GUIContent[one.Tags.Count];
                for (int n = 0; n < tagged.Length; n++)
                {
                    string tag = one.Tags[n], means = Listing.TagMeans(tag);
                    int with = 0;
                    foreach (Listed other in Listing.All) if (other.Tags.Contains(tag)) with++;
                    tagged[n] = new GUIContent(Listing.TagName(tag) + " (" + with + ")", "Shows the mods with CKAN's tag " + tag + (means.Length > 0 ? ": " + means : "") + ".");
                }
                int clicked = GUILayout.SelectionGrid(-1, tagged, Mathf.Min(tagged.Length, 4), Link);
                if (clicked >= 0 && clicked < one.Tags.Count) { searchTyped = "#" + one.Tags[clicked]; filterWanted = 0; Go(null); }
            }

            // What was learnt online, if the player allows looking.
            if (one.LatestAt != default(DateTime))
            {
                string newest = one.Behind ? "<color=#86d086>A newer version is out: " + Safe(one.Latest) + "</color>"
                    // (since 0.13.0: the pre-release itself, put in by Keystone or by hand)
                    : one.Pre.Length > 0 && Listing.Newer(Online.Core(one.Pre), one.Version) == 0 ? "<color=#e0b050>This is a pre-release</color>, for testing" + (one.Latest.Length > 0 ? " (the newest full release is " + Safe(one.Latest) + ")" : "")
                    : (one.PreNewer ? "This is the newest full release" : "This is the newest version") + (one.Latest.Length > 0 && one.Latest != one.Version ? " (" + Safe(one.Latest) + " online)" : "");
                GUILayout.BeginHorizontal();
                GUILayout.Label(newest + "  <color=#9a9a9a>(" + Safe(one.LatestFrom) + ", " + Ago(one.LatestAt) + ")</color>", Small);
                if (one.LatestPage.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && GUILayout.Button(new GUIContent("Details", "What is new in it, in full, on its GitHub page: opens " + one.LatestPage + " in your web browser."), Link, GUILayout.Width(70f)))
                    Application.OpenURL(one.LatestPage);
                GUILayout.EndHorizontal();
                // (since 0.13.0: what is new in it in a few words, as its makers put it for Keystone, and no more: the rest is
                // behind Details. Until then the first nine hundred characters of its notes stood here.)
                if (one.Behind && one.LatestWhat.Length > 0) GUILayout.Label("New: " + Safe(one.LatestWhat), Small);
                // (and the button that brings it up to that version: Updater)
                string updatingPre = Updater.Said(one);
                if (one.Behind)
                {
                    string updating = Updater.Said(one);
                    updatingPre = "";
                    if (Updater.CanUpdate(one, out string cannot))
                    {
                        GUILayout.BeginHorizontal();
                        GUI.enabled = !Updater.Busy;
                        string size = one.LatestZipBytes > 0 ? " (" + (one.LatestZipBytes >= 1048576 ? (one.LatestZipBytes / 1048576.0).ToString("F1") + " MB" : (one.LatestZipBytes / 1024.0).ToString("F0") + " KB") + ")" : "";
                        if (GUILayout.Button(new GUIContent("Update to " + Safe(one.Latest), "Fetches its newest release" + size + " from its GitHub page, checks that it holds only " + Safe(one.Name) + "'s own folders, and puts it in their place (on Windows, when you close the game). The old version is kept in Keystone/Replaced, beside GameData. Used from the next start."), GUILayout.Width(150f)))
                            Updater.Begin(this, one);
                        GUI.enabled = true;
                        if (updating.Length > 0) GUILayout.Label(Safe(updating), Small);
                        GUILayout.EndHorizontal();
                    }
                    else if (cannot.Length > 0) GUILayout.Label("<color=#9a9a9a>" + Safe(cannot) + "</color>", Small);
                    else if (updating.Length > 0) GUILayout.Label(Safe(updating), Small);
                }
                // (since 0.13.0: a newer release its makers marked a prerelease. Offered here only, and put in only after the
                // player has been told it is one: the owner, "if someone does want to update, it notifies them that it's
                // pre-release and there may be bugs")
                if (one.PreNewer)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("<color=#e0b050>Pre-release " + Safe(one.Pre) + "</color>" + (one.PreWhat.Length > 0 ? ": " + Safe(one.PreWhat) : ""), Small);
                    if (one.PrePage.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && GUILayout.Button(new GUIContent("Details", "What is in the pre-release, in full, on its GitHub page: opens " + one.PrePage + " in your web browser."), Link, GUILayout.Width(70f)))
                        Application.OpenURL(one.PrePage);
                    GUILayout.EndHorizontal();
                    if (Updater.CanUpdatePre(one, out string cannotPre))
                    {
                        string size = one.PreZipBytes > 0 ? " (" + (one.PreZipBytes >= 1048576 ? (one.PreZipBytes / 1048576.0).ToString("F1") + " MB" : (one.PreZipBytes / 1024.0).ToString("F0") + " KB") + ")" : "";
                        if (!preAsked.Contains(one.Id))
                        {
                            GUILayout.BeginHorizontal();
                            GUI.enabled = !Updater.Busy;
                            if (GUILayout.Button(new GUIContent("Try the pre-release", "A test version" + size + ", before its release: you are asked first."), GUILayout.Width(180f)))
                                preAsked.Add(one.Id);
                            GUI.enabled = true;
                            if (updatingPre.Length > 0) GUILayout.Label(Safe(updatingPre), Small);
                            GUILayout.EndHorizontal();
                        }
                        else
                        {
                            GUILayout.Label("<color=#e0b050>" + Safe(one.Pre) + " is a pre-release: a test version, and it may have bugs.</color> The version you have now is kept in Keystone/Replaced, beside GameData, to go back to. Used from the next start.", Small);
                            GUILayout.BeginHorizontal();
                            GUI.enabled = !Updater.Busy;
                            if (GUILayout.Button(new GUIContent("Update to the pre-release", "Fetches " + Safe(one.Pre) + size + " from its GitHub page, checks that it holds only " + Safe(one.Name) + "'s own folders, and puts it in their place (on Windows, when you close the game)."), GUILayout.Width(180f)))
                            {
                                preAsked.Remove(one.Id);
                                Updater.Begin(this, one, true);
                            }
                            GUI.enabled = true;
                            if (GUILayout.Button("Cancel", GUILayout.Width(70f))) preAsked.Remove(one.Id);
                            GUILayout.EndHorizontal();
                        }
                    }
                    else if (cannotPre.Length > 0) GUILayout.Label("<color=#9a9a9a>" + Safe(cannotPre) + "</color>", Small);
                    else if (updatingPre.Length > 0) GUILayout.Label(Safe(updatingPre), Small);
                }
            }
            else if (one.Remote.Length > 0 || one.GitHub.Length > 0)
                GUILayout.Label("<color=#9a9a9a>" + (Online.Allowed ? "Not looked for online yet." : "Whether a newer version is out can be looked for online: the switch is at the foot of the list.") + "</color>", Small);
        }

#if DEV
        static long ownUpdate, ownFilm, ownDraw;
        static int ownDraws, ownFrom = -1;
        static float ownSince;

        /// <summary>
        /// For the development build: Keystone's own time on the game's thread since this was last asked (its Update, the film's
        /// work once a frame, the window's drawing), as a frame's worth on average, and how many times a frame the window's
        /// drawing was called. (Its share of the game's interface beyond that, Unity's own work for each component that draws,
        /// is not in it: since 0.9.0 there is none while the window is shut, the component that draws being switched off.)
        /// </summary>
        public static string Own()
        {
            int frames = ownFrom < 0 ? 0 : Time.frameCount - ownFrom;
            double tick = 1e6 / System.Diagnostics.Stopwatch.Frequency;
            string said = frames <= 0 ? "begun" :
                frames + " frames in " + (Time.realtimeSinceStartup - ownSince).ToString("F1") + " s: update " + (ownUpdate * tick / frames).ToString("F1") + " µs a frame, the film " + (ownFilm * tick / frames).ToString("F1") +
                " µs, the window's drawing " + (ownDraw * tick / frames).ToString("F1") + " µs (" + ((float)ownDraws / frames).ToString("F1") + " calls a frame); window " + (Instance != null && Instance.open ? "open" : "shut");
            ownUpdate = ownFilm = ownDraw = 0; ownDraws = 0; ownFrom = Time.frameCount; ownSince = Time.realtimeSinceStartup;
            return said;
        }

        static int tracing;
        static readonly System.Text.StringBuilder traced = new System.Text.StringBuilder();
        static void Trace(string line) { traced.Append(Time.frameCount).Append(' ').Append(line).Append('\n'); tracing--; }

        /// <summary>For the development build: write down the next so many events of the window's drawing (a number), with
        /// what was asked and given for its height and whether the cameras are held; or say what was written down ("read").</summary>
        public static string Events(string what)
        {
            if (int.TryParse(what, out int n)) { traced.Length = 0; tracing = n; return "writing down " + n; }
            return traced.Length == 0 ? "nothing written down" : traced.ToString();
        }

        void LateUpdate()
        {
            if (tracing <= 0) return;
            float wheel = GameSettings.AXIS_MOUSEWHEEL.GetAxis();
            if (wheel != 0f || Input.GetMouseButton(0))
                Trace("frame: wheel " + wheel.ToString("F2") + (Input.GetMouseButton(0) ? " button down" : "") + (InputLockManager.IsLocked(ControlTypes.CAMERACONTROLS) ? " locked" : " free")
                      + (FlightCamera.fetch != null ? " camera at " + FlightCamera.fetch.Distance.ToString("F1") : "") + " window " + Instance.window.x.ToString("F0") + "," + Instance.window.y.ToString("F0")
                      + " pointer " + Input.mousePosition.x.ToString("F0") + "," + (Screen.height - Input.mousePosition.y).ToString("F0"));
        }

        /// <summary>For the development build: open or close the window, and say what there is in it.</summary>
        /// <summary>(Development build: the window's page: "keys", "costs", or anything else the list of mods.)</summary>
        public static string Goto(string page)
        {
            if (Instance == null) return "not running";
            Instance.Go(page == "keys" ? KeysPage : page == "costs" ? CostsPage : page == "updates" ? UpdatesPage : null);
            return "going to " + (page == "keys" || page == "costs" || page == "updates" ? page : "the list");
        }

        /// <summary>(Development build: the window made so wide and its list so tall, "520 380", as the grip would, and kept; nothing: what it is.)</summary>
        public static string Size(string v)
        {
            if (Instance == null) return "not running";
            string[] w = (v ?? "").Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length >= 1) Width = Mathf.Clamp(float.Parse(w[0], System.Globalization.CultureInfo.InvariantCulture), Narrowest, Widest);
            if (w.Length >= 2) Instance.tall = Mathf.Max(0f, float.Parse(w[1], System.Globalization.CultureInfo.InvariantCulture));
            if (w.Length >= 1) Instance.Keep();
            return "window at " + Instance.window.x.ToString("F0") + ", " + Instance.window.y.ToString("F0") + ", " + Width.ToString("F0") + " wide, its list " + (Instance.tall > 0f ? Instance.tall.ToString("F0") + " tall" : "as the screen suits");
        }

        public static string Show()
        {
            if (Instance == null) return "not running";
            Instance.Open = !Instance.open;
            string text = (Instance.open ? "open" : "closed") + ", button " + (Instance.button != null ? "on the toolbar" : "not made yet") + ", mods:";
            foreach (Mod mod in Kit.Mods) text += " " + mod.Name + " (" + mod.Settings.Count + " settings)";
            return text;
        }

        /// <summary>(Development build: the pages in their Simple view ("simple") or their Advanced one ("advanced"), as the switch at a page's head; nothing: which.)</summary>
        public static string View(string v)
        {
            if (v == "simple" || v == "advanced") Kit.AdvancedShown.Value = v == "advanced";
            return Kit.AdvancedShown.Value ? "advanced" : "simple";
        }

        /// <summary>For the development build: turn to the next page (from the list, the first mod's).</summary>
        public static string Next()
        {
            if (Instance == null || Kit.Mods.Count == 0) return "not running";
            List<Listed> order = Instance.Showing();
            if (order.Count == 0) return "nothing listed";
            int at = Instance.shown == null ? -1 : order.IndexOf(Instance.shown);
            Instance.Go(order[(at + 1) % order.Count]);
            Instance.Open = true;
            return order[(at + 1) % order.Count].Name;
        }

        /// <summary>For the development build: open a mod's page by its name (nothing, or "list": the list).</summary>
        public static string Page(string name)
        {
            if (Instance == null) return "not running";
            Instance.Open = true;
            if (string.IsNullOrEmpty(name) || name == "list") { Instance.Go(null); return "the list"; }
            if (name == "costs") { Instance.Go(CostsPage); return "what each mod costs"; }
            if (name == "updates") { Instance.Go(UpdatesPage); return "the page of updates"; }
            foreach (Listed one in Listing.All)
                if (string.Equals(one.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(one.Id, name, StringComparison.OrdinalIgnoreCase)) { Instance.Go(one); return one.Name; }
            return "no mod named " + name;
        }

        /// <summary>For the development build: scroll what is shown (the list, or a page) as its bar would: to its foot ("end"), so many
        /// units down (a number), or back to its top (anything else). For films of the window.</summary>
        public static string Scroll(string where)
        {
            if (Instance == null) return "not running";
            float down = where == "end" ? 100000f : float.TryParse(where, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float by) ? by : 0f;
            if (Instance.shown == null) Instance.listScroll = new Vector2(0f, down);
            else Instance.pageScroll = new Vector2(0f, down);
            return (Instance.shown == null ? "the list " : "the page ") + (where == "end" ? "at its foot" : "at " + down);
        }

        /// <summary>For the development build: flick a mod's switch, as the switch beside it in the list does. Says what it is now.</summary>
        public static string Flip(string name)
        {
            Mod mod = Kit.Find(name);
            Toggle on = mod?.Switch;
            if (on == null) return "no switch for " + name;
            on.Value = !on.Value;
            return name + " is " + (on.Value ? "on" : "off");
        }

        /// <summary>For the development build: the list's filter (all, settings, newer) and search, whether it is by tag ("tag" or
        /// "plain"), and a heading to shut or open ("filter|search|tag|graphics"). Says how each stands.</summary>
        public static string Filter(string what)
        {
            if (Instance == null) return "not running";
            string[] parts = (what ?? "").Split('|');
            Instance.filterWanted = parts[0] == "settings" ? 1 : parts[0] == "newer" ? 2 : 0;
            Instance.searchTyped = parts.Length > 1 ? parts[1] : "";
            if (parts.Length > 2 && parts[2].Length > 0) { Instance.byTagWanted = parts[2] == "tag"; Instance.Keep(); }
            if (parts.Length > 3 && parts[3].Length > 0) Instance.foldWanted = parts[3];
            return "filter " + Instance.filterWanted + ", search '" + Instance.searchTyped + "', " + (Instance.byTagWanted ? "by tag" : "plain") + (Listing.HasTags ? "" : " (no tags to show it by)")
                + ", shut: " + string.Join(", ", new List<string>(Instance.folded).ToArray()) + (Instance.foldWanted != null ? "; clicked: " + Instance.foldWanted : "");
        }

        /// <summary>For the development build: leave mods out of the list by name ("a|b|c"; nothing: every one listed again), for a picture
        /// of the window that is to show only some of what is installed. Says who is listed.</summary>
        public static string Unlist(string names)
        {
            Listing.Unlisted.Clear();
            foreach (string name in (names ?? "").Split('|')) if (name.Trim().Length > 0) Listing.Unlisted.Add(name.Trim());
            Listing.Again();
            var listed = new List<string>();
            foreach (Listed one in Listing.All) listed.Add(one.Name);
            return string.Join(", ", listed.ToArray());
        }

        /// <summary>For the development build: where the window is (its left and top, in the game's interface units).</summary>
        public static string Place(string where)
        {
            if (Instance == null) return "not running";
            string[] parts = (where ?? "").Split(' ');
            if (parts.Length == 2 && float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)
                && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y)) { Instance.window.x = x; Instance.window.y = y; }
            return "at " + Instance.window.x + " " + Instance.window.y;
        }

        /// <summary>For the development build: the size of the game's interface (as its settings set it, 0.8 to 2), for this run only; says
        /// what it was. With the word "bare" after the number the game's toolbar is put away as well (at twice the size it stands
        /// over the edge of the crew's portraits); without it the toolbar is shown again.</summary>
        public static string Scale(string value)
        {
            float was = GameSettings.UI_SCALE;
            string[] parts = (value ?? "").Trim().Split(' ');
            if (float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float now))
            {
                GameSettings.UI_SCALE = now;
                try { KSP.UI.UIMasterController.Instance.SetScale(now); KSP.UI.UIMasterController.Instance.SetAppScale(GameSettings.UI_SCALE_APPS * now); } catch (Exception) { }
                try
                {
                    var bar = KSP.UI.Screens.ApplicationLauncher.Instance;
                    if (bar != null) { if (parts.Length > 1 && parts[1] == "bare") bar.Hide(); else bar.Show(); }
                }
                catch (Exception) { }
            }
            return "was " + was.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", now " + GameSettings.UI_SCALE.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>For the development build: every mod listed, as text.</summary>
        public static string Describe()
        {
            var s = new StringBuilder(Listing.Game + "\n");
            foreach (Listed one in Listing.All)
            {
                s.Append(one.Name).Append(" [").Append(one.Id).Append("] ").Append(one.Version);
                if (one.ModName != null) s.Append(" (Keystone's: ").Append(Second(one, one.Mod, one.Mod?.Switch)).Append(")");
                if (one.Base) s.Append(" (Keystone)");
                if (one.Library) s.Append(" library");
                if (one.ByCkan) s.Append(one.AsDependency ? " ckan-dependency" : " ckan");
                if (one.Tags.Count > 0) s.Append(" tags: ").Append(string.Join(",", one.Tags.ToArray()));
                if (one.Note.Length > 0) s.Append(" note: ").Append(one.Note);
                if (one.Author.Length > 0) s.Append(" by ").Append(one.Author);
                s.Append(" folders: ").Append(string.Join(",", one.Folders.ToArray())).Append(" libs: ").Append(string.Join(",", one.Libraries.ToArray()));
                if (one.Needs.Count > 0)
                {
                    s.Append(" needs:");
                    foreach (Need n in one.Needs) s.Append(" ").Append(n.Name).Append(n.Met != null ? "=" + n.Met.Name : n.Game ? "=game" : "=MISSING");
                }
                if (one.NeededBy.Count > 0) { s.Append(" neededby:"); foreach (Listed b in one.NeededBy) s.Append(" ").Append(b.Name); }
                if (one.KspMin.Length + one.KspMax.Length > 0) s.Append(" ksp ").Append(one.KspMin).Append("..").Append(one.KspMax);
                if (one.OutOfRange.Length > 0) s.Append(" OUT: ").Append(one.OutOfRange);
                if (one.Remote.Length > 0) s.Append(" remote: ").Append(one.Remote);
                if (one.GitHub.Length > 0) s.Append(" github: ").Append(one.GitHub);
                if (one.Links.Count > 0) { s.Append(" links:"); foreach (string[] l in one.Links) s.Append(" ").Append(l[0]); }
                if (one.LatestAt != default(DateTime)) s.Append(" latest: ").Append(one.Latest).Append(" from ").Append(one.LatestFrom).Append(one.Behind ? " BEHIND" : "");
                s.Append("\n");
            }
            return s.ToString();
        }

        /// <summary>For the development build: the window's measures (in the game's interface units).</summary>
        public static string Sizes()
        {
            if (Instance == null) return "not running";
            Host h = Instance;
            return "scale " + UiScale + ", screen " + Screen.width / UiScale + " x " + Screen.height / UiScale + ", window " + h.window + ", drawn high " + h.drawnHigh + ", room " + h.room + ", chrome " + h.chrome
                   + ", part shown " + h.partShown + ", list high " + h.listHigh + " (scrolls " + h.listScrolls + "), page high " + h.pageHigh + " (scrolls " + h.pageScrolls + ")";
        }

        /// <summary>For the development build: make the list again (after a reload).</summary>
        public static string Relist()
        {
            Listing.Again();
            return Listing.All.Count + " mods";
        }

        /// <summary>For the development build: switch measuring on or off ("on", "off"), as the switch on the costs page does (the window must be open for it to begin).</summary>
        public static string Measure(string on)
        {
            if (Instance == null) return "not running";
            if (Meter.Best == null) return "no meter: " + Meter.WhyNot;
            Instance.measure = on == "on" ? 1 : -1;
            return "asked to " + (on == "on" ? "begin" : "end") + " (window " + (Instance.open ? "open" : "closed") + ")";
        }

        /// <summary>For the development build: what the meter says, as text.</summary>
        public static string CostsText()
        {
            IMeter meter = Meter.Best;
            if (meter == null) return "no meter: " + Meter.WhyNot;
            var c = System.Globalization.CultureInfo.InvariantCulture;
            var s = new StringBuilder((meter.Running ? "running" : "not running") + "; frame " + meter.Frame.ToString("F2", c) + " ms; itself " + meter.Itself.ToString("F3", c) + " ms; " + meter.Report + "\n");
            foreach (Cost cost in meter.Costs)
                s.Append(cost.Who != null ? cost.Who.Name : "(no mod)").Append(": ").Append(cost.Ms.ToString("F3", c)).Append(" ms, worst ").Append(cost.Worst.ToString("F2", c))
                 .Append(", calls ").Append(cost.Calls.ToString("F1", c)).Append(cost.Elsewhere > 0 ? ", elsewhere " + cost.Elsewhere.ToString("F1", c) : "").Append(cost.Bytes >= 0 ? ", bytes " + cost.Bytes.ToString("F0", c) : "").Append("\n");
            foreach (Meter.Load load in Meter.Loaded)
                s.Append("loaded ").Append(load.Who.Name).Append(": ").Append(load.Pictures).Append(" pictures ").Append(Meter.Size(load.PictureBytes)).Append(", ").Append(load.Models).Append(" models ").Append(Meter.Size(load.ModelBytes))
                 .Append(", ").Append(load.Sounds).Append(" sounds ").Append(Meter.Size(load.SoundBytes)).Append("\n");
            return s.ToString();
        }
#endif

        // ---- things a page can be drawn with

        /// <summary>A patch of a colour, in the flow of the window.</summary>
        public static void Swatch(Color colour, float width, float height)
        {
            if (white == null)
            {
                white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                white.SetPixel(0, 0, Color.white);
                white.Apply();
            }
            Rect where = GUILayoutUtility.GetRect(width, height, GUILayout.Width(width), GUILayout.Height(height));
            where.y += 3f;
            Color was = GUI.color;
            GUI.color = new Color(colour.r, colour.g, colour.b, 1f);
            GUI.DrawTexture(where, white);
            GUI.color = was;
        }

        /// <summary>A patch of a colour that can be clicked, in the flow of the window. True in the frame it is clicked.</summary>
        public static bool Pick(Color colour, float width, float height)
        {
            if (white == null)
            {
                white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                white.SetPixel(0, 0, Color.white);
                white.Apply();
            }
            Rect where = GUILayoutUtility.GetRect(width, height, GUILayout.Width(width), GUILayout.Height(height));
            where.y += 2f;
            Color was = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(where, white);
            GUI.color = new Color(colour.r, colour.g, colour.b, 1f);
            GUI.DrawTexture(new Rect(where.x + 1f, where.y + 1f, where.width - 2f, where.height - 2f), white);
            GUI.color = was;
            return GUI.Button(where, GUIContent.none, GUIStyle.none);
        }

        static GUIStyle box;
        static Texture2D shades, hues;
        static float shadesOf = -1f, hueKept;
        const int Fine = 64;
        const float ShadesWide = 236f, ShadesHigh = 112f, HuesHigh = 14f;

        /// <summary>
        /// A box to type in, in the flow of the window. Give it a name of its own that begins with TypedName, and
        /// what should be in it; it gives back what is in it now. `entered` is true in the frame the player has
        /// done with it (Return, or a click somewhere else), and `mine` while it has the keyboard.
        /// </summary>
        public static string Typed(string name, string text, float width, out bool entered, out bool mine)
        {
            if (box == null) box = new GUIStyle(GUI.skin.textField) { alignment = TextAnchor.MiddleRight, wordWrap = false };
            Event e = Event.current;
            bool had = GUI.GetNameOfFocusedControl() == name;
            bool done = had && e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.keyCode == KeyCode.Escape || e.character == '\n');
            if (done) e.Use();
            GUI.SetNextControlName(name);
            string now = GUILayout.TextField(text ?? "", 16, box, GUILayout.Width(width));
            if (had && e.type == EventType.MouseDown && !GUILayoutUtility.GetLastRect().Contains(e.mousePosition)) done = true;
            if (done) GUIUtility.keyboardControl = 0;
            mine = !done && GUI.GetNameOfFocusedControl() == name;
            entered = done;
            return now;
        }

        /// <summary>
        /// A colour chosen by eye: a field of every shade of one hue, from grey at the left to the full colour at
        /// the right and from black at the foot to light at the top, with all the hues in a bar under it. Click
        /// or drag in either. (With a name, as for Typed, there is also a box to type the colour into, as the six
        /// letters and figures a web page would give it.) Gives back the colour as changed.
        /// </summary>
        public static Color Mixer(Color colour, string name = null)
        {
            if (white == null)
            {
                white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                white.SetPixel(0, 0, Color.white);
                white.Apply();
            }
            Color.RGBToHSV(colour, out float hue, out float strength, out float light);
            // (a grey, or black, has no hue of its own: the field stays on the hue it was on)
            if (strength < 0.004f || light < 0.004f) hue = hueKept;
            else hueKept = hue;
            if (hues == null)
            {
                hues = new Texture2D(Fine * 4, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int x = 0; x < Fine * 4; x++) hues.SetPixel(x, 0, Color.HSVToRGB(x / (Fine * 4f - 1f), 1f, 1f));
                hues.Apply();
            }
            if (shades == null) shades = new Texture2D(Fine, Fine, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            if (Mathf.Abs(shadesOf - hue) > 0.0005f)
            {
                var pixels = new Color[Fine * Fine];
                for (int y = 0; y < Fine; y++)
                    for (int x = 0; x < Fine; x++) pixels[y * Fine + x] = Color.HSVToRGB(hue, x / (Fine - 1f), y / (Fine - 1f));
                shades.SetPixels(pixels);
                shades.Apply();
                shadesOf = hue;
            }

            float h = hue, s = strength, v = light;
            GUILayout.BeginHorizontal();
            GUILayout.Space(18f);
            GUILayout.BeginVertical(GUILayout.Width(ShadesWide));
            Rect field = GUILayoutUtility.GetRect(ShadesWide, ShadesHigh, GUILayout.Width(ShadesWide), GUILayout.Height(ShadesHigh));
            GUILayout.Space(4f);
            Rect bar = GUILayoutUtility.GetRect(ShadesWide, HuesHigh, GUILayout.Width(ShadesWide), GUILayout.Height(HuesHigh));
            GUILayout.EndVertical();
            GUILayout.Space(10f);
            GUILayout.BeginVertical();
            Swatch(colour, 64f, 40f);
            GUILayout.Space(6f);
            string letters = ColorUtility.ToHtmlStringRGB(colour);
            Color asked = colour;
            bool typedIt = false;
            if (name != null)
            {
                string text = Typed(name, typedHex != null && typedFor == name ? typedHex : letters, 64f, out bool entered, out bool mine);
                if (mine) { typedHex = text; typedFor = name; }
                if (typedFor == name && typedHex != null && (entered || !mine))
                {
                    typedIt = ColorUtility.TryParseHtmlString("#" + typedHex.Trim().TrimStart('#'), out asked);
                    typedHex = null; typedFor = null;
                }
            }
            else GUILayout.Label("#" + letters, Small);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);

            if (Event.current.type == EventType.Repaint)
            {
                GUI.DrawTexture(field, shades);
                GUI.DrawTexture(bar, hues);
                Ring(new Vector2(field.x + strength * field.width, field.yMax - light * field.height));
                Ring(new Vector2(bar.x + hue * bar.width, bar.center.y));
            }
            Vector2 at;
            if (Held(field, 0x4b53, out at)) { s = Mathf.Clamp01((at.x - field.x) / field.width); v = Mathf.Clamp01((field.yMax - at.y) / field.height); }
            if (Held(bar, 0x4b54, out at)) { h = Mathf.Clamp01((at.x - bar.x) / bar.width); hueKept = h; }
            if (typedIt) { asked.a = colour.a; return asked; }
            if (h == hue && s == strength && v == light) return colour;
            Color mixed = Color.HSVToRGB(h, s, v);
            mixed.a = colour.a;
            return mixed;
        }

        static string typedHex, typedFor;

        /// <summary>Whether the pointer is held down on a place in the window that it was pressed on, and where it is now. (For things that are dragged on.)</summary>
        static bool Held(Rect where, int hint, out Vector2 at)
        {
            int id = GUIUtility.GetControlID(hint, FocusType.Passive, where);
            Event e = Event.current;
            at = e.mousePosition;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (e.button != 0 || !where.Contains(e.mousePosition)) return false;
                    GUIUtility.hotControl = id;
                    GUIUtility.keyboardControl = 0;
                    e.Use();
                    return true;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != id) return false;
                    e.Use();
                    return true;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
                    return false;
            }
            return false;
        }

        /// <summary>A small mark round a place: dark outside, light inside, so that it shows on any colour.</summary>
        static void Ring(Vector2 at)
        {
            Color was = GUI.color;
            for (int pass = 0; pass < 2; pass++)
            {
                float half = pass == 0 ? 5f : 4f;
                GUI.color = pass == 0 ? new Color(0f, 0f, 0f, 0.85f) : Color.white;
                GUI.DrawTexture(new Rect(at.x - half, at.y - half, 2f * half, 1f), white);
                GUI.DrawTexture(new Rect(at.x - half, at.y + half - 1f, 2f * half, 1f), white);
                GUI.DrawTexture(new Rect(at.x - half, at.y - half, 1f, 2f * half), white);
                GUI.DrawTexture(new Rect(at.x + half - 1f, at.y - half, 1f, 2f * half), white);
            }
            GUI.color = was;
        }

        /// <summary>One labelled slider, in the flow of the window.</summary>
        public static float Row(string label, float value, float least, float most, string shown = null)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Space(18f);
            GUILayout.Label(label, GUILayout.Width(LabelWidth - 18f));
            float now = GUILayout.HorizontalSlider(value, least, most, GUILayout.ExpandWidth(true));
            GUILayout.Label(shown ?? now.ToString("F2"), Number, GUILayout.Width(NumberWidth));
            GUILayout.EndHorizontal();
            return now;
        }

        /// <summary>
        /// The toolbar button's picture: a keystone in its arch, the wedge at the top that holds the rest in place, white and
        /// standing a little proud of the grey stones round it, on two piers (the owner, 2026-10-13: "change the icon of
        /// keystone in ksp": it was a grey wedge alone, which read as a bucket). Drawn smooth: four by four looks a pixel.
        /// </summary>
        static Texture2D Icon()
        {
            // (Drawn four times as fine as the button's own 38 pixels, and smoothed: the game scales its buttons with its
            // interface, and a 38-pixel picture went blocky (the owner: "the icon doesnt need to be pixelated").)
            const int size = 128;
            const float unit = 38f / size;
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int key = 0, stone = 0;
                    for (int sy = 0; sy < 4; sy++)
                        for (int sx = 0; sx < 4; sx++)
                        {
                            int part = IconPart((x + (sx + 0.5f) / 4f) * unit, (y + (sy + 0.5f) / 4f) * unit);
                            if (part == 2) key++; else if (part == 1) stone++;
                        }
                    int cover = key + stone;
                    if (cover == 0) { pixels[y * size + x] = new Color32(0, 0, 0, 0); continue; }
                    float k = key / (float)cover;
                    pixels[y * size + x] = new Color32((byte)(168 + 84 * k), (byte)(178 + 74 * k), (byte)(190 + 62 * k), (byte)(255 * cover / 16));
                }
            picture.SetPixels32(pixels);
            picture.Apply(true);
            return picture;
        }

#if DEV
        /// <summary>(Development build: the toolbar's icon written to a file, as the game draws it.)</summary>
        public static string SaveIcon(string path)
        {
            Texture2D t = Icon();
            System.IO.File.WriteAllBytes(path, t.EncodeToPNG());
            Destroy(t);
            return "written: " + path;
        }
#endif

        /// <summary>What a point of the icon is (pixels, y up): 2 the keystone, 1 another stone or a pier, 0 nothing.</summary>
        static int IconPart(float x, float y)
        {
            const float middle = 19f, spring = 11f, inner = 8f, outer = 16f, keyHalf = 18f, proud = 3f, gap = 0.6f;
            const int perSide = 3;
            float dx = x - middle, dy = y - spring;
            if (dy < 0f) return y >= 1f && Mathf.Abs(dx) >= inner && Mathf.Abs(dx) <= outer ? 1 : 0;          // (the piers)
            float r = Mathf.Sqrt(dx * dx + dy * dy), off = Mathf.Abs(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg - 90f);
            if (off <= keyHalf && r >= inner - 0.6f && dy <= outer + proud)
                return (keyHalf - off) * Mathf.Deg2Rad * r < gap ? 0 : 2;                                       // (the keystone, its flat top proud of the arch)
            if (r < inner || r > outer) return 0;
            float k = (off - keyHalf) / (90f - keyHalf) * perSide, frac = k - Mathf.Floor(k);
            return Mathf.Min(frac, 1f - frac) * (90f - keyHalf) / perSide * Mathf.Deg2Rad * r < gap ? 0 : 1;   // (the other stones, a gap between each)
        }
    }
}

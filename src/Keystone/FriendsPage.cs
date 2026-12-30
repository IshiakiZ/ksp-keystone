using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Keystone
{
    // (Since 0.16.0: the owner, 2026-12-28, "if any mods would improve our mods, they are listed in Keystone. You can download
    // them from their GitHub if they have it there, or from Ckan, with a button in Keystone". The page of them, reached from the
    // list's second line and from the page of each of Keystone's mods that one of them goes well with.)

    public sealed partial class Host
    {
        /// <summary>(Since 0.16.0.) The page of other people's mods that go well with these (not a mod: a place in the window).</summary>
        static readonly Listed FriendsPage = new Listed { Id = ":friends", Name = "More mods" };

        /// <summary>One of them as the page shows it: how it stands in this game, looked up every few seconds and not in every drawing.</summary>
        sealed class FriendRow
        {
            public Friends.One One;
            public bool Here;
            public string With = "", Against = "";
            public List<string> Minds;
            public List<Friends.Pack> Need;
            public long Bytes;
        }

        readonly List<FriendRow> friendsAll = new List<FriendRow>();
        float friendsAt = -100f;
        int friendsOther;
        bool friendsBusy, friendsCkan;
        string friendAsked = "", friendAskWanted = "", friendsOf = "", friendsOfWhom = "";
        static Texture2D barBack, barFull;

        /// <summary>How each stands here looked up again, if that was some seconds ago (in a laying out only: a row more or fewer between two events of one drawing would not do).</summary>
        void FriendsLooked(bool now = false)
        {
            if (!now && Time.realtimeSinceStartup - friendsAt < 4f) return;
            friendsAt = Time.realtimeSinceStartup;
            friendsAll.Clear();
            friendsOther = 0;
            foreach (Friends.One one in Friends.All)
            {
                List<string> with = Friends.With(one);
                bool here = Friends.Installed(one);
                // (one that goes with none of the mods here is counted and not shown)
                if (with.Count == 0) { if (!here) friendsOther++; continue; }
                var row = new FriendRow { One = one, Here = here, Against = here ? "" : Friends.Against(one), Minds = Friends.Minds(one), Need = Friends.Missing(one) };
                row.With = with.Count == 1 ? with[0] : string.Join(", ", with.GetRange(0, with.Count - 1).ToArray()) + " and " + with[with.Count - 1];
                foreach (Friends.Pack p in row.Need) row.Bytes += p.Bytes;
                friendsAll.Add(row);
            }
            friendsCkan = Listing.UsesCkan && Friends.CkanOpens;
        }

        /// <summary>The button to the page, on the list's second line.</summary>
        void FriendsButton()
        {
            if (GUILayout.Button("More mods", GUILayout.Width(Wide("More mods"))))
                Go(FriendsPage);
        }

        void FriendsShown()
        {
            if (Event.current.type == EventType.Layout)
            {
                bool busy = Friends.Busy;
                FriendsLooked(busy != friendsBusy);
                friendsBusy = busy;
                friendAsked = friendAskWanted;
                Friends.Look(this);
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("All mods", GUILayout.Width(80f))) Go(null);
            GUILayout.Space(6f);
            GUILayout.Label("<b>More mods</b>", Title, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            if (Listing.UsesCkan) GUILayout.Label("<color=#e0b050>You use CKAN, so get these there.</color>", Small);
            GUILayout.Space(4f);

            if (Event.current.type == EventType.Layout) pageScrolls = pageHigh > room + 1f;
            if (pageScrolls) pageScroll = GUILayout.BeginScrollView(pageScroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(room));
            GUILayout.BeginVertical();
            int shownNew = 0, shownHere = 0;
            foreach (FriendRow row in friendsAll) if (!row.Here) { if (shownNew++ > 0) GUILayout.Space(5f); FriendNew(row); }
            foreach (FriendRow row in friendsAll)
                if (row.Here)
                {
                    if (shownHere++ == 0) { if (shownNew > 0) GUILayout.Space(6f); Heading("Installed"); }
                    FriendHere(row);
                }
            if (friendsAll.Count == 0) GUILayout.Label(Said("Nothing for the mods you have."), Small);
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint) pageHigh = GUILayoutUtility.GetLastRect().height;
            if (pageScrolls) GUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint) partShown = GUILayoutUtility.GetLastRect().height;
        }

        void FriendPage(Friends.One one)
        {
            if (GUILayout.Button("Page", GUILayout.Width(Wide("Page")))) Application.OpenURL(one.Page);
        }

        // (names in white, as in the list of every mod, and what is said about them in grey: green is the game's colour for a heading here)
        static string Said(string text) => "<color=#d2d6da>" + Safe(text) + "</color>";

        void FriendNew(FriendRow row)
        {
            Friends.One one = row.One;
            bool can = one.Packs.Count > 0 && row.Against.Length == 0 && row.Need.Count > 0, mine = friendsBusy && Friends.Fetching(one), asked = can && !mine && friendAsked == one.Id;
            GUILayout.BeginHorizontal();
            // (the version and the size kept on one line by spaces that do not break)
            GUILayout.Label(new GUIContent("<b><color=#ffffff>" + Safe(one.Name) + "</color></b>  <size=11><color=#a8b0b8>" + Safe(one.Version) + (can ? "\u00a0·\u00a0" + Updater.Size(row.Bytes).Replace(' ', '\u00a0') : "") + "</color></size>",
                            "By " + one.By), Rich, GUILayout.ExpandWidth(true));
            if (can && !mine)
            {
                GUI.enabled = !friendsBusy && !asked;
                if (GUILayout.Button("Get", GUILayout.Width(Wide("Get")))) friendAskWanted = one.Id;
                GUI.enabled = true;
            }
            if (friendsCkan && row.Against.Length == 0 && GUILayout.Button(new GUIContent("CKAN", "Opens CKAN"), GUILayout.Width(Wide("CKAN")))) Application.OpenURL("ckan://" + one.Id);
            FriendPage(one);
            GUILayout.EndHorizontal();
            GUILayout.Label(Said(one.Adds), Small);
            foreach (string mind in row.Minds) GUILayout.Label("<color=#e0b050>" + Safe(mind) + "</color>", Small);
            if (row.Against.Length > 0) GUILayout.Label("<color=#9a9a9a>" + Safe(row.Against) + "</color>", Small);
            else if (one.Big.Length > 0) GUILayout.Label("<color=#9a9a9a>" + Safe(one.Big) + "</color>", Small);
            if (mine)
            {
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical();
                GUILayout.Label(Said(Friends.Doing), Small);
                Rect bar = GUILayoutUtility.GetRect(40f, 8f, GUILayout.ExpandWidth(true));
                if (Event.current.type == EventType.Repaint)
                {
                    if (barBack == null) barBack = Flat(0.3f, 0.8f);
                    if (barFull == null) { barFull = Flat(0f, 1f); barFull.SetPixel(0, 0, new Color(0.45f, 0.75f, 0.45f, 1f)); barFull.Apply(); }
                    GUI.DrawTexture(bar, barBack);
                    GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(Friends.Share), bar.height), barFull);
                }
                GUILayout.EndVertical();
                if (GUILayout.Button("Stop", GUILayout.Width(Wide("Stop")))) Friends.Stop();
                GUILayout.EndHorizontal();
            }
            else if (asked)
            {
                var words = new StringBuilder("<color=#d2d6da>Downloads from GitHub:");
                foreach (Friends.Pack p in row.Need) words.Append("\n   ").Append(Safe(p.Name)).Append(' ').Append(Safe(p.Version)).Append("  <color=#9a9a9a>").Append(Updater.Size(p.Bytes)).Append("</color>");
                GUILayout.Label(words.Append("</color>").ToString(), Small);
                GUILayout.BeginHorizontal();
                GUI.enabled = !friendsBusy;
                string yes = "Download (" + Updater.Size(row.Bytes) + ")";
                if (GUILayout.Button(yes, GUILayout.Width(Wide(yes)))) { friendAskWanted = ""; Friends.Get(this, one); }
                GUI.enabled = true;
                if (GUILayout.Button("Cancel", GUILayout.Width(Wide("Cancel")))) friendAskWanted = "";
                GUILayout.EndHorizontal();
            }
            else if (Friends.Said(one).Length > 0) GUILayout.Label("<color=#e0b050>" + Safe(Friends.Said(one)) + "</color>", Small);
        }

        void FriendHere(FriendRow row)
        {
            Friends.One one = row.One;
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b><color=#ffffff>" + Safe(one.Name) + "</color></b>", Rich, GUILayout.ExpandWidth(true));
            if (Friends.PutIn(one) && !friendsBusy && GUILayout.Button("Remove", GUILayout.Width(Wide("Remove")))) Friends.TakeOut(this, one);
            FriendPage(one);
            GUILayout.EndHorizontal();
            if (friendsBusy && Friends.Fetching(one)) GUILayout.Label(Said(Friends.Doing), Small);
            else if (Friends.Said(one).Length > 0) GUILayout.Label("<color=#86d086>" + Safe(Friends.Said(one)) + "</color>", Small);
        }

        /// <summary>On the page of one of Keystone's mods: which other people's mods go well with it, and the way to them. Nothing where none does.</summary>
        void FriendsOf(Listed one)
        {
            if (Event.current.type == EventType.Layout && (friendsOfWhom != one.Id || Time.realtimeSinceStartup - friendsAt > 4f))
            {
                friendsOfWhom = one.Id;
                FriendsLooked(true);
                var names = new List<string>();
                foreach (FriendRow row in friendsAll)
                    if (!row.Here && row.Against.Length == 0 && row.One.Goes.Exists(folder => one.Folders.Contains(folder))) names.Add(row.One.Name);
                friendsOf = string.Join(", ", names.ToArray());
            }
            if (friendsOf.Length == 0) return;
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Goes well with</b>  <size=11>" + Safe(friendsOf) + "</size>", Rich, GUILayout.ExpandWidth(true));
            if (GUILayout.Button("See", GUILayout.Width(Wide("See")))) Go(FriendsPage);
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
        }
    }
}

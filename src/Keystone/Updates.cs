using System;
using System.Collections.Generic;
using UnityEngine;

namespace Keystone
{
    // (Since 0.14.0: the owner, 2026-12-18, "add an update page and an update all button to keystone". "Update all" was there
    // from 0.12.0, under the head of the list, but only while some mod could be brought up to date from here: with nothing to
    // do it was nowhere to be seen, and one who had never had a mod behind had never seen it. Now a page of its own, reached
    // from the list's second line whatever there is to do: every mod's newer version with its own button, the pre-releases,
    // what was brought up to date this game, the switch that lets Keystone look and a button to look now, and Update all,
    // always there, greyed where there is nothing for it.)

    public sealed partial class Host
    {
        /// <summary>(Since 0.14.0.) The page of every mod's newer version (not a mod: a place in the window).</summary>
        static readonly Listed UpdatesPage = new Listed { Id = ":updates", Name = "Updates" };

        // (what the page shows, and the count on the button to it: settled in the frame's layout, the same in its every event,
        // as the filters are; a mod brought up to date between two events would make a row fewer than was laid out)
        readonly List<Listed> updNewer = new List<Listed>(), updPre = new List<Listed>(), updDone = new List<Listed>();
        int updCan, updLooked, updAskable, updBehind;

        static GUIStyle updatesButton;
        static GUIStyle UpdatesButtonStyle => updatesButton ?? (updatesButton = new GUIStyle(GUI.skin.button) { richText = true });

        /// <summary>The button to the page of updates, on the list's second line: in green with how many, where a mod has a newer version.</summary>
        void UpdatesButton(IList<Listed> all)
        {
            if (Event.current.type == EventType.Layout)
            {
                updBehind = 0;
                foreach (Listed one in all) if (one.Behind || one.PreNewer) updBehind++;
            }
            string plain = updBehind > 0 ? "Updates (" + updBehind + ")" : "Updates";
            string shown = updBehind > 0 ? "<color=#86d086>" + plain + "</color>" : plain;
            if (GUILayout.Button(new GUIContent(shown, updBehind > 0
                    ? (updBehind == 1 ? "A mod has" : updBehind + " mods have") + " a newer version out: the page of updates, where each can be brought up to it, or all at once."
                    : "The page of updates: whether a newer version of any mod is out, each one's own button to bring it up to it, and Update all."),
                    UpdatesButtonStyle, GUILayout.Width(Wide(plain))))
                Go(UpdatesPage);
        }

        /// <summary>
        /// (Since 0.14.0.) The page of updates: the switch that lets Keystone look online and a button to look now, Update all,
        /// and under them every mod with a newer version (its own button to bring it up to it, or why it cannot be from here), the
        /// pre-releases (put in from each mod's own page only, after the player is told what one is), and what was brought up
        /// to date this game.
        /// </summary>
        void UpdatesShown()
        {
            IList<Listed> all = Listing.All;
            if (Event.current.type == EventType.Layout)
            {
                updNewer.Clear(); updPre.Clear(); updDone.Clear();
                updCan = 0; updLooked = 0; updAskable = 0;
                foreach (Listed one in all)
                {
                    if (one.Remote.Length > 0 || one.GitHub.Length > 0) updAskable++;
                    if (one.LatestAt != default(DateTime)) updLooked++;
                    if (Updater.Done(one)) { updDone.Add(one); continue; }
                    if (one.Behind) updNewer.Add(one);
                    if (one.PreNewer) updPre.Add(one);
                    if (Updater.CanUpdate(one, out string _)) updCan++;
                }
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("All mods", "Back to the list of every mod."), GUILayout.Width(80f))) Go(null);
            GUILayout.Space(6f);
            GUILayout.Label("<b>Updates</b>", Title, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();

            // (whether Keystone may look online at all, the same switch as at the foot of the list, and a look now)
            Toggle allowed = Kit.OnlineSwitch;
            GUILayout.BeginHorizontal();
            bool now = GUILayout.Toggle(allowed.Value, new GUIContent(allowed.Label, allowed.Hint));
            if (now != allowed.Value) allowed.Value = now;
            GUILayout.FlexibleSpace();
            GUI.enabled = allowed.Value && !Online.Looking;
            if (GUILayout.Button(new GUIContent(Online.Looking ? "looking" : "Look now", "Ask now for every mod, not only those not looked at today."), GUILayout.Width(90f)))
                Online.Look(this, true);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (!allowed.Value)
                GUILayout.Label("<color=#9a9a9a>Keystone looks for newer versions only while this is on: it asks each mod's own .version file online and its GitHub page, "
                                + "and nothing else, about once a day.</color>", Small);
            else if (Online.State.Length > 0) GUILayout.Label("<size=11><color=#9a9a9a>" + Safe(Online.State) + "</color></size>", Rich);

            // (Update all, there whatever there is to do: greyed with nothing for it)
            GUILayout.Space(2f);
            GUILayout.BeginHorizontal();
            string label = Updater.AllBusy ? "Updating..." : updCan > 0 ? "Update all (" + updCan + ")" : "Update all";
            GUI.enabled = updCan > 0 && !Updater.Busy;
            if (GUILayout.Button(new GUIContent(label, "Brings every mod with a newer version up to it, one after another, as each one's own button below does: its newest "
                    + "release fetched from its GitHub page, checked to hold only its own folders, and put in" + (Application.platform == RuntimePlatform.WindowsPlayer
                    ? " when you close the game" : "") + ", used from the next start. The old versions are kept in Keystone/Replaced, beside GameData. Never a pre-release."),
                    GUILayout.Width(Wide("Update all (00)"))))
                Updater.BeginAll(this, all);
            GUI.enabled = true;
            string why = Updater.AllBusy ? "" : updCan > 0 ? "" : updNewer.Count > 0 ? "none of these can be brought up to date from here: see each below"
                : updDone.Count > 0 ? "nothing more to bring up to date" : updLooked > 0 ? "every mod looked at is up to date" : "no mod looked at yet";
            if (why.Length > 0) GUILayout.Label("<color=#9a9a9a>" + why + "</color>", Small, GUILayout.ExpandWidth(true));
            else GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            if (Updater.AllSaid.Length > 0) GUILayout.Label(Safe(Updater.AllSaid), Small);
            GUILayout.Space(4f);

            if (Event.current.type == EventType.Layout) pageScrolls = pageHigh > room + 1f;
            if (pageScrolls) pageScroll = GUILayout.BeginScrollView(pageScroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(room));
            GUILayout.BeginVertical();
            if (updNewer.Count > 0)
            {
                Heading("Newer versions (" + updNewer.Count + ")", "Mods with a newer full release out than the one installed. Click a mod's name for its page.");
                foreach (Listed one in updNewer) NewerRow(one);
            }
            if (updPre.Count > 0)
            {
                if (updNewer.Count > 0) GUILayout.Space(6f);
                Heading("Pre-releases (" + updPre.Count + ")", "Test versions their makers put out before a release: they may have bugs. One is put in from its mod's own page, after you are told so; never by Update all.");
                foreach (Listed one in updPre) PreRow(one);
            }
            if (updDone.Count > 0)
            {
                if (updNewer.Count + updPre.Count > 0) GUILayout.Space(6f);
                Heading("Brought up to date this game (" + updDone.Count + ")", "Each is used from the next start; the version it replaced is kept in Keystone/Replaced, beside GameData.");
                foreach (Listed one in updDone) DoneRow(one);
            }
            if (updNewer.Count + updPre.Count + updDone.Count == 0)
                GUILayout.Label(!allowed.Value ? "Whether a newer version of any mod is out is not known: Keystone is not allowed to look online (the switch above)."
                                : updLooked == 0 ? "Not looked for online yet." : "Every mod looked at is the newest version.", Small);
            GUILayout.Space(6f);
            int never = all.Count - updAskable;
            GUILayout.Label("<color=#9a9a9a>" + updLooked + " of the " + updAskable + " mods that say where their releases are " + (updLooked == 1 ? "was" : "were")
                            + " looked at online" + (never > 0 ? "; " + never + " other " + (never == 1 ? "mod says" : "mods say") + " nowhere (no .version file online, no GitHub page), "
                            + "so whether " + (never == 1 ? "it is" : "they are") + " behind cannot be told" : "") + ". A mod CKAN installed is brought up to date with CKAN.</color>", Small);
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint) pageHigh = GUILayoutUtility.GetLastRect().height;
            if (pageScrolls) GUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint) partShown = GUILayoutUtility.GetLastRect().height;
        }

        /// <summary>A mod's name, the version it has and the one it could have: a click goes to its page.</summary>
        bool NameRow(Listed one, string newer, string colour)
        {
            string line = "<b>" + Safe(one.Name) + "</b>  <size=11><color=#a8b0b8>" + Safe(one.Version.Length > 0 ? one.Version : "no version said") + "</color>"
                          + "<color=#9a9a9a>  ·  </color><color=" + colour + ">" + Safe(newer) + "</color></size>";
            return GUILayout.Button(new GUIContent(line, "Its page: what it is, its settings, and its version online."), RowStyle, GUILayout.ExpandWidth(true));
        }

        void NewerRow(Listed one)
        {
            bool can = Updater.CanUpdate(one, out string cannot);
            GUILayout.BeginHorizontal();
            if (NameRow(one, "newer: " + one.Latest, "#86d086")) Go(one);
            if (can)
            {
                GUI.enabled = !Updater.Busy;
                string size = one.LatestZipBytes > 0 ? " (" + Updater.Size(one.LatestZipBytes) + ")" : "";
                if (GUILayout.Button(new GUIContent("Update", "Fetches " + Safe(one.Name) + " " + Safe(one.Latest) + size + " from its GitHub page, checks that it holds only its own "
                        + "folders, and puts it in" + (Application.platform == RuntimePlatform.WindowsPlayer ? " when you close the game" : "") + ", used from the next start."),
                        GUILayout.Width(70f)))
                    Updater.Begin(this, one);
                GUI.enabled = true;
            }
            if (one.LatestPage.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                && GUILayout.Button(new GUIContent("Details", "What is new in it, in full, on its GitHub page: opens " + one.LatestPage + " in your web browser."), GUILayout.Width(62f)))
                Application.OpenURL(one.LatestPage);
            GUILayout.EndHorizontal();
            if (one.LatestWhat.Length > 0) GUILayout.Label("<color=#9a9a9a>New:</color> " + Safe(one.LatestWhat), Small);
            string said = Updater.Said(one);
            if (said.Length > 0) GUILayout.Label(Safe(said), Small);
            else if (!can && cannot.Length > 0) GUILayout.Label("<color=#9a9a9a>" + Safe(cannot) + "</color>", Small);
        }

        void PreRow(Listed one)
        {
            GUILayout.BeginHorizontal();
            if (NameRow(one, "pre-release: " + one.Pre, "#e0b050")) Go(one);
            if (one.PrePage.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                && GUILayout.Button(new GUIContent("Details", "What is in the pre-release, in full, on its GitHub page: opens " + one.PrePage + " in your web browser."), GUILayout.Width(62f)))
                Application.OpenURL(one.PrePage);
            GUILayout.EndHorizontal();
            if (one.PreWhat.Length > 0) GUILayout.Label("<color=#9a9a9a>In it:</color> " + Safe(one.PreWhat), Small);
            GUILayout.Label("<color=#9a9a9a>" + (Updater.CanUpdatePre(one, out string cannot) ? "To try it: its page (click its name), where you are told what a pre-release is first."
                                                 : Safe(cannot)) + "</color>", Small);
        }

        void DoneRow(Listed one)
        {
            GUILayout.BeginHorizontal();
            if (NameRow(one, "brought up to date", "#86d086")) Go(one);
            GUILayout.EndHorizontal();
            string said = Updater.Said(one);
            if (said.Length > 0) GUILayout.Label(Safe(said), Small);
        }
    }
}

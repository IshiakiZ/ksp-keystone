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
        readonly List<Listed> updNewer = new List<Listed>(), updPre = new List<Listed>(), updBack = new List<Listed>(), updDone = new List<Listed>();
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
            if (GUILayout.Button(shown, UpdatesButtonStyle, GUILayout.Width(Wide(plain))))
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
                updNewer.Clear(); updPre.Clear(); updBack.Clear(); updDone.Clear();
                updCan = 0; updLooked = 0; updAskable = 0;
                foreach (Listed one in all)
                {
                    if (one.Remote.Length > 0 || one.GitHub.Length > 0) updAskable++;
                    if (one.LatestAt != default(DateTime)) updLooked++;
                    if (Updater.Done(one)) { updDone.Add(one); continue; }
                    if (one.Behind) updNewer.Add(one);
                    if (one.PreNewer) updPre.Add(one);
                    else if (one.OnPre && !one.Behind && !one.ByCkan) updBack.Add(one);
                    if (Updater.InAll(one)) updCan++;
                }
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("All mods", GUILayout.Width(80f))) Go(null);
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
            if (GUILayout.Button(Online.Looking ? "Checking" : "Check now", GUILayout.Width(90f)))
                Online.Look(this, true);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (allowed.Value && Online.State.Length > 0) GUILayout.Label("<size=11><color=#9a9a9a>" + Safe(Online.State) + "</color></size>", Rich);

            // (Update all, there whatever there is to do: greyed with nothing for it)
            GUILayout.Space(2f);
            GUILayout.BeginHorizontal();
            string label = Updater.AllBusy ? "Updating..." : updCan > 0 ? "Update all (" + updCan + ")" : "Update all";
            GUI.enabled = updCan > 0 && !Updater.Busy;
            if (GUILayout.Button(new GUIContent(label, "Old versions are kept in Keystone/Replaced"),
                    GUILayout.Width(Wide("Update all (00)"))))
                Updater.BeginAll(this, all);
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            if (Updater.AllSaid.Length > 0) GUILayout.Label(Safe(Updater.AllSaid), Small);
            GUILayout.Space(4f);

            if (Event.current.type == EventType.Layout) pageScrolls = pageHigh > room + 1f;
            if (pageScrolls) pageScroll = GUILayout.BeginScrollView(pageScroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(room));
            GUILayout.BeginVertical();
            if (updNewer.Count > 0)
            {
                Heading("Available (" + updNewer.Count + ")");
                foreach (Listed one in updNewer) NewerRow(one);
            }
            if (updPre.Count > 0)
            {
                if (updNewer.Count > 0) GUILayout.Space(6f);
                Heading("Pre-releases (" + updPre.Count + ")");
                foreach (Listed one in updPre) PreRow(one);
            }
            if (updBack.Count > 0)
            {
                if (updNewer.Count + updPre.Count > 0) GUILayout.Space(6f);
                else if (updDone.Count == 0 && !Online.Looking) { GUILayout.Label("Everything is up to date.", Small); GUILayout.Space(6f); }
                Heading("On a pre-release (" + updBack.Count + ")");
                foreach (Listed one in updBack) BackRow(one);
            }
            if (updDone.Count > 0)
            {
                if (updNewer.Count + updPre.Count + updBack.Count > 0) GUILayout.Space(6f);
                Heading("Updated (" + updDone.Count + ")");
                foreach (Listed one in updDone) DoneRow(one);
            }
            if (updNewer.Count + updPre.Count + updBack.Count + updDone.Count == 0 && !Online.Looking)
                GUILayout.Label(!allowed.Value ? "Update checks are off."
                                : updLooked == 0 ? "Not checked yet." : "Everything is up to date.", Small);
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint) pageHigh = GUILayoutUtility.GetLastRect().height;
            if (pageScrolls) GUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint) partShown = GUILayoutUtility.GetLastRect().height;
        }

        /// <summary>A mod's name, the version it has and the one it could have: a click goes to its page.</summary>
        bool NameRow(Listed one, string newer, string colour)
        {
            string line = "<b>" + Safe(one.Name) + "</b>  <size=11><color=#a8b0b8>" + Safe(one.Version.Length > 0 ? one.Version : "?") + "</color>"
                          + "<color=#9a9a9a>  ·  </color><color=" + colour + ">" + Safe(newer) + "</color></size>";
            return GUILayout.Button(line, RowStyle, GUILayout.ExpandWidth(true));
        }

        void NewerRow(Listed one)
        {
            bool can = Updater.CanUpdate(one, out string cannot);
            GUILayout.BeginHorizontal();
            if (NameRow(one, one.Latest, "#86d086")) Go(one);
            if (can)
            {
                GUI.enabled = !Updater.Busy;
                string size = one.LatestZipBytes > 0 ? Updater.Size(one.LatestZipBytes) : "";
                if (GUILayout.Button(new GUIContent("Update", size), GUILayout.Width(70f)))
                    Updater.Begin(this, one);
                GUI.enabled = true;
            }
            if (one.LatestPage.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                && GUILayout.Button(new GUIContent("Details", "Opens GitHub"), GUILayout.Width(62f)))
                Application.OpenURL(one.LatestPage);
            GUILayout.EndHorizontal();
            // (beside its name the long ones did not fit on one line)
            if (one.LatestPre || one.LatestWhat.Length > 0) GUILayout.Label((one.LatestPre ? "<color=#e0b050>Pre-release.</color> " : "") + Safe(one.LatestWhat), Small);
            string said = Updater.Said(one);
            if (said.Length > 0) GUILayout.Label(Safe(said), Small);
            else if (!can && cannot.Length > 0) GUILayout.Label("<color=#9a9a9a>" + Safe(cannot) + "</color>", Small);
        }

        void PreRow(Listed one)
        {
            GUILayout.BeginHorizontal();
            bool can = Updater.CanUpdatePre(one, out string cannot);
            if (NameRow(one, Online.Core(one.Pre) + " pre-release", "#e0b050")) Go(one);
            if (can)
            {
                GUI.enabled = !Updater.Busy;
                if (GUILayout.Button(new GUIContent("Update", one.PreZipBytes > 0 ? Updater.Size(one.PreZipBytes) : ""), GUILayout.Width(70f)))
                    Updater.Begin(this, one, true);
                GUI.enabled = true;
            }
            if (one.PrePage.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                && GUILayout.Button(new GUIContent("Details", "Opens GitHub"), GUILayout.Width(62f)))
                Application.OpenURL(one.PrePage);
            GUILayout.EndHorizontal();
            if (one.PreWhat.Length > 0) GUILayout.Label(Safe(one.PreWhat), Small);
            string said = Updater.Said(one);
            if (said.Length > 0) GUILayout.Label(Safe(said), Small);
            else if (!can && cannot.Length > 0) GUILayout.Label("<color=#9a9a9a>" + Safe(cannot) + "</color>", Small);
        }

        /// <summary>(Since 0.16.0) A mod on a pre-release, with the button back to its last stable version.</summary>
        void BackRow(Listed one)
        {
            bool can = Updater.CanGoBack(one, out string cannot);
            GUILayout.BeginHorizontal();
            if (NameRow(one, "pre-release", "#e0b050")) Go(one);
            if (can)
            {
                GUI.enabled = !Updater.Busy;
                if (GUILayout.Button(new GUIContent("Go back to " + Safe(one.Back), one.BackZipBytes > 0 ? Updater.Size(one.BackZipBytes) : ""), GUILayout.Width(Wide("Go back to 00.00.0"))))
                    Updater.Begin(this, one, false, true);
                GUI.enabled = true;
            }
            GUILayout.EndHorizontal();
            string said = Updater.Said(one);
            if (said.Length > 0) GUILayout.Label(Safe(said), Small);
            else if (!can && cannot.Length > 0) GUILayout.Label("<color=#9a9a9a>" + Safe(cannot) + "</color>", Small);
        }

        void DoneRow(Listed one)
        {
            GUILayout.BeginHorizontal();
            if (NameRow(one, "updated", "#86d086")) Go(one);
            GUILayout.EndHorizontal();
            string said = Updater.Said(one);
            if (said.Length > 0) GUILayout.Label(Safe(said), Small);
        }
    }
}

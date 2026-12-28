# Keystone

The base that a family of Kerbal Space Program 1 mods stands on, and one window for all of them: every mod installed
is listed there, with switches and settings for the mods made for it.

![Keystone's window beside a rocket on the pad: the list of mods, then four mods' settings, what each mod costs, and the feedback page](src/Keystone/img/keystone.gif)

For Kerbal Space Program 1.12.x. It needs no other mod.

## Install

Copy the `Keystone` folder from the download into your KSP's `GameData`. One copy serves every mod that needs it.

## Use

* **The window** opens from the keystone button on the game's toolbar, or with Alt-K (Option-K on a Mac), in every
  scene. Click a mod for its settings. Its lower right corner makes it wider and its list longer; its place and size are
  kept. A mod whose own code has logged errors says so on its row ("2 errors"), the last one in its hint.
* **By tag** (0.12.0): if you use CKAN, the list can be shown in CKAN's own categories (graphics,
  parts, planets and so on), each a heading to open or shut. Type `#` and a tag to find its mods, or click a tag on a
  mod's page.
* **Settings are kept** in `GameData/Keystone/PluginData/<mod>.cfg`. Deleting a file there puts that mod back as
  installed. On Keystone's own page every mod's settings can be **kept as a set** under a name and put back later (to
  try a look, or to give one to a friend: the files are in `PluginData/Sets/`).
* **Simple and Advanced** (0.11.0): a mod with fine details among its settings shows the ones most worth knowing, or,
  with Advanced at the head of its page, every one (Natural Weather's: how much rain gathers on the camera's glass, how
  big its drops are, how fast it dries, and more).
* **Share your settings** (0.11.0): Keystone's page makes a code of every mod's settings to paste to a friend. Pasting
  one says what it would change first, and names any mod it needs that is not installed, with a button to its GitHub
  page; using it keeps your own settings first, as a set.
* **Keys:** a page with every mod's keys in one list, and any that are the same as another mod's or the game's.
* **What each mod costs:** a page that times every mod's work (it needs the Harmony mod).
* **Feedback** (0.12.0): **Send feedback** at the foot of the list, or **Feedback** at the head of a mod's page, writes
  to the author of these mods: a bug, an idea, what you liked or a question. **Send** puts it in the author's inbox, over
  HTTPS at batch-ly.com, with the mod and its version, where in the game you are and, if you leave it ticked, your setup
  (the game's version, system, graphics card, processor, memory and screen, and the mods installed); **What is sent** shows
  all of it first. Nothing is sent until you press Send; no account, and your internet address is not kept. From the inbox
  it also goes into a private list on GitHub that only the author can read. You can also open it as a public GitHub issue,
  or copy it to paste on the forum or Discord.
* **Answers in the game** (0.14.0): if the author writes back, you see it at the main menu the next time you start the
  game, with a button to answer. All you have sent, and every answer, is on the feedback page under **Your messages**.
  For this, each message you send carries a random key, which stays on your computer. When the game starts, and only if
  you have sent a message, Keystone asks the inbox at batch-ly.com once if there is an answer to it. It sends those keys
  and its own version number, nothing about you or your computer. **Look for answers when the game starts**, on the same
  page, turns it off.
* **Anonymous reports, only if you say yes** (0.15.0): Keystone asks once, at the main menu, whether it may send the
  author a small report each time you start the game, about the time before. Until you say yes, nothing is gathered and
  nothing is sent. **In a report:** errors in these mods and where in their code they came from; whether the game closed
  properly; the day, how long you played, and how fast the game ran in each part of it; the computer (graphics card,
  processor, memory, system, screen size, frame limit) and KSP's version; which of these mods you have, which well-known
  other mods are beside them, and how many more; which of these mods' settings you changed; how often their effects were
  seen; and a rough outline of each flight (world, height, speed, how long, how many parts, how it was left). **Never in
  it:** your name, the names of your crafts, crew and saves, files and folders, the places you fly over, or anything you
  type. It goes over HTTPS to batch-ly.com, under a number drawn at random; the server sees your internet address as any
  website does, and it is not put with the report. Reports are deleted after three months, and each week's sums over all
  players go into a private list on GitHub that only the author can read. **Reports**, at the foot of the list, has the
  switch, the next report as it will be sent, and a button that erases everything you have sent.
* **Newer versions** are looked for on each mod's GitHub page about once a day (a switch turns it off). A mod with a
  newer release gets an **Update** button: it fetches the release, checks it holds only that mod's folders, and puts it
  in (on Windows when you close the game); the old version is kept in `Keystone/Replaced`. Mods installed by CKAN are
  left to CKAN. **Update all** (0.12.0), under the head of the list whenever there are such mods,
  does the same for every one of them, one after another. **What's new** (0.13.0): a few words of what is new in a
  release, and **Details** to read the rest on GitHub. **Pre-releases** (0.13.0): a newer release its makers marked a
  pre-release, a test version, is shown as one and offered on its mod's page only, after saying that it may have bugs;
  **Update all** leaves it out. **Updates** (0.13.2): a page of its own, reached from the list's second line whatever
  there is to do (**Updates (2)** in green where two mods are behind), with each mod's newer version and its own button,
  the pre-releases, what was brought up to date this game, the switch and a button to look now, and **Update all**,
  always there (greyed where there is nothing to do).

![The list in the window: each mod with its state, the switch that looks for newer versions online, and how far it has got in looking](src/Keystone/img/keystone-list.jpg)

## For mod authors

A mod registers with one line and gets a page in the window, settings that are kept and keys a player can change.
Keystone also has a lens and a film that any mod can use, and (0.10.0) recorded sounds read from a mod's own packed file
and a window of a mod's own.
[Everything a mod can use](https://github.com/IshiakiZ/ksp-keystone/wiki/For-mod-authors).

## Works on

Windows 11 (Direct3D 11): this version made and tried there. Mac: tried up to 0.10.0. Linux: never run.

**More:** [the long description](https://github.com/IshiakiZ/ksp-keystone/wiki/The-long-description) (everything in full, and what was
tried on each system) and the rest of the [wiki](https://github.com/IshiakiZ/ksp-keystone/wiki).

## Beside other mods

**ZTheme** (1.2.2, a dark theme for the game's windows, on HUDReplacer 1.4.2): tried on Windows on 2026-12-18 with every
mod of the family but Real Worlds and Anime Look. Keystone's window, every mod's page and the windows mods open through
Keystone (Natural Weather's weather centre) take its dark look, as the game's own windows do, and stay easy to read.
Nothing else changes: no picture of these mods has a name ZTheme replaces.

## Licence

[CC BY 4.0](LICENSE): use it, change it and pass it on as you like, as long as you credit Ishiaki and link back here.

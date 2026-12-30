# Keystone

One window for your KSP mods' settings, updates and feedback, opened with **Alt+K**.

![Keystone's window](src/Keystone/img/keystone.webp)

**Download:** [0.16.1 (pre-release)](https://github.com/IshiakiZ/ksp-keystone/releases/latest) · [SpaceDock](https://spacedock.info/mod/4665)

## What it does

* A settings page for every mod made for it
* An Update button when a mod has a newer version, and what's new in it
* Presets, and a code to share your settings with a friend
* Every mod's keys on one page, with clashes marked
* How much time each mod takes (needs Harmony)
* Feedback that goes straight to me, with my answer showing up in your game

New in the 0.16 pre-releases:

* Update buttons for pre-releases, and a button to go back to the version before
* **More mods:** other people's mods that go well with yours

| Changing the weather |
| --- |
| <picture><source type="image/avif" srcset="src/Keystone/img/keystone-weather.avif"><img alt="Changing the weather" src="src/Keystone/img/keystone-weather.webp"></picture> |

| Updating everything | Going back to the version before |
| --- | --- |
| <picture><source type="image/avif" srcset="src/Keystone/img/keystone-update.avif"><img alt="Updating everything" src="src/Keystone/img/keystone-update.webp"></picture> | ![Going back to the version before](src/Keystone/img/keystone-go-back.png) |

| A mod's settings | More mods |
| --- | --- |
| ![A mod's settings](src/Keystone/img/keystone-settings.png) | ![More mods](src/Keystone/img/keystone-more-mods.png) |

| Performance | Feedback |
| --- | --- |
| ![Performance](src/Keystone/img/keystone-performance.png) | ![Feedback](src/Keystone/img/keystone-feedback.png) |

| All your mods | Presets and sharing |
| --- | --- |
| ![All your mods](src/Keystone/img/keystone-mods.png) | ![Presets and sharing](src/Keystone/img/keystone-presets.png) |

## You need

KSP 1.12.x and no other mods

## Install

Put the `Keystone` folder in `GameData`, where one copy is enough for all your mods.

## What goes online

* About once a day it asks GitHub, or a mod's own version file, if there's a newer version, unless you turn that off.
* An update downloads from the mod's GitHub page when you press Update, and mods you installed with CKAN are left to CKAN.
* More mods (0.16.0) downloads from a mod's GitHub page when you press Get.
* Feedback you write goes to me at batch-ly.com (my site) when you press Send, and into a private GitHub list only I can read, and it shows you all of it first.
* After you've sent something, it asks batch-ly.com at each game start if I've answered, sending a random key and its version number, and you can turn that off too.
* Anonymous reports, only if you say yes when it asks, and nothing is collected before that. A report has errors in these mods and where in their code they happened, whether the game closed properly, the day, how long you played and how fast it ran, your graphics card, processor, memory, system, screen size and frame limit, your KSP version, which of these mods and which well-known others you have and how many more, the settings you changed in these mods, how often their effects showed up, and a rough outline of each flight (world, height, speed, length, number of parts, how it ended). It never has your name, craft, crew or save names, files, the places you fly over, or anything you type. Reports go to batch-ly.com under a random number and are deleted after three months, or as soon as you press the button that erases yours. The server sees your IP address like any website does, but it isn't saved with the report, and weekly totals go into that private GitHub list.

## For mod makers

One line of code gives your mod a page in the window, and the wiki shows [how to do it](https://github.com/IshiakiZ/ksp-keystone/wiki/For-mod-authors).

## Feedback

Press **Feedback** on the mod's page in [Keystone](https://github.com/IshiakiZ/ksp-keystone), or [open an issue](https://github.com/IshiakiZ/ksp-keystone/issues).

More in the [wiki](https://github.com/IshiakiZ/ksp-keystone/wiki).

## License

[CC BY 4.0](LICENSE): use it, change it and share it, as long as you credit Ishiaki and link back here.

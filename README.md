# Keystone

One window for all your KSP mods, so you can change their settings, update them and send feedback without leaving the game. You open it with **Alt+K**.

![Keystone's window](src/Keystone/img/keystone.webp)

**Download:** [0.17.0 (pre-release)](https://github.com/IshiakiZ/ksp-keystone/releases/latest) · [SpaceDock](https://spacedock.info/mod/4665)

## What it does

* Every mod that's made for it gets its own settings page
* When a mod has a newer version, it shows you what's new and gives you an Update button
* You can save presets, and share your settings with a friend by sending them a code
* All the mods' keys are on one page, and it marks the ones that clash
* You can see how much time each mod takes (you need Harmony for that)
* You can send feedback straight to me, and my answer shows up in your game

New in the 0.16 pre-releases:

* You can update to pre-releases too, and there's a button to go back to the version you had before
* There's a Back button on every page
* **More mods:** a page with other people's mods that go well with the ones you have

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

KSP 1.12.x, and you don't need any other mods

## Install

Put the `Keystone` folder in `GameData`, and you only need one copy of it for all your mods.

## What goes online

* When you open the window, it asks GitHub, or a mod's own version file, if there's a newer version. It only does that every few hours unless you press Check now or Update all, and you can turn it off.
* When you press Update, it downloads the update from the mod's GitHub page. If you installed a mod with CKAN, it leaves that one to CKAN.
* When you press Get in More mods (0.16.0), it downloads that mod from its GitHub page.
* When you press Send, your feedback and the screenshots you added go to me at batch-ly.com (my site) and into a private GitHub list that only I can read, and it shows you all of it before you send it.
* After you've sent something, it asks batch-ly.com every time the game starts if I've answered. It sends a random key and its version number to do that, and you can turn that off too.
* It only sends anonymous reports if you say yes when it asks, and it doesn't collect anything before that. A report has errors in these mods and where in their code they happened, whether the game closed properly, the day, how long you played and how fast it ran, your graphics card, processor, memory, system, screen size and frame limit, your KSP version, which of these mods and which well-known others you have and how many more, the settings you changed in these mods, how often their effects showed up, and a rough outline of each flight (world, height, speed, length, number of parts, how it ended). It never has your name, craft, crew or save names, files, the places you fly over, or anything you type. Reports go to batch-ly.com under a random number, and they're deleted after three months or as soon as you press the button that erases yours. The server sees your IP address like any website does, but it isn't saved with the report, and I get weekly totals in that private GitHub list.

## For mod makers

You only need one line of code to give your mod a page in the window, and the wiki shows you [how to do it](https://github.com/IshiakiZ/ksp-keystone/wiki/For-mod-authors).

## Feedback

Press **Feedback** on the mod's page in [Keystone](https://github.com/IshiakiZ/ksp-keystone), or [open an issue](https://github.com/IshiakiZ/ksp-keystone/issues).

More in the [wiki](https://github.com/IshiakiZ/ksp-keystone/wiki).

## License

[CC BY 4.0](LICENSE), so you can use it, change it and share it as long as you credit Ishiaki and link back here.

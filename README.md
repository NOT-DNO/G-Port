<div align="center">

# G-Port

**All your games in one place.**

A free, full-screen launcher for Windows. PC games, console games and apps in one library, made for a controller, a keyboard or a mouse.

[Download](../../releases/latest) · [First steps](#first-steps) · [Themes](#six-themes) · [Controls](#controls) · [Full guide](GVaultLauncher/README.md)

![G-Port with the Tiles theme](docs/pictures/tiles.jpg)

</div>

## What it does

- **Finds your games by itself.** Steam, Epic Games, GOG, Ubisoft Connect, EA app, Battle.net, Riot Games, Roblox and Xbox.
- **Plays your console games.** It finds the emulators and game files you already have, and starts them together.
- **Makes them look good.** Covers, backgrounds and descriptions are added for you.
- **Gives every game its music.** Stop on a game and its own song plays.
- **Moves.** A short video plays behind a game, or its picture turns into a floating 3D scene.
- **Shows what matters.** Playtime, last played, achievements, news about your games, and offers in the Steam store.
- **Tells you what is new.** A bell for news and offers, and a sign while Steam is online (in every theme except Shizuka Night).
- **Speaks English and Arabic**, with the whole screen turned right to left.

No account. No ads. Nothing to buy inside G-Port.

## Install

1. Download **G-Port-Setup.exe** from [Releases](../../releases/latest).
2. Open it and choose **Get started**. It takes less than a minute and needs no administrator rights.
3. G-Port opens and finds your games.

> **Windows may say "Windows protected your PC".** That appears for every new program that has no paid certificate. Choose **More info**, then **Run anyway**.

**You need:** Windows 10 or 11 (64-bit). G-Port notices a slower PC and does less work there by itself.

**To update:** open the new setup. Your games, playtime and settings stay.

**To remove it:** Windows Settings > Apps > G-Port. It asks whether your library should go too.

## First steps

| I want to... | Do this |
|---|---|
| Play a game | Choose it and press **Space** or **X** |
| See more about a game | Press **Enter** or **A** |
| Change its cover, music or video | Press **F2** or **Y** |
| Add a game that was not found | Drop its .exe, shortcut or folder on the window |
| Add console games | Settings > Library > add the folder they are in |
| Change the look | Settings > Background > Theme |
| Come back from a game | Hold the **guide** button, or press **Ctrl + Alt + Home** |

## Six themes

Each has its own pages, its own song and its own settings. You can pick a color too, and the change is instant.

| | |
|---|---|
| ![Classic](docs/pictures/classic.jpg) **Classic** - covers in a row, everything where you expect it | ![Shizuka Night](docs/pictures/shizuka-night.jpg) **Shizuka Night** - ink, snow and a swinging lantern |
| ![Sky](docs/pictures/sky.jpg) **Sky** - bright and light, above the clouds | ![Horizon](docs/pictures/horizon.jpg) **Horizon** - an evening with big pictures |
| ![Tiles](docs/pictures/tiles.jpg) **Tiles** - everything on one tidy board | ![Still water](docs/pictures/still-water.jpg) **Still water** - calm, with reflections on a lake |

Shizuka is a character of our own, drawn for G-Port.

## More pages

| | |
|---|---|
| ![Hub](docs/pictures/hub.jpg) **Hub** - your week, and news about your games | ![Store](docs/pictures/store.jpg) **Store** - offers on Steam, one press away |
| ![Library](docs/pictures/library.jpg) **Library** - everything you have, by platform | ![Settings](docs/pictures/settings.jpg) **Settings** - in the look of your theme |

## Controls

| | Keyboard | Xbox | PlayStation |
|---|---|---|---|
| Move | Arrows | D-pad / stick | D-pad / stick |
| Select | Enter | A | Cross |
| Play right away | Space | X | Square |
| Options | F2 | Y | Triangle |
| Back | Esc | B | Circle |
| Next section | Tab | LB / RB | L1 / R1 |
| Search | Just type | Left stick press | L3 |
| Menu | F10 | Menu | Options |
| All controls | F1 | | |

The mouse works everywhere. Every action can get another key or button in Settings > Controls.

## Questions

**Does it come with games or emulators?** No. G-Port only opens what is already on your PC.

**What does it send?** Nothing about you. It asks public websites for covers, trailers, music and news by the name of a game. Once a day it also asks GitHub whether there is a new version. To stop everything at once: Settings > System > Go online. Covers and music also have their own switches, under Library and Sound.

**Where are my library and settings?** In `%LOCALAPPDATA%\G-Port\data`. Copy that folder to take everything to another PC.

**It got a cover or a name wrong.** Press **F2** on the game: Fix this game.

**A game is missing.** Settings > Library > Scan now. If it still is not there, drop its .exe on the window and [tell us](../../issues).

**It runs slowly.** Settings > Background: choose Picture only, and switch Moving background off.

## Build it yourself

G-Port needs nothing but Windows to build: the compiler is already there.

```powershell
powershell -ExecutionPolicy Bypass -File GVaultLauncher\build.ps1
```

That makes `GVaultLauncher\G-Port.exe`. How the code is laid out, how to run the tests and how to build the installer is in the [full guide](GVaultLauncher/README.md#for-developers).

## Credits

1. **Crusher9games** - this build is inspired by Crusher9games.
2. **[Playnite](https://playnite.link)** - also an inspiration: a free, open-source launcher that brings all your games into one library.
3. **Aniki ReMake** - a theme for Playnite.

3D pictures use [Depth Anything V2 Small](https://github.com/DepthAnything/Depth-Anything-V2) (Apache License 2.0).

## License

The code is under the [MIT License](LICENSE): use it and change it, and keep the credit. It does not cover the 3D picture model, which has its own license, or the names and pictures of games.

Game names, covers and logos belong to their owners. G-Port is not connected to any store, console maker or game company.

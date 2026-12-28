# The guide to G-Port

A full-screen, controller-first launcher for PC games, emulated games and apps. Original code, original music. Needs only Windows 10 or 11.

On this page: [Controls](#controls) · [What it finds](#what-it-finds) · [Achievements](#achievements) · [Music](#music) · [Moving backgrounds](#moving-backgrounds) · [Themes](#themes) · [Language](#language) · [Hub and store](#hub-and-store) · [Adding an emulator](#adding-an-emulator) · [Your data](#your-data) · [Credits](#credits) · [For developers](#for-developers)

## Controls

| Action | Keyboard | Mouse | Xbox | PlayStation |
|---|---|---|---|---|
| Move | Arrows, Home / End | Point, or wheel | D-pad / stick | D-pad / stick |
| Select / details | Enter | Left click | A | Cross |
| Play right away | Space | Middle click on a game | X | Square |
| Game options | F2 | Right click | Y | Triangle |
| Back | Esc, Backspace, Alt + Left | Back side button | B | Circle |
| Switch section / filter | Tab, Page Up / Down | Forward side button | LB / RB | L1 / R1 |
| Search | F3, Ctrl + F, or just type | Click its name | Left stick press | L3 |
| Library / next filter | F5 | Click its name | Right stick press | R3 |
| Hub | F4 | Click its name | View | Create |
| Menu | F10 | Click its name | Menu | Options |
| Pages in the top bar | Ctrl + 1 to 6 | Click its name | | |
| Favorite | Ctrl + D | | | |
| Return from a game | Ctrl + Alt + Home | | Hold guide | Hold PS |
| Full screen | F11, Alt + Enter | | | |
| List of controls | F1 | | | |

The hints at the bottom change to match what you are using, and can be clicked. While typing: Ctrl + V pastes, Ctrl + Backspace clears. If a PlayStation pad shows Xbox buttons, change Settings > Controls > Controller icons.

Settings > Controls > Change the keys gives any action another key or controller button. A key that is taken changes places with the old one. Arrows, Enter and Esc always go on working, and everything can be put back as it was.

## Achievements

The home row and each game's page show playtime, last played, platform and achievements. The cup button lists them all. The numbers come from files Steam and RPCS3 already keep on this PC, so no account or sign-in is needed. Other emulators and stores do not keep any that G-Port can read.

On the home row, press Down for the buttons and Up to go back.

## What it finds

- **Stores:** Steam (with playtime), Epic, GOG, Ubisoft Connect, EA app, Battle.net, Riot Games, Roblox, Xbox
- **Emulators:** PCSX2, RPCS3, PPSSPP, DuckStation, Eden, Lichii, Citron, Sudachi, suyu, yuzu, Ryujinx, Vita3K, shadPS4, Project64, Mesen, Dolphin, Cemu, Azahar, Citra, melonDS, mGBA, xemu, Xenia, Flycast, Snes9x, RetroArch
- **Emulated games:** disc images are opened to see which console they belong to
- **Anything else:** Add a game, or drop an .exe, shortcut or folder on the window

## Music

Stop on a game on the home row and its own music plays. The other pages, and Settings, play the theme's own song, from the folder `music`. G-Port looks for it by title, in this order:

1. The main menu song in the game's own files: loose files, and what Unreal, Unity, FMOD and Enfusion pack away where it can be read. Files are only read; the song is unpacked to a temp file while G-Port is open
2. A 30-second preview from Apple Music or Deezer: the official soundtrack, else music by the community of the game's theme
3. Other music in the game's files, else the sound of its official Steam trailer
4. If there is nothing, the theme's song

To change it:

- For one game: Options > Game music, to search for any song or use a file. Or put a file named after the game in `data\music`, e.g. `Skate 3.mp3`
- For the menu: Settings > Sound > Menu music
- Game music and menu music have separate volumes in Settings > Sound. Every song is measured once and played equally loud

Only the track's address is saved. The sound is kept in a temporary folder while G-Port is open.

## Moving backgrounds

Covers are shown whole. In the library, the picture of the game you are on is behind the covers, without video or music; videos play on the home row and on a game's own page.

Choose in Settings > Background > Game background. It is for every theme except Shizuka Night, where Shizuka is the background. In Horizon, Sky, Tiles and Still water the 3D picture is a slow zoom:

**MP4 video** (the default): the picture slowly zooms, then a short part of the game's Steam trailer plays over it, without sound, round and round. Near its end a second player begins it again and fades in over the first, so nobody sees where it ends.

**3D picture:** a game's own picture gets depth. Near and far parts move apart as if a camera floats around them. It is drawn live, repeats every two minutes without a jump, and rests while another program is in front.

The first time you stop on a game, G-Port works out what is near and far in its picture. That takes a few seconds, once; the result (about 0.1 MB) is kept in `data\depth`. Nothing is sent anywhere. Games with only a cover show its colours, softened. Without `model\depth.onnx`, or on a graphics card that can't draw this, pictures zoom slowly instead.

The same page has the 3D picture's movement, the blur (off at first), and Moving background to stop all movement.

**Picture upscaler** (Off, 1080p, 2K, 4K; at first what the screen can show): a small background picture is made large and sharp with an AI model, once, on this PC. The copy is kept in `data\upscaled`, 1 GB at most; the game's own picture stays as it is. The picture on the screen comes first, then the others, one after the other. The work is done by a second `G-Port.exe --upscale` that ends when there is nothing left to do, or at once when a game starts. Without `model\upscale.onnx` pictures stay as they are.

For one game: Options > Background video, for your own video (MP4 works best; it plays with either choice) or the picture only.

Trailers play in 1080p where Steam has it (about 17 MB each), and never sharper than the screen can show. Each trailer part is downloaded once and kept in `data\clips`, 500 MB at most. Small pictures, such as those on PSP discs, are enlarged and sharpened once and kept in `data\cache`. The video is closed while a game runs or G-Port is minimized.

## Themes

Settings > Background > Theme. Each has its own pages, its own menu song, and settings in its own look.

| Theme | What it is like | Its song |
|---|---|---|
| Classic | A row of covers over the picture of the game | Home Screen |
| Shizuka Night | Ink at night: Shizuka with her lantern, who moves while you play around. Its own sounds too | Lantern Road |
| Sky | The light one, with the game's picture between clouds | Above the Clouds |
| Horizon | Large pictures in the evening; the library stands on the horizon | First Light |
| Tiles | One board: the game, its numbers and the others beside it | Glass Window |
| Still water | Covers on a lake that mirrors them | Silver Wave |

The color is in Settings > Look and goes with every theme except Shizuka Night, which has its own. All songs and all sounds were made for G-Port.

The pages, pictures and sounds of Shizuka Night are plain files in `themes\Shizuka Night`. Without that folder the theme is not in the list.

If you had a version before 4 and used Worlds, Orbit, Deck or a theme from the Vault: they are not in this version, and G-Port opens with Classic.
## Language

Settings > Look > Language: English or Arabic. It changes right away. Arabic turns the whole interface right to left, and the on-screen keyboard gets Arabic letters (LB / RB or the key at the bottom left switches).

Game names, descriptions, news and store texts stay in the language they come in. Achievements are in Arabic for games that include it.

To correct a translation, change its line in `src\Lang.cs` and rebuild. The English text is the key; a text without a line shows in English.

## Hub and store

The hub shows your play time and news from Steam (your games) and Eurogamer. Monthly time counts from version 2.0 on. The store page shows what Steam is featuring; choosing a game opens its Steam page. Nothing is bought inside G-Port.

## Adding an emulator

The scan also recognises emulators that are not in its list when their file says "Emulator". For any other, use Settings > Emulators > Add an emulator and pick its program file; if it cannot tell which console it plays, it asks. A program you added yourself becomes an emulator through Options > Use as an emulator. To set how it is started, create `data\emulators.json`. An entry with a built-in Id replaces it.

```json
[{ "Id": "myemu", "Name": "My Emulator", "Exes": ["myemu.exe"], "Platforms": ["Nintendo 64"], "Args": "--fullscreen \"{rom}\"" }]
```

## Credits

1. Crusher9games - This build is inspired by Crusher9games.
2. Playnite - It is also inspired by Playnite, a free, open-source launcher that brings all your games into one library.
3. Aniki ReMake - a theme for Playnite

## Your data

The library, settings, artwork, music and `log.txt` are in `%LOCALAPPDATA%\G-Port\data`, whatever folder G-Port is installed in (Settings > System > Open data folder). This is what `data` means on this page. When you uninstall, you choose whether it goes too. To move to another PC, install G-Port there and copy this folder too.

## For developers

G-Port is written in C# with WPF, and the installer in C++ with Direct3D. There are no packages to fetch.

### Build

```powershell
# the launcher: GVaultLauncher\G-Port.exe. Windows brings the compiler
powershell -ExecutionPolicy Bypass -File GVaultLauncher\build.ps1

# the installer, after the launcher. Needs llvm-mingw, unpacked to your user folder: https://github.com/mstorsjo/llvm-mingw
powershell -ExecutionPolicy Bypass -File Installer\build.ps1
```

`model`, `music` and `themes` have to stay beside `G-Port.exe`.

### Where things are

| Folder | What is in it |
|---|---|
| `src\App` | Start, settings and saving, the window, languages, saving power, the bell |
| `src\Library` | Finding games, stores, emulators and disc images; names, covers, playtime, achievements, news |
| `src\Sound` | Effects and mixing, the menu songs, each game's music |
| `src\Pictures` | Backgrounds, videos, 3D pictures, the picture upscaler |
| `src\Interface` | Parts every theme uses: colors, bars, lists, menus, keys and controllers |
| `src\Welcome` | The welcome screen and the first setup |
| `src\Themes` | One folder for each theme. `Engine` draws the pages of Shizuka Night |
| `tests` | The self-tests |
| `logos` | Ready-made profile pictures, built into the program |
| `model` | `depth.onnx` is Depth Anything V2 Small, see `model\NOTICE.txt`. `upscale.onnx` is G-Port's own, trained from zero on pictures our own program drew |
| `music`, `themes` | The menu songs, and the files of Shizuka Night |

To correct an Arabic translation, change its line in `src\App\Lang.cs`. The English text is the key; a text without a line shows in English.

### Test

The tests are only in a build made with `-Tests`. They open a real window beside the screen, press keys, take pictures and write a report. They never start one of your games, and everything they save goes into the folder you name.

```powershell
powershell -ExecutionPolicy Bypass -File GVaultLauncher\build.ps1 -Tests -Out C:\test\G-Port.exe
$env:GPORT_SILENT = '1'   # nothing is heard
C:\test\G-Port.exe --selftest C:\test\one                   # everything once
C:\test\G-Port.exe --selftest C:\test\two --launch themes   # one test; tests\Test.cs lists them
```

Copy `model`, `music` and `themes` beside that exe first. The result is in `report.txt`.

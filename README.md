<p align="center"><img src="docs/icon.png" width="104" alt=""></p>
<h1 align="center">Minecraft Dungeons II Trainer</h1>
<p align="center">A trainer for <b>Minecraft Dungeons II</b> on PC (Xbox app and Game Pass): a live interactive map, 70 mods,<br>six one-click packs, a radar, the game's whole item catalog, creatures to spawn, fast travel and save backups.<br>In English or French, following your Windows language.</p>
<p align="center"><a href="https://github.com/TheUnknownMurda/Minecraft-Dungeons-II-Trainer/releases/latest/download/Minecraft-Dungeons-II-Trainer-Setup.exe"><b>⬇ Download the installer</b></a></p>

![The interactive map](docs/map.png)

## Install

1. Download [Minecraft-Dungeons-II-Trainer-Setup.exe](https://github.com/TheUnknownMurda/Minecraft-Dungeons-II-Trainer/releases/latest/download/Minecraft-Dungeons-II-Trainer-Setup.exe) and open it.
2. Click **Install**. No administrator rights, nothing else to install.
3. Open the trainer and the game in any order: they link by themselves.

<p align="center"><img src="docs/installer.png" width="640" alt="The installer"></p>

> Windows may say it does not know this app, because it is not signed. Click **More info**, then **Run anyway**.
> The SHA-256 of every file is on the [release page](https://github.com/TheUnknownMurda/Minecraft-Dungeons-II-Trainer/releases/latest), and the whole source is here.
> Your antivirus may scan the trainer the first time you open it. With Avast it takes about 25 seconds: the window can open, close, then come back.

- **Update:** open the new installer. It closes the trainer by itself, and your settings and save copies stay.
- **Remove:** *Windows Settings › Apps*. It asks whether to keep your save copies and settings.

<details><summary>Without installing</summary>

- [Minecraft-Dungeons-II-Trainer-portable.exe](https://github.com/TheUnknownMurda/Minecraft-Dungeons-II-Trainer/releases/latest/download/Minecraft-Dungeons-II-Trainer-portable.exe) is one small file. It needs the
  [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64) and keeps its files next to it, in `Trainer Data`.
- To switch to the installed version later, open the installer from the same folder: it carries `Trainer Data` over.
- `Minecraft-Dungeons-II-Trainer-Setup.exe /VERYSILENT` installs without a window.

</details>

## Play

Play with an **offline hero**, alone or in split screen: that is what unlocks everything ([why?](#online)).

| Key | What it does |
| --- | --- |
| **F1** to **F9** | toggle the nine mods of the quick bar |
| **F10** | show or hide the trainer over the game |
| **F11** | turn everything off |
| **Ctrl + F**, in the trainer | search for a mod, or for a place on the map |

All the function keys can be changed in *Settings*, where the map can also get its own key. The pin next to a mod adds it to the quick bar, and a double-click on a slider brings back its normal value.

## The map

- **More than 700 places**, on the game's own map: minecart stations, dungeons, rifts, caves, bosses, chests, talismans, key golems and their locks, quests, merchants.
- **Live.** You, your quest's objective, the dungeons and rifts open right now and where they lead, the soul storm in progress and its generators.
- **Go** takes you to any place, or to any spot you right-click, and can bring you back. **Guide me** shows an arrow around your character instead.
- **Chests.** Hidden ones have their own marker. At some spots the game draws a chest or a few pots for each session: the map marks them as possible, then shows which one it was.
- **Yours.** Search, choose what to show, check off what is done, add your own markers.
- **Options.** Only what is open, darken what you have not explored yet, and remove the fog from the game's own map and mini-map. Your exploration does not change.

The first time, open the page while the game is running: the trainer copies the map from it in a few seconds. The copy stays on your PC.

![The Sift](docs/map-sift.png)

## The pages

| Page | What is inside |
| --- | --- |
| **Home** | six one-click packs, and everything that is turned on |
| **Map** | where you are, what is around you and how to get there ([more](#the-map)) |
| **Player** | invincibility, health, potions, damage taken, speed, jumps, gravity, rolls, free flight, noclip |
| **Combat** | one-hit kill, damage, criticals, attack speed, arrows, multishot, souls, artifacts, permanent effects |
| **Enemies** | freeze them, slow them down, wipe them out, stay unseen; a radar; 179 creatures to spawn |
| **Loot** | experience, loot chance, item magnet, emeralds, Echo Shards, Enchantment Points |
| **Items** | the game's 354 items to add or equip, with the power and rarity you want; the ones you own can be changed too |
| **World** | time of day, game speed, slow motion, freeze frame, map without fog |
| **Travel** | 187 destinations, and your own markers |
| **Camera** | third person, top-down, distance, field of view, clean screenshots, fog, blur, sharpness, frame rate |
| **Backups** | copies of your save, one a day by itself, and a button to restore them |
| **Lab** | every internal value of your character, to read, change or lock |
| **Settings** | keys, messages, sounds, profiles |

| | |
| --- | --- |
| ![Home](docs/home.png) | ![World](docs/world.png) |
| ![Player](docs/player.png) | ![Combat](docs/combat.png) |
| ![Loot](docs/loot.png) | ![Camera](docs/camera.png) |

## Online

Online, one of the game's servers is the host, even if you play alone or lead the group. It decides on health, damage and loot,
and ignores what a trainer changes. So 50 of the 70 mods show a padlock there and stay off, and so does the map's **Go** button; they come back as soon as you play offline.

The other 20 (radar, map, camera, picture, performance) still work online, but **using a trainer there can get your account sanctioned**.

## Good to know

- **Game version.** Made for version 1.2.2.0 from the Xbox app, the only one supported. After a game update, the trainer may say
  *Unknown version* and leave the game alone until it is updated too.
- **What was tested.** Almost every mod was tried in the real game, offline and alone, with only some of the items, creatures and places.
  The places on the map were surveyed in that same version, then compared with online maps.
  Split screen, playing with other people, the map online, chests on the radar and restoring a real save have not been tested (restoring was tried on a test folder).
- **Your save.** What you gain stays in it: emeralds, experience, items. The trainer copies your offline heroes once a day;
  online ones are kept by the game's server.
- **Your game files.** None is changed. The trainer works in the memory of the running game, and gives it back its normal values when you close it.
- **Full screen.** While the trainer is open, the game runs in borderless full screen so that messages and the radar can show over it.
  Your own mode comes back when you close it, and *Settings* can turn this off.
- **Names** of items, creatures and places come from the game, in the game's language.
- **Where things live.** Program: `%LOCALAPPDATA%\Programs\Minecraft Dungeons II Trainer`. Save copies, settings and the copied map: `Trainer Data`, in that same folder.
- **Privacy.** The trainer never connects to the Internet.
- **Left out on purpose:** cosmetics, DLC and anything else that is sold.

## Build

```powershell
powershell -ExecutionPolicy Bypass -File Source\Installateur\construire.ps1
```

You need Windows, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Inno Setup 6.7](https://jrsoftware.org/isdl.php).
The installer, the portable version and their SHA-256 land in `dist`.

```
Source/
  Moteur/        engine: finds the game, reads Unreal Engine's tables, calls the game's own functions
  Mods/          the mods, the packs and the lab
  Interface/     WPF pages, the map, pixel icons and letters, radar, arrow and messages over the game
  Fichiers/      save backups
  Ressources/    the icon, and the survey of chests, golems, storm generators and quests
  Installateur/  installer (Inno Setup) and build script
  Anglais.cs     English translation of the interface
  Essai*.cs      test bench (test build only)
```

Names and comments in the code are in French.

## Licence

Code under the [MIT](LICENSE) licence. The installer includes the [.NET runtime](https://github.com/dotnet/runtime), also under MIT.

This is a fan project, not an official Minecraft product. It is not approved by or associated with Mojang or Microsoft, and contains none of the game's files.

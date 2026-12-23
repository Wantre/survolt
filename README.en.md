<a href="https://wantre.github.io/survolt/en/"><img src="site/public/images/partage.jpg" alt="Survolt: the app's name in front of a planet lighting up"></a>

**Your PC gives everything to what you are doing right now. And every gain is measured, not promised.**

Survolt is a free Windows app that installs in one click and updates itself. Its autopilot watches what you do every second and moves aside whatever gets in your way: in a game, on the web or when the PC chokes. **The app itself only speaks French for now.**

### [Visit the site](https://wantre.github.io/survolt/en/) &nbsp; [Download Survolt.exe](https://github.com/Wantre/survolt/releases/latest/download/Survolt.exe) &nbsp; [Français](README.md)

## Screenshots

| | |
|---|---|
| ![Home: the state of the PC in one word](site/public/images/accueil-1720.webp) | ![Games: real FPS and what holds them back](site/public/images/jeux-1720.webp) |
| ![Renaissance: the PC made like new without turning it off](site/public/images/renaissance-1720.webp) | ![Systems: the Mirage demo](site/public/images/systemes-1720.webp) |
| ![Checkup: twelve areas scored out of 100](site/public/images/sante-1720.webp) | ![Gains: before and after, measured](site/public/images/gains-1720.webp) |

The programs, games and numbers in these pictures are examples.

## Install

1. [Download Survolt.exe](https://github.com/Wantre/survolt/releases/latest/download/Survolt.exe). The same file installs it and runs it.
2. Open it. Windows may say “Windows protected your PC”, because the file has no paid signature. First compare its fingerprint with the one on the [release page](https://github.com/Wantre/survolt/releases/latest):
   ```powershell
   Get-FileHash .\Survolt.exe
   ```
   If it matches, choose “More info”, then “Run anyway”.
3. Click “Installer”. The first time it opens, Survolt examines your PC, times it, applies settings step by step and times it again. Anything that slows it down is undone at once.

Would you rather not install anything? Choose “M'en servir sans installer”: everything then stays in its folder.

**Administrator rights.** They are used to change system settings and read FPS. Once installed, Survolt only asks once: a Windows task then opens it with its rights, in your session only. If you decline, the rest works.

**Updates.** Survolt checks this page four times a day. It downloads the new version, compares its fingerprint with the published one, tries it, then puts it in place while you are idle. If it does not start, the old one comes back on its own. You can turn all of this off in Réglages.

## What it does

| Screen | What it is for |
|---|---|
| Accueil (home) | The state of the PC in one word, four gauges, things to fix |
| Renaissance | The effect of a restart without turning the PC off, measured before and after |
| Systèmes (systems) | The 21 home made systems, a switch for each and a proof when one is possible |
| Jeux (games) | Steam, Epic, GOG, Xbox, Riot, Roblox and Minecraft found automatically, real FPS, per game boost, proof of the gain mid game |
| Optimisations (settings) | 28 Windows settings, each with its effect, its cost and a switch to undo it |
| Applications (apps) | What is running, what starts with Windows, your own rules |
| Internet | Browsers, DNS, page opening times |
| Fichiers (files) | Instant search, cleanup, 100 biggest files |
| Diagnostic (checkup) | Twelve areas scored out of 100, settings applied step by step and timed, a black box of the last 30 days, six repairs |
| Gains | Before and after, overloaded PC, in game |

Shortcuts: `Ctrl + Alt + S` shows or hides Survolt, `Ctrl + Alt + F` shows FPS over the game, `Ctrl + Alt + M` turns Mirage on or off, `Ctrl + F` searches for a file.

## Renaissance

After a few days, a PC gets heavy: File Explorer holds on to leftovers, services take and never give back, Windows gets close to its memory limit. Renaissance renews all of that while your apps stay open. It refuses to start if a file copy is running.

It also repairs a fault Windows never reports: when the dictionary describing files gets damaged, File Explorer no longer shows the free space on drives, sorts downloads badly, and a folder opened from an app does not show up at all. Normally that takes a restart. Survolt brings folder opening back by itself, closing nothing, and Renaissance renews the rest.

The core of Windows and the drivers only start afresh with a real restart.

## The 21 systems

| | | |
|---|---|---|
| Power | **Aiguillage** (switchyard) | The graphics card and the drive serve the game first |
| | **Tremplin** (springboard) | What you open goes first for ten seconds if the PC is loaded |
| | **Boussole** (compass) | Times every core and puts background apps on the slower side |
| | **Chercheur** (researcher) | Tries one lever at a time while you play, and only keeps what is proven |
| | **Réserve** (reserve) | Copies your latest games from a slow drive into free memory |
| Memory | **Digue** (dam) | Grows the page file before Windows refuses memory |
| | **Marée** (tide) | Sleeping apps give their memory back when it runs short |
| | **Fusion** (merge) | Merges identical pieces of memory during your breaks |
| | **Spectres** (ghosts) | Finds the programs and services that never close anything |
| Smoothness | **Métronome** (metronome) | Hidden programs no longer speed up the Windows clock |
| | **Prélude** (prelude) | Learns your habits and readies the next app |
| Pictures | **Mirage** | Shows more pictures than the game computes, and your view follows your hand |
| | **Cadence** | Keeps your screens at their top refresh rate, and can try higher with an NVIDIA card |
| | **Trêve** (truce) | Windows upkeep goes behind the game |
| Guardians | **Sismographe** (seismograph) | Names the culprit behind every micro-freeze |
| | **Écho** (echo) | Tells File Explorer as soon as a download is there |
| | **Vigie** (lookout) | Says when a drive will be full, and what is filling it |
| | **Sonar** | Says whether lag comes from your PC, your router or the Internet |
| | **Souffle** (breath) | Sees the graphics card run a little hotter each week, before it fails |
| | **Douane** (customs) | Announces every new program that starts with Windows |
| | **Ronde** (rounds) | Clears old leftovers and looks after the SSD while you are away |

Mirage and Cadence change what you see, and Ronde deletes old temporary files, so these three stay off until you turn them on. The installer offers you Ronde.

## Mirage

Mirage was rebuilt from scratch in version 3.2. It takes the game's last two true pictures and weaves the missing ones between them: it no longer guesses what comes next, it joins two true things. The world is therefore shown slightly late, by about one game picture: 17 thousandths of a second at 60 pictures a second. Your view does not wait: Mirage learns your mouse and turns the picture as soon as your hand moves.

It also learns the game's lens (wide angle, scope zoom), so nothing bends when you turn your head. A flash, a red veil or a light going out passes smoothly. The weapon, the crosshair and the counters stay put on the screen, and a character you follow with your eyes stays whole. Wherever the two pictures no longer match, it shows the nearest true one instead of a blend.

`Ctrl + Alt + M` turns it on or off mid game, so you can compare. If it costs the game any frames, it lightens up, then turns itself off. Keep it for single player games: an anti-cheat may refuse an overlay.

## What was measured

On an 8 core desktop PC running Windows 11, on 22 and 23 December 2026:

| | Without | With |
|---|---|---|
| Power for the app in use, with two hungry programs behind it | 2,295 M/s | 5,954 M/s |
| Reaction delay, same situation | 51 ms | 25 ms |
| Searching 5.75 million files | over 24.7 s | 11 ms |
| A small test game next to a heavy render | 199 pictures/s | 393 pictures/s |
| Opening a program on a swamped PC | 813 ms | 270 ms |
| Reading 7.9 GB of a game on a hard drive again | 105 s | 1.8 s |

- From one run to the next, the first gap ranged from 2.6 to 3.7 times. It fell to 1.1 times when the PC had room to spare.
- In the background, Survolt uses about 0.2% of the processor and 20 to 60 MB of memory.
- **Mirage**: a small test game running at 60 pictures a second reaches 180 on screen. Jolts in the view drop from 3 pixels to 0.7, and the view follows the hand 19 ms behind, against 41 ms for the game alone. On the site's clip, every picture shown matches the true one at 96%, against 65% when repeating the old one. On four very hectic scenes taken from a real game engine, the share of the picture with a visible flaw is almost halved. At 2560 x 1440 on an RTX 5060, it takes 0.6 ms per game picture and 0.5 ms per added one. When the game already fills the whole graphics card, it computes 4 to 7% fewer pictures, but the screen shows three times as many.
- **Métronome**: no clear difference in the last two runs. The “Prouver” button measures it again on your PC.
- **No FPS gain has been proven on a real commercial game yet.** It depends on the game, the PC and what runs next to it. “Prouver le gain”, on a game's page, gives you the answer on yours.

## What it refuses to do

Turn off the antivirus, updates or processor protections. “Clean” the registry. Flush memory in a loop. Install a home made driver. Inject anything into a game.

Every original value is written down before it changes. “Remettre le PC comme avant”, at the bottom of Optimisations, gives them all back.

## Privacy

No account, no ads, no statistics. Survolt connects in three cases:

- to GitHub, four times a day, to know whether a new version exists. One switch turns that off;
- to your router and a public server (1.1.1.1), to measure the connection during a checkup, and during your games if Sonar is on;
- to the sites and DNS servers you ask it to time.

Your settings and measurements stay on your PC: in your Windows profile (`%LOCALAPPDATA%\Survolt`) if it is installed, otherwise in `Survolt-donnees`, next to the program.

## Known limits

- Really tested on one PC only: a desktop with an AMD processor and an NVIDIA card. The display without an NVIDIA card was checked, but not on a real AMD or Intel card, nor on a laptop. [Your feedback](https://github.com/Wantre/survolt/issues) is precious.
- Mirage 3.2 has been measured on test games and a real game engine, not on commercial games yet. The edge of a weapon may still fray a little during a fast turn, mostly when the game runs at 30 pictures a second.
- Trying a refresh rate above the advertised one has not been done on a real screen yet. Survolt goes back on its own after 15 seconds without an answer.
- The app only speaks French.
- Do not run two optimizers at once: they undo each other.

## Remove it

Installed: uninstall it from Windows' app list. It offers to restore your original settings and erase its data.

Not installed: click “Remettre le PC comme avant”, quit Survolt from its icon near the clock, then delete its folder.

## Build

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). Double-click `Build.bat`, or `Menu.bat` to run the tests too. The engine is in `src/Survolt.Core`, the WPF interface in `src/Survolt.App`, and `python site/construire.py` builds the site.

## License

[MIT](LICENSE). `Survolt.exe` also contains Microsoft's [.NET](https://github.com/dotnet/runtime) and [WPF](https://github.com/dotnet/wpf), under the MIT license. Product names belong to their owners, and Survolt is not affiliated with any of them.

<a href="https://wantre.github.io/survolt/en/"><img src="site/public/images/partage.jpg" alt="Survolt: the app's name in front of a planet lighting up"></a>

**Your PC gives everything to what you are doing right now. And every gain is measured, not promised.**

Survolt is a free, portable Windows app. Its autopilot watches what you do every second and moves aside whatever gets in your way: in a game, on the web or when the PC chokes. **The app itself only speaks French for now.**

### [Visit the site](https://wantre.github.io/survolt/en/) &nbsp; [Download Survolt.exe](https://github.com/Wantre/survolt/releases/latest/download/Survolt.exe) &nbsp; [Français](README.md)

## Screenshots

| | |
|---|---|
| ![Home: the state of the PC in one word](site/public/images/accueil-1720.webp) | ![Games: real FPS and what holds them back](site/public/images/jeux-1720.webp) |
| ![Apps: what is taking the power](site/public/images/applications-1720.webp) | ![Gains: before and after, measured](site/public/images/gains-1720.webp) |

The programs, games and numbers in these pictures are examples.

## Install

1. [Download Survolt.exe](https://github.com/Wantre/survolt/releases/latest/download/Survolt.exe) and put it in a folder of its own, where it keeps its data.
2. Open it. Windows may say “Windows protected your PC”, because the file has no paid signature. First compare its fingerprint with the one on the [release page](https://github.com/Wantre/survolt/releases/latest):
   ```powershell
   Get-FileHash .\Survolt.exe
   ```
   If it matches, choose “More info”, then “Run anyway”.
3. Click “Survolter mon PC”. Restart, then go to Gains and measure again: the real difference shows up.

Windows also asks for administrator rights, to change system settings and read FPS. If you decline, the rest works.

## What it does

| Screen | What it is for |
|---|---|
| Accueil (home) | The state of the PC in one word, four gauges, things to fix |
| Jeux (games) | Steam, Epic, GOG, Xbox, Riot, Roblox and Minecraft found automatically, real FPS, per game boost, proof of the gain mid game |
| Optimisations (settings) | 28 Windows settings, each with its effect, its cost and a switch to undo it |
| Applications (apps) | What is running, what starts with Windows, your own rules |
| Internet | Browsers, DNS, page opening times |
| Fichiers (files) | Instant search, cleanup, 100 biggest files |
| Santé (health) | What slows or damages the PC, with the fix, and six repairs |
| Gains | Before and after, overloaded PC, in game |

Shortcuts: `Ctrl + Alt + S` shows or hides Survolt, `Ctrl + Alt + F` shows FPS over the game, `Ctrl + F` searches for a file.

## What was measured

On an 8 core desktop PC running Windows 11, on 22 December 2026:

| | Without | With |
|---|---|---|
| Power for the app in use, with two hungry programs behind it | 2,295 M/s | 5,954 M/s |
| Reaction delay, same situation | 51 ms | 25 ms |
| Searching 5.75 million files | over 24.7 s | 11 ms |

- From one run to the next, the first gap ranged from 2.6 to 3.7 times. It fell to 1.1 times when the PC had room to spare.
- In the background, Survolt uses 0.06% of the processor and 15 to 39 MB of memory.
- **No FPS gain has been proven yet.** It depends on the game and the PC. “Prouver le gain”, on a game's page, gives you the answer on yours.

## What it refuses to do

Turn off the antivirus, updates or processor protections. “Clean” the registry. Flush memory in a loop. Install a home made driver. Inject anything into a game.

Every original value is written down before it changes. “Remettre le PC comme avant”, at the bottom of Optimisations, gives them all back.

## Privacy

No account, no ads, no statistics. Survolt only connects when you start a measurement, to the sites and DNS servers it times. Your settings and measurements stay in the `Survolt-donnees` folder, next to the program.

## Known limits

- Really tested on one PC only: a desktop with an AMD processor and an NVIDIA card. The display without an NVIDIA card was checked, but not on a real AMD or Intel card, nor on a laptop. [Your feedback](https://github.com/Wantre/survolt/issues) is precious.
- The app only speaks French.
- Do not run two optimizers at once: they undo each other.

## Remove it

Click “Remettre le PC comme avant”, quit Survolt from its icon near the clock, then delete its folder.

## Build

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). Double-click `Build.bat`, or `Menu.bat` to run the tests too. The engine is in `src/Survolt.Core`, the WPF interface in `src/Survolt.App`, and `python site/construire.py` builds the site.

## License

[MIT](LICENSE). `Survolt.exe` also contains Microsoft's [.NET](https://github.com/dotnet/runtime) and [WPF](https://github.com/dotnet/wpf), under the MIT license. Product names belong to their owners, and Survolt is not affiliated with any of them.

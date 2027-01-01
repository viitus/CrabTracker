# CrabTracker

[Português](README.md) · **English**

Free mod for **Everything is Crab** that tracks up to 3 achievements you choose and tells you, right when you evolve, which cards help and which ones ruin the plan.

**[⬇ Download the latest version](https://github.com/viitus/CrabTracker/releases/latest)** · [How to install](#how-to-install) · [How to use](#how-to-use) · [Common problems](#common-problems) · [How to uninstall](#how-to-uninstall)

![Evolution screen with the shark achievement box and a badge saying Carapace blocks Dorsal Fin](docs/imagens/evolution-en.jpg)

## Before you install

- This is a fan-made mod. It is not official or affiliated with Odd Dreams Digital.
- It **only reads** the game. It doesn't unlock achievements, change your run or give any advantage beyond the advice.
- Use mods at your own risk. The game has leaderboards and anti-cheat code, and we don't know how it treats modded runs.
- It works on **64-bit Windows** with the **Steam** version. It was tested on game version **1.3.3** with MelonLoader **0.7.5**, on a single computer.
- The mod follows the game's language: Portuguese when the game is in Brazilian Portuguese, **English in every other language**.
- Advice for affinity, Charm, size, dodge and carcinisation achievements has had little testing in real runs. If a badge looks wrong, [let me know](https://github.com/viitus/CrabTracker/issues).

## How to install

You don't need to know how to code. There are four steps, done only once.

### 1. Install Microsoft .NET 6

It's a Windows component used by the mod loader.

1. Download [.NET Runtime 6.0.36 for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/thank-you/runtime-6.0.36-windows-x64-installer) from Microsoft's website.
2. Open the downloaded file and click **Install**.

Microsoft no longer updates .NET 6, but it's the version MelonLoader requires.

### 2. Install MelonLoader

It's the program that lets the game load mods. It's free and open source.

1. **Close the game.**
2. Download [MelonLoader.Installer.exe](https://github.com/LavaGang/MelonLoader.Installer/releases/latest/download/MelonLoader.Installer.exe) from the official page.
3. Open the installer. Windows may warn you because it doesn't recognise the program. Make sure you downloaded it from the link above before continuing.
4. Click **Everything is Crab** in the list. If it's not there, use **Add Game Manually** and pick `Everything is Crab.exe` in the [game folder](#where-the-game-folder-is).
5. Choose version **0.7.5** and click **Install**.

### 3. Open the game once

1. Open the game from Steam, **while online**.
2. A black window with text opens too. That's normal: it's MelonLoader preparing the game. The first time can take a few minutes.
3. When you reach the main menu, **close the game**.

### 4. Add CrabTracker

1. On the [download page](https://github.com/viitus/CrabTracker/releases/latest), under **Assets**, download the **CrabTracker** file ending in `.zip`. Don't download the ones called "Source code".
2. Right-click the file and choose **Extract All**.
3. Inside the extracted folder there are two folders: `Mods` and `UserData`. Copy both.
4. Open the [game folder](#where-the-game-folder-is) and paste. If Windows asks, agree to merge the folders and replace the files.

It should end up like this:

```text
Everything is Crab
├── Everything is Crab.exe
├── MelonLoader
├── Mods
│   └── CrabTracker.dll
└── UserData
    └── CrabTracker
        └── recipes.json
```

Open the game and press **F8**. If the achievement list appears, it worked.

### Where the game folder is

In Steam, right-click **Everything is Crab** > **Manage** > **Browse local files**.

## How to use

1. Press **F8** and click the achievement you want to track. Click it again to remove it. The tracked ones are shown to the left of the list. Hover over an achievement to see its full box on the right, even without tracking it. Scroll with the mouse wheel or by dragging the bar, and close with F8. During a run, the ones that don't count in it (in Endless, for example) are greyed out; you can still track them for another run. The **Show only valid ones** button, at the top of the list, hides the ones already done, the ones in conflict with those you track and the ones not possible right now, including those that need something you haven't unlocked in the game yet.
2. A star marks achievements that have advice, and a blue trophy marks the ones that also exist on Steam. For the others, the box shows the description and progress.
3. Play as usual. The advice appears by itself. The chosen achievement also shows in the corner of the main menu. While you play, the box only shows the goals. On the pause screen, at points of interest (such as the Oasis) and on the evolution and specialization screens it grows to also show the conditions (for example, whether you need to win the run) and a list of optional evolutions that help.
4. To stop, press F8 and choose **None**.

### Several achievements at once

You can pick **up to 3** achievements to try in the same run. The ones that can't go together are greyed out in the list and can't be picked. Hover to see why, for example: "Conflicts with Zen: one needs you to deal damage and the other forbids it". If one only makes the other harder, the mod warns you and lets you decide.

The counter next to the name follows the goal live, starting from zero: charmed Turtoids (0/10), different mushrooms, Size, Dodge, damage this run and more. When an achievement has a limit, it is shown too, such as **85%, max 50%**. Some goals have no number in the game and show no counter.

With two or three picked, the box shows one line per achievement while you play, and each one's goals when you choose an evolution. A card's badge shows the most serious advice and the achievement's name, such as **HURTS: Zen**. If the advice applies to more than one, the names are shown together, such as **HELPS: Zen, Frens**. When they do not all fit, a "+1" counts the missing ones.

![Achievement list opened with F8](docs/imagens/list-en.jpg)

### During a run

| Badge on the card | What it means |
|---|---|
| **NEEDED** | It's a piece of the achievement. For Hardheaded, it's the card with the DNA icon. |
| **PREREQUISITE** | It unlocks a piece of the achievement, directly or in more than one step. |
| **BLOCKS** | It rules out a piece of the achievement. Avoid it. |
| **HELPS** | It makes things easier, but isn't required. |
| **HURTS** | It works against you, without ruling anything out. |

A card with no badge doesn't affect the achievement, as far as the mod knows. Badges also disappear once the achievement is unlocked or no longer possible this run.

The box in the top-right corner shows what you have and what's missing. When you choose an evolution, if a piece depends on others, the **First** line shows the way: "First: Arms or Tentacles 3, then Pincer". When a game tooltip uses the same spot, the box shrinks and moves below it. It hides on screens that fill that corner, such as the character screen, the codex and the end of the run.

### Before a run

On the Pressure, Challenge and genetic screens, the mod tells you what the achievement requires. The badges are **NEEDED**, **HELPS**, **HURTS** and **IMPOSSIBLE**. Hover over an option to see why.

**Check the mode.** Each achievement can only be unlocked in certain modes: most count in Pressure runs and don't count in Challenges. The mod reads this from the game and shows it in the F8 list, on the setup screens and, if you're already in the wrong mode, in the box during the run. In the game's codex, it's the line at the bottom of each achievement.

![Genetics screen: Vegan hurts and Expert helps the shark achievement](docs/imagens/genetics-en.jpg)

![Challenge screen, game in Portuguese: every Challenge is marked impossible, because the shark achievement doesn't count in Challenges](docs/imagens/desafios.jpg)

## Common problems

**The game won't open after installing MelonLoader.** Check that you installed the **x64** version of .NET 6 (step 1). If it still fails, [uninstall](#how-to-uninstall) to go back to the original game.

**The game opens, but F8 does nothing.** Check that `CrabTracker.dll` is in `Mods`, not inside another folder. On laptops, try **Fn + F8**. Wait for the main menu to load.

**The list opens, but there are no stars or badges.** The `recipes.json` file is missing. It should be in `UserData\CrabTracker`.

**The mod stopped working after a game update.** Updates can break mods. Check here for a new version. Until then, delete `Mods\CrabTracker.dll`.

**The box is in a bad spot.** Close the game, open `UserData\CrabTracker\config.json` in Notepad and change `BoxRight` (distance from the right) and `BoxTop` (distance from the top). The file appears after you choose an achievement. In these units, the whole screen is 480 x 270.

**Something else.** [Open an issue](https://github.com/viitus/CrabTracker/issues) describing what happened and attach `MelonLoader\Latest.log` from the game folder. The file may contain your Windows username; remove it from the text if you prefer.

## How to update

Close the game, download the new `.zip` and repeat step 4. Your chosen achievement is kept.

## How to uninstall

**Only CrabTracker:** with the game closed, delete `Mods\CrabTracker.dll` and the `UserData\CrabTracker` folder.

**Everything, back to the original game:** with the game closed, delete the `MelonLoader`, `Mods`, `Plugins`, `UserData` and `UserLibs` folders from the game folder, plus the `winhttp.dll` file (or `version.dll`, depending on the MelonLoader version). This also removes any other mods. Then, in Steam, use **Properties** > **Installed Files** > **Verify integrity of game files**.

## Licence

The code is under the [MIT licence](LICENSE). Everything is Crab, its names, text and images belong to Odd Dreams Digital.

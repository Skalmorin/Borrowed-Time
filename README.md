# Borrowed Time - Permadeath with Lives (7 Days to Die V3.5)

When the world's **Death Penalty** is **Permanent Death**, each character gets spare lives first.

- Dying with a spare life spends it. You take a lighter vanilla penalty (set in `settings.xml`) instead of the wipe.
- Dying with **0** spare lives is a normal vanilla permadeath. The new character starts with a fresh set of lives.
- **Surviving a blood moon** earns a life back, up to `MaxLives`. At the cap you get a skill point instead (`SkillPointsAtMaxLives`). "Surviving" uses vanilla's own rule, the same one the blood-moon challenge uses: you must be **in the game at dusk** on horde night and **alive at dawn**.
- With any other Death Penalty setting, the mod does nothing.
- **Settings:** with the **Gears** mod installed, everything is adjustable in-game as **world settings**. The host picks them when creating or continuing a world, they're saved with that world, and every client that joins gets the host's values. Without Gears, `settings.xml` is used.

## Install

1. Download the release zip and extract it into your `Mods` folder, so you get `Mods/BorrowedTime/ModInfo.xml`.
2. Launch the game with **EAC off** (the mod contains a DLL).
3. Create a world with **Death Penalty: Permanent Death**.
4. In multiplayer, **every player and the server** need the mod: vanilla applies death penalties on each player's own machine.

Optional: install **Gears** to change the settings in-game. Without it, edit `Mods/BorrowedTime/settings.xml`.

Console: `lives` shows your spare lives and the active settings.

## Settings

| Setting | Default | Meaning |
|---|---|---|
| Starting Lives | 2 | Spare lives a new character starts with, and after a real permadeath |
| Max Lives | 5 | Most you can bank. 0 = no cap |
| Blood Moon Reward | Add Lives | Add Lives: +Lives Per Blood Moon. Refill: back up to Max Lives (or Starting Lives if Max Lives is 0) |
| Lives Per Blood Moon | 1 | Used with Add Lives |
| Skill Points At Max Lives | 1 | Per blood-moon life that would go over the cap (Refill: once, if you were already full). 0 = off |
| Spared Death Penalty | Injured | None / XP Penalty / Injured. Applied instead of the wipe |

The blood moon reward works with any Blood Moon Frequency. It's driven by vanilla's own blood moon window (dusk on horde day until dawn), not by day numbers, so with a horde every night each night counts separately. With Blood Moon Frequency set to Disabled, no lives are ever earned back.

## How it works (verified against Assembly-CSharp, V3.5.0 b16)

| What | Where in vanilla | What the mod does |
|---|---|---|
| Death penalty | `EntityPlayer.HandleClientDeath` runs the game event `game_on_death_permanent` | Prefix on `GameEventManager.HandleAction` renames it to `game_on_death_injured` (or `_default` / `_none`) while you have lives |
| Respawn penalty | `PlayerMoveController.updateRespawn` runs `game_on_respawn_permanent` | Same rename, for the respawn that follows a spared death |
| Horde-night survival | `World.WorldEventUpdateTime` sets `BloodMoonParticipation` at dusk, `OnEntityDeath` clears it, and dawn calls `QuestEventManager.BloodMoonSurvived()` | Postfix on `BloodMoonSurvived` adds a life |
| Storage | — | cvars on the player: `$borrowedtime_lives`, `borrowedtime_init`, `borrowedtime_pending` (saved with the character) |
| Counter on screen | — | Buff `buffBorrowedTimeCounter` (`Mod/Config/buffs.xml`): an icon with the number: green at 2+, orange at 1, red and blinking at 0 (three buff copies, one per color, swapped by the core). No XUi edits, so it works with any HUD mod that shows buffs |

The vanilla sequences are in `Data/Config/gameevents.xml`. `game_on_death_permanent` is the one that runs `ResetPlayerData` and `ResetMap`.

## Layout

```
BorrowedTime.sln
Directory.Build.props        <- GameDir lives here. Change it if your Steam library is elsewhere.
Mod/ModInfo.xml, settings.xml
Mod/ModSettings.xml          <- Gears world settings (labels in Config/Localization.csv)
package.ps1                  <- builds the release zip (dist/BorrowedTime-<version>.zip)
Mod/Config/buffs.xml, Localization.csv   <- the counter buff (reload live with DevLink: modreloadxml buffs / modreloadloc)
src/BorrowedTime.Core/           <- ALL the logic. Builds to Mods/BorrowedTime/Reloadable/BorrowedTimeCore.dll
src/BorrowedTime.Root/           <- what the game loads. Builds to Mods/BorrowedTime/BorrowedTime.dll
```

The two DLLs exist because of Hot Reload's rules:
- **The core** holds the logic and Harmony patches. Hot Reload reloads it live.
- **The root** has the `lives` console command, which the game only finds in DLLs it loaded itself. It also boots the core when Hot Reload isn't installed (a normal player install).

Edit the core freely without restarting. Edits to the root need a game restart.

## Build from source

Mod ID: `BorrowedTime` (ModInfo `Name`, the `Mods/BorrowedTime` folder, `modreload BorrowedTime`). Don't rename it after release: Gears saves world settings in each save under this ID.

Requirements:
- 7 Days to Die V3.5 installed. The build compiles against the game's own DLLs; no game files are in this repo.
- The .NET SDK (or Visual Studio / Rider).
- `GearsAPI.dll`: install **Gears** in the game's `Mods` folder (the build uses `Mods/00000-Gears/GearsAPI.dll`), or put a copy at `lib/GearsAPI.dll`. Rebuild when Gears updates, so the shipped copy matches.
- If the game isn't in the default Steam folder, set `GameDir` in `Directory.Build.props` or pass `-p:GameDir=...`.

Open `BorrowedTime.sln` in Visual Studio / Rider and build, or run:

```
dotnet build BorrowedTime.sln
```

The build writes straight into `<GameDir>\Mods\BorrowedTime\`. It compiles against the game's own DLLs (`7DaysToDie_Data\Managed` and `Mods\0_TFP_Harmony\0Harmony.dll`), so you don't need a .NET Framework developer pack or any NuGet packages. `settings.xml` is copied only if one isn't there yet, so your in-game edits are kept.

If Windows refuses to write into Program Files, build to a temp folder with `dotnet build -p:ModOutDir=C:\temp\BorrowedTime` and copy it into `Mods` yourself.

**Release zip:** run `.\package.ps1` (add `-IncludePdb` to keep debug symbols). It builds into `dist\` instead of your Mods folder, so the zip always has the default `settings.xml`, and writes `dist\BorrowedTime-<version>.zip` with a single `BorrowedTime` folder inside.

## Test plan (EAC off, single-player world, Death Penalty = Permanent Death)

1. **Loads:** `Player.log` shows `[BorrowedTime] Core booted.` Typing `lives` in the console (F1) shows `Spare lives: 2 / 5 (Permanent Death is on...)` and `Counter buff shown: buffBorrowedTimeCounter`. A green **Spare Lives** icon with a 2 is in your buff list.
2. **Spared death:** `kill <your name>`. You should get the tooltip "You lost a life. 1 spare life left.", respawn with your skills, map and inventory intact, and the Injured penalty applied. `lives` shows 1.
3. **Last spare:** `lives set 0`, then `kill <your name>`. This should be a real permadeath: character reset, then the tooltip "New character: 2 spare lives."
4. **Blood moon:** `lives set 1`. Then `settime <horde day> 21 50` and let the clock pass dusk. `lives` should show `participation right now: True`. Then `settime <horde day + 1> 3 55` and let it pass dawn. You should get "+1", and `lives` shows 2.
5. **Dying during the horde earns nothing:** repeat step 4, but `kill <your name>` after dusk. You lose a life at death and get nothing at dawn.
6. **Hot reload:** change a tooltip string in `Lives.cs`, `dotnet build`, then type `modreload BorrowedTime`. The next tooltip uses the new text.
7. **Counter:** `lives set 1` turns the icon orange, and `lives set 0` turns it red and blinking. Load a world with a different Death Penalty and the icon should disappear.
8. **Max-lives reward:** `lives set 5`, then pass dusk and dawn as in step 4. You should get "Lives are maxed at 5, so +1 skill point instead", and your skill points go up by 1.
9. **Gears:** install Gears, then create a new world: the **Borrowed Time** category is in its world settings. Set Starting Lives to 4, and after spawning `lives` shows 4 and `[from Gears world settings]`. Set Blood Moon Reward to Refill, use `lives set 1`, and survive a horde: you go back to Max Lives.
10. **Without Gears:** remove Gears and load again. The log shows no errors, and `lives` reports `[from settings.xml]`.

Useful while testing: `cvar get $borrowedtime_lives`, `lives add 3`, `lives reload` (re-reads settings.xml).

## Known gaps / next steps

- **Multiplayer:** decisions are made on the player's own machine (that's where vanilla runs the penalty). With Gears, every client gets the host's world settings. Without Gears, each client reads its own `settings.xml`, so give everyone the same file. Test on a dedicated server before trusting it there.
- **Spawn screen:** under Permanent Death, vanilla makes one spawn-screen button use a fresh random spawn (`XUiC_SpawnSelectionWindow`). After a spared death you may get that instead of "near death". Check this in step 2.
- **Counter icon:** it uses the vanilla sprite `ui_game_symbol_healing_factor`. Change `icon=` in `Mod/Config/buffs.xml` if you'd like another (the sprite list is in `claude-code/reference/xui-uiatlas-sprites.csv`).
- **GearsAPI.dll:** shipped inside the release zip next to `BorrowedTime.dll` (the Gears docs' optional-dependency setup), but kept out of this repo because the Gears repo shows no license.
- **Before publishing:** remove Hot Reload/DevLink from your own install to test the player path (the root DLL boots the core itself).

## AI disclosure

This mod was built with an AI assistant (Anthropic's Claude), which wrote most of the code: the C# in `src/`, the XML in `Mod/`, and this README. The author designed the mod, directed the work, and tested every feature in-game. Engine hooks were traced in the game's own code, not guessed (see "How it works"). Bug reports are welcome on the GitHub issues page.

## License

MIT. See `LICENSE`.

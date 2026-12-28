# Nachtua offline checks

Run `./tools/NachtuaOffline/Run.ps1` in PowerShell from the repository root. The default paths use this PC's .NET 10 SDK, pre-archive Scripts backup and saved ownership file. The SDK builds the runner locally with no package downloads. Use `./tools/NachtuaOffline/SelfTest.ps1` for just the controls. Both commands fail on build errors or broken checks.

## Nachtborn assembly loading

Run the following check against an installed or staged Scripts directory after editing includes.

~~~powershell
./tools/NachtuaOffline/Run.ps1 -LoadCheck -Backup "$env:APPDATA/VibeSkua/Scripts"
~~~

This check compiles each dependency separately using its filename as the assembly name. It loads each Nachtborn dependency graph into a fresh .NET load context and fails on duplicate assembly names, missing references or compiler errors. It does not instantiate scripts, call the game or read the client DLL cache. Use -SelfTest separately to exercise the planner and queue.

## Isolation

The runner reads script text from a backup and overlays the workspace NachtsUltras sources in memory. It excludes the archived ClassSkillScanner. The backup is a fixed baseline, not a live view. To compare a newer snapshot pass `-Backup` with the directory containing CoreBots.cs and NachtsUltras. A file absent from the overlay still comes from the backup. The runner reads ClassOwnership.json once per audit and uses the same bytes for both runs. Supply `-Ownership` to use a saved copy. No private roster file is copied into this project.

Skua assemblies supply compiler metadata only. Nothing launches a client, invokes ScriptMain, loads game plugins or calls a game API. The only executed planner code consists of selected calculation methods and the preset table extracted from trusted local C# sources. This is not a sandbox for untrusted scripts. The runner never uses the live script cache, party signals, option writers or global mutexes. Build output and reports stay under this directory.

## What the results mean

- The missing include and ambiguous Timer controls must fail as expected. The qualified timer must pass. Planner controls exercise order changes, aliases, overlapping ownership, duplicates, missing scans and backtracking.
- Roslyn checks each active NachtsUltras C# root with its recursive include set, Windows reference packs and the imports from Skua.Core/AppStartup/Services.cs. Identical graphs reuse diagnostics. The game client's per-file assembly loading and live behavior remain untested.
- Scheduling runs WeeklyCarry.MakePlan with synthetic clear masks, starting with four mains and proceeding through each target. Both lists come from the default options in 0CarryUltrasNacht.cs. Edited UI settings are outside the simulation.
- The matrix uses AssignOwnedRoles for an exact four-way match across the built-in table plus HARDcarry. It does not simulate actual combat, AUTO scoring, equipment, purchases or class substitutions. The Oracle exclusion check inspects AUTO's call site. Short names and known variants are specified in Planner.cs. In particular, the Drakath PCM seat means Paladin Chronomancer as used in the fight script.
- In `results/backup.json` and `results/workspace.json`, each row's `byTarget` follows the configured target order. Each four-character string marks which lineups work when omitting one main at a time in pool order. The first digit omits the mandatory lead and is diagnostic only. The last three digits cover the usual 3+1 policy. A zero means no exact match in this snapshot. It is not a failed unit test.
- A missing Forge snapshot means unknown progress. Class ownership alone cannot establish combat readiness. Review the warnings, missing scans and per-preset results before making changes.

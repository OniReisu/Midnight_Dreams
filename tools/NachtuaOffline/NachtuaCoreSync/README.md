# NachtuaCore update service

The task named **NachtuaCore - Sync installed core** runs for the current user at sign-in and every two minutes while signed in. It reads the installed Skua files only. No separate download, game login, client restart or GitHub credential is needed. Changes take effect on the next script load. The updater does not change Skua's update preferences.

| Installed source under Scripts | Managed file under Scripts |
|---|---|
| CoreBots.cs | NachtuaCore/NachtuaCore.cs |
| CoreStory.cs | NachtuaCore/NachtuaStory.cs |

The files in NachtuaCore/Includes remain snapshots. Ordinary NachtUltras scripts such as Kezeroth continue to use the stock core. The working copy in the development project is separate. Edit the installed private files when making a local change that should be part of the next merge. Include those files in future releases to avoid downgrades.

## How it works

The updater compares the installed stock files with the last accepted stock files. Reinstalling identical content is a no-op. When the stock content changes, Git performs a three-way merge for each file using the current private edits and the previous stock version as a common base. The updater checks the 12 recovery call sites and the isolated include paths. A temporary copy must compile and load the Nachtborn and Army entry points against the installed Skua assemblies before publication. This check cannot prove that changed game logic works in combat.

The service checks for concurrent edits before publishing. A backup contains both private versions and both stock baselines. Replacement is atomic per file. If the second write fails, the service rolls back the first. A transaction interrupted by process exit is recovered on the next run. If the private files have been edited since the interruption, it stops for review.

## Status and recovery

The service directory is `%LOCALAPPDATA%\NachtuaCoreSync`. Open `status.json` for the last validation or change. An unchanged poll does not rewrite it. Task Scheduler shows each invocation. History is in `history.jsonl`. A conflict or a compiler failure leaves the working files in place. A review folder contains the original inputs and either a merge comparison or a compiler log. A new input triggers another attempt. For an overlapping change, review all three versions and reconcile the overlapping section in the private file before retrying. Never copy conflict markers into a live script.

- To retry and validate now, run `python -I -B "$env:LOCALAPPDATA\NachtuaCoreSync\sync.py" --verify` in PowerShell.
- To pause or resume, disable or enable **NachtuaCore - Sync installed core** in Windows Task Scheduler.
- To roll back, disable the task first. Restore the private files in the backup's `before` directory to `Scripts\NachtuaCore`. Restore `before.zip` as `accepted.zip` in the service directory. Review the upstream difference before re-enabling.
- Keep `accepted.zip` and the backups. If an upstream update adds another dependency or makes a recovery hook obsolete, review that change before accepting it. A full reset of the Scripts directory can delete custom scripts and requires a restore.

## Installation and development

The runtime uses Python 3, Git for Windows, the local Nachtua .NET SDK and the installed client assemblies. The validator is copied during installation. It does not rely on the development folder afterwards. Run the following from the Midnight_Dreams project root after building the offline tools. A new installation requires a verified pair of upstream and private files. Reinstalling retains the previous accepted baseline.

```powershell
python -B tools/NachtuaOffline/NachtuaCoreSync/install.py
python -I -B "$env:LOCALAPPDATA\NachtuaCoreSync\sync.py" --verify
python -B tools/NachtuaOffline/NachtuaCoreSync/test_sync.py
& ./tools/NachtuaOffline/NachtuaCoreSync/EnableSync.ps1
```

When regenerating the separate private includes with BuildNachtuaCore.py, pass the installed NachtuaCore directory with `--pinned` to keep the current managed files. Generate into a separate directory and run the offline checks on a copy before deployment.

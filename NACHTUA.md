# Nachtua source snapshot

Pair with OniReisu/Scripts on nachtua/army-20261228. This is source, not an installer. The shared coordinator and Forge readiness types are included in Shared. Test fixtures use synthetic aliases. Keep profiles, runtime settings, game logs and local update baselines outside Git.

For client updates, fetch NinjaXz/VibeSkua main into a temporary integration branch from this snapshot. Resolve conflicts and review application identity, update URLs, recovery, account persistence and the Army queue before building both Windows projects and running tests. Publish only reviewed packages from OniReisu/Midnight_Dreams. Do not install an upstream package over customized binaries.

Scripts continue to use the auqw/Scripts Skua catalogue. The protected updater in tools/NachtuaOffline/NachtuaCoreSync needs an existing configured installation with trusted stock and accepted snapshots, Python and the offline validator. Keep the entire local sync directory when backing up. A missing helper or unknown baseline requires review. Inspect preview before applying. Changes to upstream scripts are staged and validated before replacement. Archived paths stay excluded while absent.

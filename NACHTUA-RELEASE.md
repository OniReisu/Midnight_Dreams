# Nachtua 2.1.7 for Windows x64

The first Nachtua release includes the Army Queue live dashboard, recovery controls, per-skill cooldown monitoring, saved-account protection and the latest merged upstream option profiles.

## Installation

Back up your existing roaming VibeSkua directory first. Close existing clients and Manager before installing. The Nachtua package has its own application identity and reads the existing roaming VibeSkua data directory. Avoid running both installations against the same profile.

For the companion scripts and private roster template, see [OniReisu/Scripts](https://github.com/OniReisu/Scripts/tree/Skua). Existing users should retain their private options and protected updater baselines. The protected script updater requires a separately configured local NachtuaCoreSync service. A clean install does not provision this service.

Validation covered local builds, recovery policy, settings persistence, cooldowns, and script compilation. Live gameplay and installation over an existing environment have not been tested.

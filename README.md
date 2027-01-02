# Project Tsunami — The Last Castoff’s Toolkit 6.0.0

**The Mad Engineer** · Windows x64 Mono · [Download 6.0.0](https://github.com/TheMadEngineer01/Project-Tsunami/releases/tag/v6.0.0)

Choose your game and one loader layout. Each game has its own download. **Keep the original ZIP outside your game folder.** The files at the root of the archive are alternatives. Use the installation guide to select the right files.

| Game and download | Guide | BepInEx / UMM | Open the Toolkit |
|---|---|---|---|
| [Torment: Tides of Numenera](https://github.com/TheMadEngineer01/Project-Tsunami/releases/download/v6.0.0/Infinity-Toolkit-6.0.0-Torment.zip) | [Setup](https://github.com/TheMadEngineer01/Project-Tsunami/blob/v6.0.0/Infinity/6.0.0/Guides/Torment.md) | 5.4.23.5 / 0.33.4 | Ctrl + F7 · Ctrl + F10 on BepInEx alone · Ctrl + Alt + F9 on UMM or coexistence |

### The Last Castoff’s Toolkit

Use the Castoff desk to inspect companions, inventory, story and world state. Start with the optional first-playthrough settings to keep gameplay overrides disabled. The platform achievement page appears on Steam only.

The Last Castoff offers two explicit presets. First keeps gameplay overrides and diagnostics off. Standard enables expanded gameplay and local diagnostics. The achievement page is specific to Steam.

## Install or upgrade

1. Make a separate save, exit the game and back up existing mod files, settings, profiles and loader configuration.
2. Download the game's ZIP and [SHA256SUMS.txt](https://github.com/TheMadEngineer01/Project-Tsunami/releases/download/v6.0.0/SHA256SUMS.txt). Compare the ZIP with its entry using Get-FileHash -Algorithm SHA256 in PowerShell.
3. Read START-HERE.md. Supply the listed external loaders separately. Choose BepInEx, Unity Mod Manager (UMM) or Coexistence. Keep one active host and one Harmony provider.
4. Use Install.tsv for manual placement or use the [optional offline staging helper](https://github.com/TheMadEngineer01/Project-Tsunami/releases/download/v6.0.0/Stage-Infinity.py) with Python 3.10 or newer. For Torment: Tides of Numenera, a fresh BepInEx stage uses the following command.

    python Stage-Infinity.py Infinity-Toolkit-6.0.0-Torment.zip BepInEx NewStage --first

The helper creates a new folder. Apply the guide’s setup steps separately, preserve personal settings and add any pairing marker last. Confirm that one Toolkit opens before loading a save. For rollback, remove the marker first and restore the prior files, settings and pre-edit save together.

## Shared controls

Use Ctrl + F7 for Infinity. Press Down to reach Infinity features, Right to enter the selected page and Left to return. Use Ctrl + Shift + Home for recovery. The narration controls use Windows voices. Support for store services depends on the running game and account.

For Torment, add --first for a new profile with gameplay overrides disabled or --standard for the expanded defaults with local diagnostics. Preserve existing configurations.

## Source and notices

- [Torment: Tides of Numenera · corresponding source](https://github.com/TheMadEngineer01/Project-Tsunami/releases/download/v6.0.0/Infinity-Toolkit-6.0.0-Torment-Source.zip)

Use the named distribution ZIP for installation. GitHub’s automatic source snapshots contain repository files. Each title retains its own license, third-party notices and credits.

## Earlier versions

The current 6.0.0 material is under [Infinity/6.0.0](https://github.com/TheMadEngineer01/Project-Tsunami/tree/v6.0.0/Infinity/6.0.0). The original project tree documents the [5.1.0 release](https://github.com/TheMadEngineer01/Project-Tsunami/tree/v5.1.0).

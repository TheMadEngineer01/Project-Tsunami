# Project Tsunami 5.1.0 · Installation and recovery

**Torment: Tides of Numenera 1.1.0** · Windows x64 Mono · GOG and Steam · The Mad Engineer

Choose **one** installer from the table below. [Verify its checksum](SOURCE.md) before extracting it. The coexistence archive already contains the full Tsunami mod and its bridge. Installing both standalone archives together can prevent startup.

| Use case | Archive | External downloads |
| --- | --- | --- |
| BepInEx only | `Project-Tsunami-5.1.0-BepInEx.zip` | BepInEx 5.4.23.5 Windows x64 Mono |
| Unity Mod Manager only | `Project-Tsunami-5.1.0-Unity-Mod-Manager.zip` | Unity Mod Manager (UMM) 0.33.4 |
| Both loaders | `Project-Tsunami-5.1.0-Coexistence.zip` | Both versions above |

Get the required loader archives from [BepInEx 5.4.23.5](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5) or [Unity Mod Manager](https://www.nexusmods.com/site/mods/21). For coexistence, get both. Check the versions above and the [loader hashes](COMPATIBILITY.md) before proceeding. The Tsunami downloads supply the mod and applicable setup files. You can perform the installation with an archive extractor and a text editor. No scripts or changes to the game's own assemblies are needed.

## Verify your edition

Use the [release checksums](SOURCE.md) to identify the package. All three editions use `ProjectTsunami.Runtime.dll` with SHA-256 `E9390B366CED8872B515CC58317E3C2D6E64EFF9FFA093464B739D7E63BA8F0F`. Look under `BepInEx/plugins/ProjectTsunami/` for BepInEx alone, or `Mods/ProjectTsunami/` for Unity Mod Manager and Coexistence. Keep the runtime, translations and any bridge marker together.

In a loaded game, check for **Story → Allow both Wayward quests**. It starts off. Back up your settings and make a separate save before enabling it. See the [Wayward instructions](USER-GUIDE.md#allow-both-wayward-quests).

## Before you copy anything

**Moving an existing 2.0 profile?** Before closing the working installation, choose **Profiles → Export**. Keep the exported file and a copy of your settings outside the game. For 1.0.2, back up `ProjectTsunami.settings` and follow **Keeping 1.0.2 settings** below. Start with fresh module files.

1. Exit the game and close both loader installers. Find **the folder containing `TidesOfNumenera.exe`**. This is the game root throughout these instructions. Steam places the executable inside `WIN`. If you use a shortcut, set its **Start in** folder to the game root.
2. Keep an independent manual save and a copy of your saves outside the game folders. **Keep saves with an expanded party for use with a compatible party limit.** Before disabling party expansion or lowering the limit, return to a compatible roster in game and make another separate save. Use an untouched earlier save if that is impossible.
3. Back up any existing `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, loader settings, mod files and profiles outside the game root. Include the existing `BepInEx`, `Mods` and `TidesOfNumenera_Data/Managed/UnityModManager` folders if present. Record which files were absent. Keep unrelated mods and their settings intact.
4. Extract the chosen Tsunami ZIP **to a temporary folder**. In that folder, `Project-Tsunami/Setup/` contains the applicable setup files. Copy only the files specified below. Avoid adding a second nested `BepInEx` or `Mods` folder. Show hidden files and filename extensions in your file manager.
5. If you are upgrading or switching packages, follow **Upgrade or switch packages** below before installing. A leftover bridge file or marker will block either standalone package.

## A. BepInEx only

1. Install the contents of the official `BepInEx_win_x64_5.4.23.5.zip` at the game root. Keep the stock `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version` and the complete `BepInEx/core` folder together. The active HarmonyX provider is `BepInEx/core/0Harmony.dll` version 2.9.0.0.
2. Set up the preloader **before first launch**. If `BepInEx/config/BepInEx.cfg` is absent, create the config folder and copy `Project-Tsunami/Setup/SteamPreloader.cfg` there as `BepInEx.cfg`. If the file exists, preserve its other sections and set the following entries once in the indicated section. Use these values on both storefronts.

   ```ini
   [Preloader.Entrypoint]
   Assembly = UnityEngine.dll
   Type = MonoBehaviour
   Method = .cctor
   ```

3. Merge the **Tsunami archive's** `BepInEx` folder into the game root. Confirm that `BepInEx/plugins/ProjectTsunami/` contains the BepInEx adapter, shared runtime and `Localization`. The four module configuration files belong in `BepInEx/config/`.
4. Continue to **Check startup**.

## B. Unity Mod Manager only

Use **DoorstopProxy** routing. The manual steps below establish it without running a patcher. Avoid the UMM Assembly installation option, which changes game assemblies.

1. Extract the original UMM 0.33.4 download outside the game. Open its `UnityModManagerInstaller` folder. Create `TidesOfNumenera_Data/Managed/UnityModManager/` in the game root if absent. This is the **manager folder**.
2. Copy the following files, preserving the exact filenames. Use the legacy `Harmony/2.2` file. The top-level UMM Harmony library targets a different runtime.

   | Source | Destination |
   | --- | --- |
   | UMM `UnityModManager.dll` and `dnlib.dll` | Manager folder |
   | UMM `Harmony/2.2/0Harmony.dll` | Manager folder as `0Harmony.dll` |
   | Tsunami `Project-Tsunami/Setup/Config.xml` | Manager folder as `Config.xml` |
   | UMM `winhttp_x64.dll` | Game root as `winhttp.dll` |
   | Tsunami `Project-Tsunami/Setup/doorstop_config.ini` | Game root as `doorstop_config.ini` |

3. Copy the Tsunami archive's `Mods` folder into the game root. Confirm that `Mods/ProjectTsunami/` contains `Info.json`, the UMM adapter, shared runtime, `Config` and `Localization`. Enable Project Tsunami in UMM if it was previously disabled, then restart the game.
4. Continue to **Check startup**.

## C. BepInEx and UMM together

The bridge starts UMM through BepInEx. **BepInEx owns the root proxy and HarmonyX. UMM hosts Tsunami.** Use the coexistence ZIP alone. Keep the standalone BepInEx Tsunami plugin out of `BepInEx/plugins/`.

1. Choose the order matching your setup. Keep the game closed until the full sequence is complete.
   - **BepInEx first or neither installed.** Complete steps A1–A2 using the coexistence archive's preloader template. Create the manager folder as in B1. From the UMM download, copy only `UnityModManager.dll` and `dnlib.dll` into the manager folder. Keep BepInEx's root files in place.
   - **UMM first.** Keep UMM's original `UnityModManager.dll` and `dnlib.dll` in the manager folder. Move its `0Harmony.dll` to your backup outside the game. Install or restore the original BepInEx files and preloader settings as in A1–A2. Ensure all three root files belong to BepInEx, including the hidden `.doorstop_version`.
2. Copy the coexistence archive's `Project-Tsunami/Setup/Config.xml` to the manager folder. Use the supplied file unchanged. Reformatting XML, changing line endings or regenerating it can invalidate the bridge's file check.
3. Confirm that `BepInEx/core/0Harmony.dll` is present and the manager folder contains **no** `0Harmony.dll`. Remove any previous standalone Tsunami plugin from loader discovery by moving its folder to your backup. Check that no other root proxy is active. If another mod relies on a conflicting loader, stop and use a compatible standalone arrangement.
4. Copy `Mods/ProjectTsunami/` and `BepInEx/plugins/ProjectTsunamiBridge/` from the coexistence archive to the matching locations under the game root. Leave `Info.json` and the DLLs unchanged.
5. **Copy `BepInEx/config/org.jecs.projecttsunami.coexistence.enabled` last.** Use the file from this exact ZIP. An empty file or an older marker will fail the check. Recheck the root routing and shared HarmonyX after any loader update.

## Check startup

Launch from your usual storefront. At the main menu, use your saved shortcut or the default for your installation.

| Installation | Open the Toolkit | Open UMM |
| --- | --- | --- |
| A · BepInEx alone | **Ctrl+F10** | UMM is absent |
| B · Unity Mod Manager alone | **Ctrl+Alt+F9** | **Ctrl+F10** |
| C · Coexistence | **Ctrl+Alt+F9** | **Ctrl+F10** |

Use **left Alt** for the Toolkit shortcut. You can also press **both controller bumpers together**. For emergency access, leave text entry and press **Ctrl+Shift+F10**. Confirm that one Toolkit panel opens, close it, then try a separate compatible save. Relaunch once to check that your settings persist.

If startup fails, check `BepInEx/LogOutput.log` for BepInEx and the manager folder's `Log.txt` for UMM. In coexistence mode, look for `TSUNAMI_BRIDGE_READY` in BepInEx and `TSUNAMI_LOADER_READY` with `loader=Coexistence` in UMM. The logs can mirror each other. `TSUNAMI_BRIDGE_REJECTED` or `TSUNAMI_START_FAILED` indicates that setup needs attention. Close the game, correct the reported issue and restart before opening an expanded-party save.

## Upgrade or switch packages

1. With the game closed and your backup secured, move the coexistence marker outside the game **first**, then move the `BepInEx/plugins/ProjectTsunamiBridge/` folder if present. Move prior `BepInEx/plugins/ProjectTsunami/` and `Mods/ProjectTsunami/` folders outside the game. Keep any old UMM-generated adapter caches with the old files. Move any retired individual `TidesMod` plugins out of plugin discovery as well.
2. Install the chosen package with fresh module files. The settings folder is `BepInEx/config/` in A and `Mods/ProjectTsunami/Config/` in B and C. The four `org.jecs.tidesmod.*.cfg` files provide defaults. Saved panel preferences in `ProjectTsunami.settings` can override gameplay defaults. Compare existing settings with the new defaults and reapply the choices you want in the panel. Keep unrelated BepInEx settings intact.
3. To restore a previously exported 2.0 gameplay profile, copy the saved `.tsunami` file into the new settings folder's `Profiles/` subfolder. Use **Profiles → Refresh list**, choose **Review import**, inspect the proposed changes and choose **Save settings**. Restart after saving gameplay changes. Profiles cover gameplay options only. Recheck your display settings, shortcut and language separately.
4. To return to UMM alone, restore its original `Harmony/2.2/0Harmony.dll` and UMM root routing from B. To return to BepInEx alone, restore the BepInEx root files and preloader settings from A. Recheck the party limit before loading any expanded save.

## Uninstall or roll back

Finish any additional Wayward quest before removing the Toolkit. Disabling the setting preserves access to an accepted quest while the mod is installed. Removing the mod restores the base game's restrictions and can block the remaining conversations.

Export any profile you want to retain, close the game and back up the settings and profiles outside the game. Then follow step 1 of **Upgrade or switch packages**. For BepInEx, remove only the four module files supplied by this mod and its own `ProjectTsunami.settings` if you want a clean reset. Preserve shared folders and other mods' files. Restore your original configuration and loader files from backup. If you installed a loader solely for Tsunami, reverse only its recorded additions after checking that other mods do not need it.

To recover a previous version, restore its complete matching package and settings from backup before restarting. Use your pre-change save to reverse saved story, inventory, character or party consequences. Removing files cannot undo changes already written to a save.


## Keeping 1.0.2 settings

Before removing a plugin folder, copy ProjectTsunami.settings somewhere outside the game. Keep an unmodified backup. With Torment closed, place a copy of this settings file in BepInEx/config/ for A or Mods/ProjectTsunami/Config/ for B and C. Check for a newer settings file before replacing anything. A fresh folder starts with defaults. Changing loaders does not look in the other folder automatically. Install fresh module files and keep the new loader configuration. Check the active party limit, language, layout and gameplay settings before opening a save.

## Shipped defaults and privacy

The starter files enable Core and Tides Unbound. In `org.jecs.tidesmod.core.cfg` and `org.jecs.tidesmod.expandedparty.cfg`, the supplied `Enabled = true` lines control startup. Two older comments describe preview or fallback settings. The supplied party limit is eight, including the Last Castoff. Install the settings files along with the DLLs and check the active limit before loading a save.

Screenshot capture is off by default. If you enable `CaptureQualificationScreenshot`, the game image goes to `Evidence/` under the active configuration directory. The older `logs/runtime` comment in the configuration file is obsolete. Logs can contain local paths and screenshots can reveal game or character information. Keep both private and remove personal information before sharing a report.

Check TSUNAMI_LOADER_READY for the product version 5.1.0. CORE_LOADED 0.1.1 and EXPANDED_PARTY_LOADED 0.1.4 identify historical internal components.

## Recover a shortcut or upgrade a settings file

Close Torment and back up the settings folder. Use `BepInEx/config/` for BepInEx alone or `Mods/ProjectTsunami/Config/` for UMM and coexistence. Keep `ProjectTsunami.settings`, `Profiles/`, `Outfits/` and `Training/` together.

Valid custom shortcuts carry over. With UMM or Coexistence, the Toolkit automatically replaces an old **Ctrl+F10** menu binding with an available shortcut. UMM keeps **Ctrl+F10**. Automatic fallback lasts for this session and leaves the previous setting on disk. A manual rebind or reset saves your new choice. Check **Overview** for the active shortcut. To reset only the menu binding, choose **Shortcuts → Restore default shortcut**.

For emergency access on UMM, hold Ctrl and Shift, press and release F10, then release the modifiers. Releasing Shift first can also open the manager. If every preset is occupied, use this emergency shortcut or both bumpers to select another key.

For manual recovery, edit one `keys.0` line in `ProjectTsunami.settings`, adding it if absent. Use `keys.0=Ctrl+F10` for BepInEx alone or `keys.0=Ctrl+Alt+F9` for UMM and Coexistence. Avoid duplicate shortcuts. Keep the header and unrelated lines. Older settings use `ui.shortcut` when `keys.0` is absent.

For English, choose `ui.language=en`. To start fresh, move the settings file outside the game. Recheck your party limit before loading.

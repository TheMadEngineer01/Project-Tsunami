# Project Tsunami 5.1.0 · Compatibility

**Torment: Tides of Numenera 1.1.0** · The Mad Engineer

Use the Windows x64 Mono edition from GOG or Steam. Install into the directory containing `TidesOfNumenera.exe`. On Steam, this is the game's `WIN` folder. The game must start with that directory as its working directory. The mod needs ordinary readable files and write access to its settings folder. Avoid links and junctions in mod and dependency paths.

## Which archive should I use?

| Archive | Startup and patch provider | Tsunami settings folder |
| --- | --- | --- |
| `Project-Tsunami-5.1.0-BepInEx.zip` | BepInEx 5.4.23.5 x64 Mono with HarmonyX 2.9.0.0 | `BepInEx/config/` |
| `Project-Tsunami-5.1.0-Unity-Mod-Manager.zip` | UMM 0.33.4 via DoorstopProxy with legacy Harmony 2.2.2.0 | `Mods/ProjectTsunami/Config/` |
| `Project-Tsunami-5.1.0-Coexistence.zip` | BepInEx 5.4.23.5 starts UMM 0.33.4 through the bridge. UMM hosts Tsunami and both loaders share BepInEx's HarmonyX 2.9.0.0. | `Mods/ProjectTsunami/Config/` |

Choose one archive and obtain the listed loaders separately. The same Tsunami runtime supports all three layouts. Loader coexistence is separate from the in-game option for keeping Aligern and Callistege together.

## Setup requirements and conflicts

**BepInEx** needs its full stock core, `winhttp.dll`, `.doorstop_version` and `doorstop_config.ini`. In `BepInEx/config/BepInEx.cfg`, set the `[Preloader.Entrypoint]` section to `Assembly = UnityEngine.dll`, `Type = MonoBehaviour` and `Method = .cctor`. The supplied `Project-Tsunami/Setup/SteamPreloader.cfg` is a template for that section on either storefront. Preserve the rest of an existing configuration.

**UMM** needs the Torment profile. The manager directory is `TidesOfNumenera_Data/Managed/UnityModManager/`. Put the original `UnityModManager.dll` and `dnlib.dll` there with `Project-Tsunami/Setup/Config.xml`. For UMM alone, add `Harmony/2.2/0Harmony.dll` from the UMM download to that directory, use UMM's `winhttp_x64.dll` as `winhttp.dll` at the game root and copy the UMM package's `Project-Tsunami/Setup/doorstop_config.ini` to the root. The archive's top-level Harmony 2.4.3 requires a different runtime. UMM's Assembly installation option changes game binaries and is unsupported.

**Coexistence** requires the original BepInEx root files regardless of installation order. With BepInEx already installed, stage the UMM files above without the UMM proxy or Harmony. With UMM already installed, back up its proxy configuration and move its `0Harmony.dll` outside the game before installing or restoring BepInEx. Use the exact supplied `Config.xml` without reformatting. Install the coexistence archive's `Mods/ProjectTsunami/` and `BepInEx/plugins/ProjectTsunamiBridge/` folders. Copy the matching `BepInEx/config/org.jecs.projecttsunami.coexistence.enabled` marker last. The marker binds the bridge, runtime, UMM adapter and `Info.json` from the same package.

The bridge declines conflicting root proxies such as `version.dll`, `winmm.dll`, `dinput8.dll` or `doorstop.dll`. It also rejects misplaced manager or dependency DLLs in the game's `Managed` folder, a second Harmony provider, or the standalone BepInEx Tsunami adapter or runtime under `BepInEx/plugins/ProjectTsunami/`. Both standalone modes reject the coexistence marker or bridge. Move obsolete Tsunami components and old individual TidesMod plugins to a backup outside the game before switching. Keep unrelated mods intact and check their individual loader requirements.

## Check your downloads and installed files

Use a local SHA-256 checksum utility to compare exact bytes. If a file differs, verify the download version and source before launching. A loader installer can change root routing, restore an extra Harmony DLL or rewrite the Torment profile. Recheck those files after updates. The hashes below identify the specific dependencies and templates. They do not guarantee compatibility with additional mods.

| External download | SHA-256 |
| --- | --- |
| BepInEx Windows x64 5.4.23.5 ZIP | `82F9878551030F54657792C0740D9D51A09500EEAE1FBA21106B0C441E6732C4` |
| UMM 0.33.4 ZIP | `82E56D1BD935281F36796EF173160BFAF387EE3C361CD2922EB0009B1702E74A` |

| File | SHA-256 |
| --- | --- |
| Root `winhttp.dll` for either loader | `8C6CDBC38836DEE87E3368F5DE1994D7C0CCEBF29E4CE7ABA3C0981F9375412C` |
| Root `doorstop_config.ini` for BepInEx or coexistence | `4D5C6DFA0F771C6A5B1B0C559ACA0BD0ECE7D08B08FFF894708DC3B73CE73CFC` |
| Root `.doorstop_version` for BepInEx or coexistence | `75A2F501000D4FE28F74BC7EE66DAE5581959D28B6C44F0C1B0C05CD5BA261E6` |
| `BepInEx/core/BepInEx.Preloader.dll` | `55D3895351A9D16B63B6F35F1C01B44AC650979E853D0BD3A442B92A082AF64F` |
| `BepInEx/core/BepInEx.dll` | `8255B28902886085C578B9E427D3073C97002DB85176D2090CDEDA90EF14CE70` |
| `BepInEx/core/0Harmony.dll` | `1A21CC03424FC82C3DD1346905D16494536B9595AE4162228D99FB7C285C1031` |
| `SteamPreloader.cfg` template before merging settings | `9B12B167D8A23B052E891688030232E93985201CF9653F8C588889ED45677CA2` |
| Root `doorstop_config.ini` for UMM alone | `C111549FC22A74563352E291B03EC6C792C1FEADF6348D3EDE7417B791C0D911` |
| Manager folder `UnityModManager.dll` | `C5ED5617457F597D7BEFB272F9FE311D7128C647FD427A114C197BEA13475239` |
| Manager folder `dnlib.dll` | `54C7968CFBDDA0E9FDDFA0F844D2DBEF3BB3A5A4D2D7462D5413EAC3FD0614CA` |
| Manager folder `Config.xml` | `99AAEBA2B938D59AFD941803EF24D2DBB4D273E52EF40D371E459A581BA39A19` |
| Manager folder `0Harmony.dll` for UMM alone | `9611251F080E4855CD9D5FA54B5E56034DF25B70B374C49BA09550B08A1BF875` |

The runtime checks these original files together under `TidesOfNumenera_Data/Managed/`. Keep each storefront's matching pair. If a file differs, check the installed game version and use the storefront's repair function after backing up your mods and saves. Never replace one store's game files with the other store's files.

| Store | Game file | SHA-256 |
| --- | --- | --- |
| GOG | `Assembly-CSharp.dll` | `657CFE1DDE9D3B9ABDCD4F3703E58ACFEE3FA1959FA53E5AF338524FD0F49A22` |
| GOG | `Assembly-CSharp-firstpass.dll` | `6C16778E0E4F0C79F16CCC424DD9589E9F8A964ACC63F15426F11040AFFD22D5` |
| Steam | `Assembly-CSharp.dll` | `677CB9884B3ADC18A65005D37A55784164821F484F970339CD15297105686664` |
| Steam | `Assembly-CSharp-firstpass.dll` | `59A4F58568CA57229DEA6648D653875986713EEE5BCC878CBA0B619FB91A37CC` |

## Wayward limits

The setting changes specific conversation topics while they are in use. It leaves gender, quest outcomes and the game's ending logic intact. The Toolkit adjusts selected forms of address in recognized lines. Surrounding verbs or adjectives may still use the original gender, particularly in French, Polish and Russian. Modified conversations or other translations may fall back to the original wording or lack the extra topic. Scripted departures, deaths, machine shutdown and previously closed quests can make a route unavailable. See the [player guide](USER-GUIDE.md#allow-both-wayward-quests).

## Wayward quest checks

On GOG for Windows, each Last Castoff completed the two quests in both orders. The BepInEx tests covered Daughter first for a male character and Son first for a female character. Unity Mod Manager covered the reverse orders. Each test saved and reloaded between quests and again after both reports. In two runs an accepted quest continued with the switch off.

For the peaceful outcomes, the game's extended ending showed the reunion and homecoming slides once each. These were accelerated tests using isolated characters, assisted travel and a trained Persuasion skill. They entered the extended ending directly and let the game select its slides. The tests skipped the final battle. A full campaign and all alternative outcomes remain outside this check.

## Loader and save checks

Four additional Windows sessions exercised Coexistence on GOG and all three editions on Steam. The combined setup used BepInEx first on GOG and UMM first on Steam during installation. In both arrangements BepInEx starts UMM.

In each session, automated checks opened **Story**, switched the option on, off and on again, accepted both quests from Temaz and spoke with Piquo. Saving and reloading preserved both active journal entries, the setting and Piquo’s progress. Each session exited normally. The four ending checks above used the standalone loaders on GOG.

## Other compatibility checks

Earlier Windows checks covered GOG and Steam with both standalone loaders and both orders of installing the bridge. Earlier 5.1.0 checks before the Wayward changes exercised all three layouts on each store, with one bridge installation order per store and temporary direct rendering on GOG. A player tested the controller, keyboard, camera zoom and window resizing during play at the Endless Gate. Separate simulated inputs covered the compact layout. These checks establish no device-specific timing guarantees.

During earlier testing, one GOG UMM launch stalled before the menu and passed on retry. A GOG BepInEx load exhausted memory in the graphics allocator and completed with temporary direct rendering. Both causes remain unresolved. If startup stalls, close the game and check the loader logs and dependencies before retrying.

Conversation checks use installation files on both stores. A rapid reload near a conversation trigger once produced an error although the save loaded. Wait until nearby conversations finish. The party can separate during interrupted experimental movement. In a forced expanded-party test a Crisis failed to reach the first turn. Use ordinary encounters and keep a save from before combat. Some dismissed characters may be unavailable for recall.

## Limits and recovery

- Other loader releases, altered game builds, additional patch providers and arbitrary third-party mod combinations remain unverified. The Steam Deck preset adjusts readability. It provides no assurance of support for SteamOS, Proton, Steam Input or particular hardware.
- The Toolkit defaults to **Ctrl+F10** with BepInEx alone. With UMM alone or Coexistence, it defaults to **Ctrl+Alt+F9** and leaves **Ctrl+F10** to UMM. The Toolkit adjusts its own binding without changing UMM. It also checks the configured shortcut on UMM 0.33.4. During emergency access, release F10 before releasing Shift. UMM tests the modifiers when F10 is released.
- At the main menu or during ordinary gameplay, use your current shortcut or press both bumpers on a supported controller. Leave text entry before using **Ctrl+Shift+F10** for emergency access. Wait until saving and loading have finished. A keyboard is useful for entering text.
- Only the supported conversation, journal and tooltip elements respond to the reading scale. Community language files may fall back to English for unavailable labels. Dialogue corrections rely on the installed game and skip targets they cannot safely identify. Other mods changing the same content can affect these checks.
- If moving an existing 2.0 profile, export it before closing the game. Before changing loaders, close the game and back up your root proxy files, loader configurations, `ProjectTsunami.settings`, `Profiles/`, module files and manual saves. To return to a standalone setup, move the marker outside the game first, then the bridge and previous package. Restore the chosen loader's original route and matching provider. Keep unrelated files intact. Install the matching standalone archive and verify the panel before loading a save.
- A saved expanded party needs a compatible party limit. Before reducing it or removing the mod, make a separate save with a compatible roster. Restore an untouched earlier save to reverse consequences already recorded by the game. Disabling the mod cannot restore prior story or character state.

## Display size and zoom

At 1024 × 720 with maximum text size, some long German labels wrap within words. Reduce the text size or widen the window where possible. While the inventory is open, native zoom is capped at 100% so the party strip stays accessible. Closing it restores the requested zoom.

The layout passed simulated resizing between 1024 × 720 and 3840 × 2160. The live large display reached 3840 × 1440. Physical 4K readability remains unverified.

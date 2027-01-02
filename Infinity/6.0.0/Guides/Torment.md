# The Last Castoff’s Toolkit

**Infinity Toolkit 6.0.0** · Torment: Tides of Numenera · Windows x64 Mono · The Mad Engineer

Use the Castoff desk to inspect companions, inventory, story and world state. Start with the optional first-playthrough settings to keep gameplay overrides disabled. The platform achievement page appears on Steam only.

Reference builds include GOG 1.1.0.136943 · Steam 1.1.0.136943. Builds.json includes the exact reference hashes. Other storefronts with compatible game code may work locally. Store services, Linux, Proton, Steam Deck and other untested environments have no release qualification.

## Before installing

1. Make an independent manual save before closing the game. Exit fully before modifying any files. Back up the current mod files, loader configuration, root proxy, settings, language overrides, profiles and any recovery ledger outside the game. Keep a list of existing files and their hashes. Do not copy an entire retail installation.
2. Compare the original ZIP with the release checksum list using Get-FileHash -Algorithm SHA256. Extract it to a separate folder. **Never copy the flat download directly into the game.** Choose one loader layout. Supply the matching external loaders separately. Use x64 Mono and one startup proxy. BepInEx uses HarmonyX 2.9.0.0. Avoid UMM Assembly mode. Leave Assembly-CSharp.dll intact.
3. Choose the instructions below for your game. On upgrade, move the old Toolkit files and its pairing marker to your backup first. Keep files belonging to other mods. Preserve custom settings and merge only the new values you want. Stop if you cannot identify the previous host or a conflicting file.

## Select one installation

Use the folder containing TidesOfNumenera.exe. On Steam this is WIN. Use that working directory for launch. Keep all six localization XMLs. Templates marked SETUP are separate from the staged files.

- **BepInEx** 5.4.23.5 loads BepInEx/plugins/ProjectTsunami. On both stores merge SETUP-SteamPreloader.cfg into BepInEx/config/BepInEx.cfg. Keep unrelated sections. The entry point uses UnityEngine.dll, MonoBehaviour and .cctor.
- **UMM** 0.33.4 DoorstopProxy needs stock UnityModManager.dll, dnlib.dll and Harmony/2.2/0Harmony.dll (2.2.2.0) with SETUP-Config.xml renamed Config.xml in TidesOfNumenera_Data/Managed/UnityModManager. Use its winhttp_x64.dll as winhttp.dll and SETUP-doorstop_config.ini as doorstop_config.ini at the launch root. The Toolkit is under Mods/ProjectTsunami. Restart after disabling.
- **Coexistence** uses the BepInEx proxy and preloader configuration above, manager and Config.xml without UMM Harmony or proxy. Install Mods/ProjectTsunami and BepInEx/plugins/ProjectTsunamiBridge. Place org.jecs.projecttsunami.coexistence.enabled last. Omit the standalone BepInEx host.

**Choose a preset.** Standard carries the four original defaults. It enables the companion story override, conversation repairs, adjusted banter, the eight-member cap, the local qualification probe and save/load diagnostics. Automatic screenshot capture stays off. The companion coexistence switch is independent of the loader. Choose Standard explicitly with --standard only if you want these defaults. First disables the optional story, party, repair, timing and diagnostic switches and keeps the party cap at four. It is for a new profile only. For First use the four First rows in place of all four Standard rows, or add --first to the staging command. Existing ProjectTsunami.settings may override defaults. Keep it with its matching saves and recovery records. Never overwrite existing profiles with a fresh preset or disable party support on an expanded-party save.

## Restore the directory structure

**Manual method.** Open Install.tsv, filter Layout to your single choice and include all rows marked All. Torment also needs the four Standard rows. For a new Torment profile you can substitute First for Standard. In a new staging folder create the Destination folders and copy each listed File to its exact Destination including the final name. Verify the file hash in each row. Standalone setup templates require the separate steps above where supplied. SHA256SUMS.txt covers every root file except itself.

**Optional GitHub helper.** With Python 3.10 or newer and the matching Stage-Infinity.py beside the original ZIP, run the following from that directory. Replace BepInEx with UMM or Coexistence as appropriate. Use a new output folder each time.

    python Stage-Infinity.py Infinity-Toolkit-6.0.0-Torment.zip BepInEx Stage-Torment --first

Add --game-root followed by your quoted game folder to compare reference hashes without modifying it. This checks game identity only. The helper stages the Toolkit files. Supply the loader and merge any required setup templates separately.

Copy the selected staged tree relative to the game launch directory. Install any .enabled marker last. Review every conflict, especially edited configuration and translated XML. Keep LocalVoice.exe with the InfinityToolkit files. It uses Windows speech for optional narration. Never run an unidentified replacement.

## First launch

Use Ctrl + F7 for Infinity. The default desk shortcut is Ctrl + F10 for BepInEx alone or Ctrl + Alt + F9 for UMM and Coexistence. Both bumpers open the panel. Ctrl + Shift + Home recovers Infinity. Check manager shortcut conflicts before using F10. Use D-pad Up or Down to browse through Infinity features. Right enters the highlighted page and Left returns. Confirm only one window appears. Test on a separate save. Stop if the loader reports duplicate providers or an unexpected game version. Local rewards and inventory tools do not change account ownership.

## Removal and recovery

Exit the game. Remove any selected pairing marker first. Compare the Install.tsv rows with your recorded staging list. Remove only files added for this layout that still match their installed hashes. Preserve edits separately. Restore the previous files, loader proxy, settings, language packs, profiles and matching backups together. Verify the original hashes and reopen the pre-edit save. Removing a mod cannot undo changes already written to a save.

## Compatibility and credits

The Last Castoff offers two explicit presets. First keeps gameplay overrides and diagnostics off. Standard enables expanded gameplay and local diagnostics. The achievement page is specific to Steam. The Windows GOG and Steam builds in Builds.json are the reference versions. Individual account services, hardware and late-game scenarios depend on your installation. Keep the included credits, licenses and notices. Historical 5.1.0 notices identify the components adapted for this release.

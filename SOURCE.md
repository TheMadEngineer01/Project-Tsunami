# Corresponding source for 5.1.0

The corresponding source for all three installers is **Project-Tsunami-5.1.0-Source.zip**. Use the source archive and **SHA256SUMS** from [Project Tsunami v5.1.0](https://github.com/TheMadEngineer01/Project-Tsunami/releases/tag/v5.1.0). The same GitHub assets apply to downloads from Nexus Mods. The source is distributed separately from the installers.

If you cannot access those files, request the exact archive and checksum list from The Mad Engineer. Match both the installer and source hashes against the same release list. The version label alone cannot distinguish builds.

## Verify a download

In PowerShell, open the folder containing your download. Run the command below with the exact filename of your installer or source ZIP. Match the result to the line for that file in `SHA256SUMS`. If a value differs, stop and download the matching archive again.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\Project-Tsunami-5.1.0-Source.zip
```

## What the source ZIP contains

MANIFEST.json covers this version's source, documentation and build inputs. SHA256SUMS also covers the manifest. Both are relative to the extraction root. Installers keep these two records under Project-Tsunami/.

[LICENSE.md](LICENSE.md) contains the common MPL notice. Use the coverage section of [SOURCE-SCOPE.json](SOURCE-SCOPE.json) to identify the editable files. The English fallback is generated from src/ProjectTsunami/Localization/en.xml by tools/generate-tsunami-english-fallback.py. Keep both with Runtime/Interface/EnglishPanelText.cs under src/ProjectTsunami. All six editable interface catalogs, the complete build scripts and the profile inputs are present.

## Reproduce the payloads

Use a fresh writable source directory on Windows x64. Use legitimate local game references, BepInEx 5.4.23.5 Windows x64 Mono and the original Unity Mod Manager 0.33.4 archive. Keep dependencies outside this directory. The build environment used Python 3.13.14 and .NET SDK 11.0.101 with Roslyn targeting the game's legacy assemblies. Supply paths below for the installed GOG managed folder, extracted BepInEx core and original UMM ZIP. Use ordinary straight quotes.

```text
python -B tools/generate-tsunami-english-fallback.py
python -B tools/build-tsunami-candidate.py --output build/single --gog-managed "<managed>" --bepinex-core "<core>" --umm-archive "<manager-zip>"
python -B tools/build-tsunami-coexistence.py --standalone build/single --output build/dual --gog-managed "<managed>" --bepinex-core "<core>"
```

Use `--dotnet` and `--compiler` on both build commands for nonstandard SDK paths. The lock in `src/ProjectTsunami/BuildInputs.json` and the UMM bootstrap manifest describe input identities. Do not redirect mismatched binaries into the build. Use fresh output folders. Compare the files in `build/single/bepinex-payload`, `build/single/umm-payload` and `build/dual/coexistence-payload` against the corresponding installer manifests. The same runtime serves both stores. Loader setup files and public documentation accompany the payload separately.

These commands are for source verification only. Use [the ordinary installation guide](INSTALL.md) to play. Original game data, author correspondence and the engineering test drivers are excluded.

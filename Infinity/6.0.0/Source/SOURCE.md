# Project Tsunami · corresponding source · 6.0.0

The Mad Engineer · Torment: Tides of Numenera

The 5.1.0 license, attributions and historical coverage are preserved. The corresponding 6.0.0 sources include the modified runtime and adapters, new Infinity integration, six localization catalogs, the two build drivers and the fallback generator. The 5.1.0 totals in the original notices refer to the historical register. SOURCE-SCOPE.json records the current input hashes. The MPL-2.0 notice in LICENSE.md applies to the covered files and modifications. See the original notices for exclusions. The profile and input changes include controller navigation, guarded item operations, party management, story, privacy, history and game-specific achievements.

## Build on Windows x64

Use Python 3.11 or newer and the .NET SDK and Roslyn paths in tools/build-tsunami-candidate.py. Set GOG to the full TidesOfNumenera_Data/Managed path of the GOG 1.1.0.136943 installation, BEP to the stock 5.4.23.5 core directory, and UMM to a directory with the original 0.33.4 UnityModManager.dll and its 2.2.2.0 0Harmony.dll. Use a fresh output directory. Run both commands from the extracted source root in PowerShell.

    python -B tools/build-tsunami-candidate.py --output build/single --gog-managed "$env:GOG" --bepinex-core "$env:BEP" --umm-references "$env:UMM"
    python -B tools/build-tsunami-coexistence.py --standalone build/single --output build/dual --gog-managed "$env:GOG" --bepinex-core "$env:BEP"

Compare single/bepinex-payload, single/umm-payload and dual/coexistence-payload under build to EXPECTED.json. The same files serve Steam. External loader and game references are omitted. The optional speech worker and static reference catalogs are separate from the game compilation.

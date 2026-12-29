# Project Tsunami — The Last Castoff’s Toolkit

**5.1.0** • The Mad Engineer • Torment: Tides of Numenera 1.1.0 • Windows x64

At the main menu or during play, open the Toolkit with **Ctrl+F10** for BepInEx alone or **Ctrl+Alt+F9** for Unity Mod Manager (UMM) and Coexistence. You can also press **both controller bumpers together**. For emergency access, leave text entry and press **Ctrl+Shift+F10**.

Five modules share one movable interface. Pin favorite pages on Overview or choose Search all.

## Play both Wayward quests

In **Story**, turn on **Allow both Wayward quests** before speaking to Mother Temaz. Either Last Castoff can complete **Wayward Son** and **Wayward Daughter** in either order. Both positive slides can appear in the extended ending if you earn the corresponding outcomes. The setting starts off and persists across characters. Read the [Wayward instructions](USER-GUIDE.md#allow-both-wayward-quests) before starting.

## Install one edition

| What you use | Archive | Dependencies to obtain separately |
| --- | --- | --- |
| BepInEx | Project-Tsunami-5.1.0-BepInEx.zip | BepInEx 5.4.23.5 x64 Mono |
| Unity Mod Manager | Project-Tsunami-5.1.0-Unity-Mod-Manager.zip | UMM 0.33.4, legacy Harmony 2.2.2.0 |
| Both loaders | Project-Tsunami-5.1.0-Coexistence.zip | Both pinned loaders, BepInEx starts UMM, one Harmony provider |

Read [Installation and removal](INSTALL.md) before copying anything. Keep backups of saves, settings and loader files outside the game. Export an older gameplay profile before upgrading. For coexistence use only the combined edition and install its marker last.

## Start with a separate save

Check your active party limit, then create a manual save in a new slot. Keep a pre-Crisis save. In Trial of Iron, use the Toolkit for inspection only. Training, inventory changes, Tides and story consequences can persist in subsequent saves. Removing mod files cannot reverse them.

- **The Last Castoff**, **Stat Pools** and **Abilities** separate current resources from purchased advances. The game decides which characters qualify.
- **Inventory**, **Cyphers**, **Artifacts** and **Item catalog** offer different views of items and eligibility. Check recipients and quantities before confirming.
- **Tides** shows five currents. Stage a change to one at a time. Dominance comes from the game.
- **Exploration**, **Story** and combat pages expose supported actions and local information. Conversation repairs use the player's own installed data.

## What the five modules do

| Module | Function |
| --- | --- |
| Tideforge | Coordinates startup and loader selection. |
| Wellspring | Provides the Toolkit, settings, profiles and diagnostics. |
| Tides Unbound | Expands the party and checks extra positions at supported entrances. |
| Convergence | Lets Aligern and Callistege travel together when eligible. |
| Echoes of the Ninth World | Handles conversation repairs, banter timing and the optional Wayward topics in Story. |

The panel offers six languages, [community XML translations](COMMUNITY_TRANSLATIONS.md), adjustable shortcuts, opacity, panel scaling and reading size. Controller support applies to the panel. The Steam Deck layout is a readability preset. Steam Deck hardware and Proton are unverified.

## Help and limits

See the [player guide](USER-GUIDE.md) for controls and recovery, [compatibility](COMPATIBILITY.md) for supported setups and [changes in 5.1.0](CHANGELOG.md). Avoid forced travel, assuming a dismissed companion can return, or a rapid reload beside a conversation trigger. If someone cannot follow, reload your independent save. Increasing the party limit cannot reverse a scripted separation.

## Source and verification

The [source notice](SOURCE.md) identifies the source package and SHA-256 list for all three installers. Verify the named archives before use. See the [coverage register](SOURCE-SCOPE.json) and [bill of materials](SBOM.json) for included contributions and external dependencies.

## Credits and license

The Mad Engineer directed this independent project using OpenAI Codex and ChatGPT for code, interface text, translations, testing and documentation. Tyler (tcq) created TidesLoader. Shinkansen created the historical Cheat Engine table. Neither historical package is bundled. There is no official affiliation or endorsement.

MPL-2.0 covers eligible software contributions. CC BY-SA 4.0 covers eligible public writing. Third-party rights remain with their holders.

[License scope](LICENSE.md) · [Attribution](ATTRIBUTION.md) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Permissions](PERMISSIONS.md) · [Legal notice](LEGAL.md)

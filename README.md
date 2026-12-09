# Bear Claw Knife & Moose Hide Wrap

[![Version](https://img.shields.io/github/v/release/gizlikodlar/BearClawKnifeMooseHideWrap.svg?style=flat&label=Version&labelColor=41454a&color=28679b)](https://github.com/gizlikodlar/BearClawKnifeMooseHideWrap/releases/latest)
[![Total Downloads](https://img.shields.io/github/downloads/gizlikodlar/BearClawKnifeMooseHideWrap/BearClawKnifeMooseHideWrap.dll.svg?style=flat&label=Total%20Downloads&labelColor=41454a&color=18743a&displayAssetName=false)](https://github.com/gizlikodlar/BearClawKnifeMooseHideWrap/releases)
[![Latest Downloads](https://img.shields.io/github/downloads/gizlikodlar/BearClawKnifeMooseHideWrap/latest/BearClawKnifeMooseHideWrap.dll.svg?style=flat&label=Latest%20Downloads&labelColor=41454a&color=28679b&displayAssetName=false)](https://github.com/gizlikodlar/BearClawKnifeMooseHideWrap/releases/latest)
[![Stars](https://img.shields.io/github/stars/gizlikodlar/BearClawKnifeMooseHideWrap.svg?style=flat&label=Stars&labelColor=41454a&color=925c00)](https://github.com/gizlikodlar/BearClawKnifeMooseHideWrap/stargazers)
[![Watchers](https://img.shields.io/github/watchers/gizlikodlar/BearClawKnifeMooseHideWrap.svg?style=flat&label=Watchers&labelColor=41454a&color=6741a6)](https://github.com/gizlikodlar/BearClawKnifeMooseHideWrap/watchers)

[![Steam](docs/badges/steam.svg)](#requirements--platform-compatibility)
[![MelonLoader 0.7.2](docs/badges/melonloader.svg)](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.2)
[![TFTFT Required](docs/badges/tftft-required.svg)](#requirements--platform-compatibility)

If you enjoy this mod, consider giving it a ⭐ on GitHub. Watch the repository to get notified about new releases!

Enjoy the benefits of the Cougar Claw Knife and Cougar Hide Wrap without having to hunt cougars.

This mod introduces alternative crafting options for players who prefer to disable the Cougar in their Survival games. Hunt bears for a rare Bear Claw, forge your own Bear Claw Knife, and give moose hides a new purpose by crafting a Moose Hide Wrap.

Both crafted items retain the gameplay balance of their original Cougar counterparts without replacing or modifying the original items.

Tales from the Far Territory DLC ownership is required.

## Download

**[Download Latest Release](https://github.com/gizlikodlar/BearClawKnifeMooseHideWrap/releases/latest)**

## Features

### Bear Claw

- Each bear has a **15% chance** to yield one Bear Claw.
- If a claw is available, it appears below Gut in the carcass harvest list. Select it with the arrow and use the main **Harvest** button. Harvesting takes as long as harvesting one unit of hide with the selected tool.
- Completing **Quarter** sends an uncollected claw directly to your inventory.
- Each bear yields at most one claw across both methods. An already collected claw shows `0 / 0 units`.
- The roll and collection state are saved with the carcass.

<img src="docs/screenshots/bear-claw.jpg" alt="Bear Claw selected in the in-game backpack" width="760">

<img src="docs/screenshots/bear-claw-harvest.jpg" alt="Bear Claw row in the bear carcass harvesting menu" width="760">

### Bear Claw Knife

- Uses the original Cougar Claw Knife gameplay stats and animations.
- Craft it at a **Forge** and use it for animal harvesting and wolf struggles.
- Sharpen it with a **Whetstone**. See the [harvest rules](#harvesting-items) for recovered materials.

<img src="docs/screenshots/bear-claw-knife.jpg" alt="Bear Claw Knife selected in the in-game backpack" width="760">

<details>
<summary>See the knife in harvesting and wolf struggles</summary>

<img src="docs/screenshots/bear-claw-knife-harvest.jpg" alt="Bear Claw Knife in hand during carcass harvesting" width="410">
<img src="docs/screenshots/bear-claw-knife-wolf-picker.jpg" alt="Bear Claw Knife in the Puncture slot during a wolf struggle" width="410">

</details>

### Moose Hide Wrap

- Provides the same warmth and protection as the Cougar Hide Wrap.
- Gives cured moose hide another use alongside the Moose-Hide Satchel.
- Craft it at a **Workbench**. Repair it with **Cured Moose Hide** and **Cured Gut**.

<img src="docs/screenshots/moose-hide-wrap.jpg" alt="Moose Hide Wrap equipped and selected in the clothing screen" width="760">

## Crafting Notifications

The standard crafting operation shows the Crafted notification when a recipe produces its finished output. This applies to vanilla and mod recipes that use the standard crafting operation. A manual Moose Hide Wrap test confirmed that partial work shows no Crafted notification and completion shows it once.

## Harvesting Items

The inventory **Harvest** action shows the materials you will recover. The condition at the start of the action determines the payout. Moose Hide Wrap uses a 0.05 percentage-point tolerance for native rounding at full condition. A wrap at 99.9% follows the worn rule even if the UI displays 100%.

| Item | At full condition | Worn or Ruined |
| --- | --- | --- |
| Bear Claw Knife | 1 Bear Claw and 1 Scrap Metal | 1 Scrap Metal |
| Moose Hide Wrap | 1 Cured Moose Hide | 2 Cured Leather |

These rules prevent repeated recovery of rare crafting materials from worn or Ruined gear. Repairing a Moose Hide Wrap to a genuine 100% condition makes it eligible to return its hide again.

## Item Statistics

Durations are base in-game values before tool and skill modifiers. Durability is the game's maximum internal HP. The UI displays item condition as a percentage.

### Bear Claw

| Stat | Value |
| --- | --- |
| Weight | 0.07 kg |
| Durability | 50 HP |

### Bear Claw Knife

| Stat | Value |
| --- | --- |
| Weight | 0.60 kg |
| Durability | 100 HP |
| Crafting materials | 1 Bear Claw, 3 Scrap Metal, and 1 Cured Leather |
| Crafting location | Forge |
| Required tool | Heavy Hammer |
| Base crafting time | 3 hours 40 minutes (220 minutes) |
| Sharpening tool | Whetstone |
| Sharpening time | 10–20 minutes, depending on skill |
| Condition restored by sharpening | 2–5 percentage points (configured range) |

### Moose Hide Wrap

Clothing bonuses below are at full condition.

| Stat | Value |
| --- | --- |
| Weight | 1.00 kg |
| Warmth | +4 °C |
| Windproof bonus | +4 °C |
| Protection | 6% |
| Waterproofness | 40% |
| Durability | 600 HP |
| Crafting materials | 1 Cured Moose Hide and 2 Cured Gut |
| Crafting location | Workbench |
| Crafting tools | Sewing Kit or Fishing Tackle |
| Base crafting time | 23 hours 20 minutes (1,400 minutes) |
| Repair materials | 1 Cured Moose Hide and 1 Cured Gut |
| Base repair time | 4 hours (240 minutes) |
| Base condition restored | 40 percentage points |

## Installation

1. Install [MelonLoader 0.7.2](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.2) for your Steam copy of **The Long Dark**. Start the game once so MelonLoader creates the `Mods` folder, then close it.
2. Download [`BearClawKnifeMooseHideWrap.dll`](https://github.com/gizlikodlar/BearClawKnifeMooseHideWrap/releases/latest/download/BearClawKnifeMooseHideWrap.dll).
3. In your Steam Library, right-click **The Long Dark**, then select **Manage → Browse local files**. Put the DLL in the game's `Mods` folder.
4. Start **Survival**. Both recipes are unlocked from the start, including in games with the Cougar disabled.

## Requirements & Platform Compatibility

### Required Dependencies

| Component | Version or compatibility | Official download |
| --- | --- | --- |
| The Long Dark | Steam for Windows, Survival mode. Tested on v2.61 (Steam build 27218006). | [Steam store](https://store.steampowered.com/app/305620/The_Long_Dark/) |
| Tales from the Far Territory | Must be owned on the active Steam account and installed. | [Steam DLC page](https://store.steampowered.com/app/2091330/The_Long_Dark_Tales_from_the_Far_Territory/) |
| MelonLoader | 0.7.2 | [MelonLoader v0.7.2](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.2) |
| .NET runtime | .NET 6 for Windows x64. Tested on 6.0.36. | [Microsoft .NET 6 downloads](https://dotnet.microsoft.com/en-us/download/dotnet/6.0) |

**No additional mods are required beyond MelonLoader.**

### Optional Mods

[DeveloperConsole v1.8.8](https://github.com/DigitalzombieTLD/TLD-Developer-Console/releases/tag/v1.8.8) provides F1 access to the optional commands below. DeveloperConsole uses ModSettings. For The Long Dark 2.61, use [ModSettings v2.2.6](https://github.com/DigitalzombieTLD/ModSettings/releases/tag/v2.2.6). Normal gameplay, including bear claw harvesting and crafting, works without either add-on.

### Platform compatibility

Steam for Windows is supported. The Epic Games Store version is currently unsupported. Support may be added in the future.

The mod uses the game's own Steam DLC ownership and availability checks. All mod features stay disabled until both checks succeed. The mod supports Survival with Cougar ON or Cougar OFF. Live Survival tests verified Cougar OFF. The DLC checks and mod registration have no dependency on the Cougar setting. A separate live Cougar ON run was not verified.

## Uninstallation

1. Close the game and back up your Survival saves.
2. In Steam, open **Manage → Browse local files** for The Long Dark and remove `Mods/BearClawKnifeMooseHideWrap.dll`.
3. Keep the backup if you continue a modded save. Opening and resaving it with the mod or DLC disabled can remove custom items and bear claw harvest state.

## Save Compatibility

You can use the mod in an existing Survival save. Mod items use persistent gear IDs, and the bear's claw state is stored with the carcass.

Keep the mod and verified DLC enabled when continuing a save that contains mod items. See [Uninstallation](#uninstallation) for backing up a save before disabling either.

## Optional Console Commands

These commands are for testing. Normal gameplay works without DeveloperConsole.

Open F1 in Survival and use `add <item> [quantity] [condition]`. You can also use `gear_add` or `bearclaw_add` with the same arguments. Item names are case-insensitive. The defaults are one item at 100% condition. Enter condition as a number from `0` to `100`, without the percent sign.

| Command | Result |
| --- | --- |
| `add bearclaw` | One Bear Claw at 100% |
| `add bearclawknife 2` | Two Bear Claw Knives at 100% |
| `add moosewrap 1 40` | One Moose Hide Wrap at 40% |
| `add moosewrap 1 5` | One Moose Hide Wrap at 5% |
| `bearclaw_check` | Log the registered mod items and recipes |

Aliases include `bearknife`, `moosehidewrap`, and `mousewrap`. Full gear IDs are `GEAR_BearClaw`, `GEAR_BearClawKnife`, and `GEAR_MooseHideWrap`. The short aliases also accept the `GEAR_` prefix.

## Technical Information & Testing

Tests used the Windows IL2CPP x64 build listed under Required Dependencies. See the [changelog](CHANGELOG.md) for version history.

- **DLC access:** Tested with TFTFT enabled and Cougar disabled. On 2.61, disabling the DLC in Steam prevented the mod items, recipes, console commands, and harvest hooks from loading. A separate simulated ownership denial confirmed the disabled path. An account that never owned the DLC was unavailable for testing.
- **Harvesting and crafting:** Live Survival tests verified normal claw harvest, quartering with and without an uncollected claw, and inventory delivery from completed Forge and Workbench recipes.
- **Item harvesting:** On 2.61, verified both mod items at 100%, 99.9%, 99%, 75%, 50%, 1%, and Ruined, plus cancellation, item switching, and harvesting after a full restart. The six vanilla comparison items retained their outputs.
- **Condition and saves:** Verified low-condition drops and pickup, including a visible Ruined knife. A player test confirmed that dropped items and items stored in containers survived a complete game restart. The native carcass serializer preserved the three claw states.
- **Wolf struggles:** Both knives appeared under Puncture, could be selected, played the defense animation, and stayed in inventory afterward. In matched live runs on 2.60, both went from 60% to 56%. In the 1% runs, both became Ruined. A separate live 2.61 run verified the Bear Claw Knife again.
- **Maintenance:** Live tests verified Whetstone sharpening and Moose Hide Wrap repair.

<details>
<summary>Runtime assets, DLC checks, and build details</summary>

The mod checks the game's Steam provider and TFTFT configuration through `OptionalContentManager.IsContentOwned` and `CanUseContent`. The mod registers its assets, recipes, commands, and gameplay hooks only after the checks pass. A failed check logs the reason in MelonLoader.

The mod references assets from the installed game at runtime. The mod items use private material or texture instances for their own appearance. Moose Hide Wrap retains the original geometry, UVs, clothing layers, and condition blending, with a fur mask that samples the installed Cured Moose Hide texture. The original Cougar items keep their own materials and behavior. The two crafting list icons reference the original silhouettes. Original DLC meshes, textures, and other asset files are not distributed with the mod.

To build from source, run `Build.ps1 -Compiler <path-to-Roslyn-csc.dll>` with a .NET 6-compatible Roslyn compiler and the installed game's MelonLoader interop assemblies. The script also accepts `-GameDir` and `-RuntimeDir`. Output goes to `dist`.

</details>

## Feedback & Bug Reports

Report bugs, request features, or share feedback in [GitHub Issues](https://github.com/gizlikodlar/BearClawKnifeMooseHideWrap/issues). For bug reports, include your game, mod, and MelonLoader versions, the steps to reproduce the issue, and the relevant excerpt from `MelonLoader/Latest.log`.

## License

The mod is free for personal use. Modification, redistribution, and commercial use require prior written permission, subject to the permissions and exceptions in the license. Ordinary monetization of gameplay videos and streams is permitted. See [LICENSE](LICENSE).

# Bear Claw Knife & Moose Hide Wrap

**Mod ID** `BearClawKnifeMooseHideWrap`  
**Release** 0.9.28  
**Steam build** The Long Dark 2.60, build 26450964, IL2CPP x64, Unity 6000.0.60f1

Adds a rare Bear Claw and two craftable Survival items derived from the Cougar Claw Knife and Cougar Hide Wrap gameplay definitions. The new recipes are unlocked from the start. Moose Hide Wrap uses cured moose hide in its recipe and uses one cured moose hide plus one cured gut for repair.

## Requirements and installation

Requires the Steam Windows Survival build, ownership of **Tales from the Far Territory** on the active Steam account, the installed DLC content, and MelonLoader 0.7.3 with .NET 6. DeveloperConsole is optional and provides access to the test commands.

### Platform Compatibility

- Steam: Supported.
- Epic Games Store: Currently not supported.
- Tales from the Far Territory DLC ownership is required.

Epic Games Store support may be added in the future.

At the main menu the mod checks the game's Steam platform provider and TFTFT configuration. The game's `OptionalContentManager.IsContentOwned` must confirm ownership and `CanUseContent` must confirm availability. Ownership is independent of the Survival Cougar setting. If verification fails, the mod logs the reason and leaves all of its features disabled.

Use the mod and verified DLC when opening a save containing its items. Without registration the game may skip mod items and discard custom carcass state when it rewrites a save. Keep a copy before opening such a save without the DLC or mod.

In a player test on Steam, disabling the DLC removed the mod recipes and console commands. With the DLC enabled, low-condition knives remained visible after dropping and could be picked up. Dropped items and items stored in containers survived a complete game restart. The DLC-disabled test used an account that owns the DLC. A separate simulated ownership denial verified the disabled path.

In a separate Survival test, Bear Claw Knife matched Cougar Claw Knife for native struggle wear and the transition to Ruined. Bear Claw Knife stayed visible at 50% and 0% when dropped through the game's inventory scatter path.

In four live wolf struggles, both knives appeared under Puncture, could be selected, and stayed in inventory afterward. Both went from 60% to 56% in the matched runs and from 1% to Ruined in the low-condition runs.

Download `BearClawKnifeMooseHideWrap.dll` from [Releases](https://github.com/gizlikodlar/BearClawKnifeMooseHideWrap/releases) and place it in the Steam game's `Mods` directory.

Run `Build.ps1 -Compiler <path-to-Roslyn-csc.dll>` to compile against the local game interop assemblies. Use a .NET 6-compatible Roslyn compiler. The script also accepts `-GameDir` and `-RuntimeDir`. Output goes to `dist`. 

## Runtime assets

Bear Claw Knife reuses the installed game's inventory and inspection texture references. Moose Hide Wrap keeps the Cougar Hide Wrap geometry, UVs, icon canvas, and native clothing layers. Its private material and runtime graphics sample the installed Cured Moose Hide diffuse texture, through a regional fur mask. The mask preserves the original alpha, protects dark lining and sharp seams, and adds lighter fur detail around the face opening and hanging ends. The same transfer is used for normal and damaged inspection and clothing textures when the game supplies them. Bear Claw uses the original Cougar Claw inventory icon with a mild RGB tint on a private runtime texture. The tint preserves dimensions and alpha. No base-game meshes, textures, or sprite files are distributed.

## Test in Survival

Start a disposable Survival career with Cougar set to OFF. Open DeveloperConsole and use:

```text
bearclaw_add GEAR_BearClaw
bearclaw_add GEAR_BearClawKnife
bearclaw_add GEAR_MooseHideWrap
bearclaw_check
```

The `add`, `gear_add`, and `bearclaw_add` commands accept an optional quantity followed by a condition percentage. They default to one item at 100%. Item names and gear IDs are case-insensitive. Successful grants print the quantity and condition in F1.

```text
add moosewrap 1 5
add mousewrap 1 40
add bearclawknife 2 40
add bearclaw 3 40
```

`moosehidewrap` and `bearknife` also work. The full gear IDs are listed above.

Inspect the three items in inventory and drop them to inspect their world models. Equip the wrap in a head slot and check its stats and clothing appearance. Use the knife for normal cutting actions and sharpen it with a whetstone. Compare the two crafting recipes to the original Cougar recipes. The Bear Claw Knife uses the Forge for 220 minutes and Moose Hide Wrap uses the Workbench for 1,400 minutes. A Moose Hide Wrap repair has a base duration of 240 minutes and a base gain of 40 condition points.

After killing a bear, open its carcass harvest panel. A successful 15% roll shows a Bear Claw row below Gut. Select the claw with the arrow, select a usable hide-harvesting tool, and use the main Harvest button. The claw takes as long as harvesting one unit of hide with the selected tool. The row shows `0 / 0 units` once the claw has been collected. Completing Quarter grants one claw if it is still available. Save and reload to verify that the row and its count retain their state. Test again in a Cougar ON career. Check that both crafted items persist after saving with one in inventory and one dropped on the ground.

Salvaging the knife returns Bear Claw. Salvaging the wrap returns Cured Moose Hide.

## Verified on Steam Survival

Live tests verified console grants, bear claw harvesting and quartering, native harvest animation, save/load, and completed Forge and Workbench crafts delivering their outputs to inventory.

The release DLL uses the installed game assets at runtime. Download it from [Releases](https://github.com/gizlikodlar/BearClawKnifeMooseHideWrap/releases).
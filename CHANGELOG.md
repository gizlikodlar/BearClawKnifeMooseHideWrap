# Changelog

## 1.0.2

- Fixed a disabled Harvest button on other carcasses after opening a bear with a claw or collecting the claw. Harvest stays disabled with an empty selection and responds to the current carcass's selected amounts.
- Bear Claws collected through Harvest or Quarter now use the game's localized Harvested notification with the item icon.
- A collected claw still appears as `0 / 0 units` on that bear. Existing saves require no changes.

## 1.0.1

- Fixed an inventory preview material lifetime issue that could cause repeated Unity errors when starting or loading another Survival game after using the Moose Hide Wrap.
- Restore the game's preview materials before scene transitions and when a preview is cleared or reused. Keep valid materials available if the original has already been released.
- Preserve the existing item visuals, condition handling, recipes, gameplay balance, and DLC requirements.

## 1.0.0

This release focuses on quieter startup and more reliable initialization.

- Reduced default startup log output from 78 lines to 3.
- Added optional debug logging, disabled by default. Enable `BearClaw.DebugMode` for detailed diagnostics.
- Removed unnecessary diagnostics from default startup and removed unused asset loading.
- Improved initialization reliability with a startup timeout and cleanup of partial registrations on failure.
- Preserved existing item mechanics, statistics, recipes, textures, and animations.
- Kept gameplay and dependencies unchanged.
- Set the DLL publisher to `gizlikodlar` to match the TLD Mod Manager catalog.

### Verification

Verified on The Long Dark 2.61 (Steam) with MelonLoader 0.7.2.

Full Survival career save/load verification was not completed. A career save was written successfully. Reloading the same QA save failed with a `NullReferenceException` in `MissionObjectIdentifier` on both v0.9.30 and v1.0.0. The cause remains unconfirmed.

## 0.9.30

- Prepare mod textures during the game intro using parallel managed pixel processing. Keep the original intro and wait for asset registration before opening Survival.
- Match the Moose Hide Wrap harvest preview and payout at full condition and below full condition.
- Show Crafted once when the standard crafting operation produces finished output. A manual Moose Hide Wrap test verified the partial and completed sessions.

## 0.9.29

- Support The Long Dark 2.61 by updating the native item deserialization call. The startup check continues to verify restored item condition and carcass state.
- At full condition, harvesting a Bear Claw Knife gives one Bear Claw and one Scrap Metal. Worn and Ruined knives give one Scrap Metal.
- At full condition, harvesting a Moose Hide Wrap gives one Cured Moose Hide. Worn and Ruined wraps give two Cured Leather.
- Use actual item condition for the harvest preview and payout. A repaired wrap at actual full condition qualifies for its hide.
- Continue to require TFTFT ownership and availability through the game's Steam DLC checks.

## 0.9.28

- Require Tales from the Far Territory ownership and availability through the game's Steam optional-content system before loading mod assets or registering gameplay hooks.
- Keep a dropped Bear Claw Knife visible at its existing condition, including Ruined condition. Container transfers still use the game's native handling.
- Keep the existing item IDs, visuals, recipes, aliases, and 15% claw harvest chance.
- Verified on Steam Survival. Disabling TFTFT in Steam hides the mod recipes and disables its console commands. Low-condition gear can be dropped and retrieved. The player confirmed that dropped and stored gear survived a complete game restart.
- Verified native struggle wear and Ruined behavior against Cougar Claw Knife. The existing drop visibility fix also worked through the inventory scatter path.

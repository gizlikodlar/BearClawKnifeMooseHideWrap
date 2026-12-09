# Changelog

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

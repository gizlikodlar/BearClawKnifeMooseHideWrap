using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace BearClawKnifeMooseHideWrap
{
    [HarmonyPatch(typeof(GearItem), nameof(GearItem.InstantiateStackable))]
    internal static class BearClawStackSplit
    {
        private static bool Prefix(GearItem __instance, int __0, ref GearItem __result)
        {
            if (!__instance.m_GearItemData || __instance.m_GearItemData.name != "GearItemData_BearClaw")
                return true;

            var split = GearItem.InstantiateGearItem(ItemDefinitions.BearClaw);
            if (!split || !split.m_StackableItem)
            {
                if (split) Object.Destroy(split.gameObject);
                __result = null;
                return false;
            }

            split.SkipSpawnChanceRollInitialDecayAndAutoEvolve();
            split.SetNormalizedHP(__instance.GetNormalizedCondition(), false);
            split.CopyHarvestedState(__instance);
            split.m_StackableItem.m_Units = __0;
            __result = split;
            return false;
        }
    }
}

using System;
using HarmonyLib;
using Il2Cpp;
using Il2CppTLD.Gear;

namespace BearClawKnifeMooseHideWrap
{
    internal static class KnifeCraftingCompatibility
    {
        private const string SourceKnife = "GEAR_CougarClawKnife";

        private static bool IsSourceKnife(ToolsItem tool) =>
            tool && string.Equals(tool.name, SourceKnife, StringComparison.Ordinal);

        [HarmonyPatch(typeof(BlueprintData), nameof(BlueprintData.HasRequiredTool))]
        private static class RequiredKnife
        {
            private static void Postfix(BlueprintData __instance, Inventory __0, ref bool __result)
            {
                if (!__result && __0 && IsSourceKnife(__instance.m_RequiredTool))
                    __result = __0.GetNonRuinedItem(ItemDefinitions.BearClawKnife);
            }
        }

        [HarmonyPatch(typeof(BlueprintData), nameof(BlueprintData.GetToolsAvailableToCraft))]
        private static class AvailableKnife
        {
            private static void Postfix(BlueprintData __instance, Inventory __0,
                Il2CppSystem.Collections.Generic.List<GearItem> __1, ref bool __result)
            {
                if (!__0 || __1 == null || !__instance.HasRequiredTool(__0)) return;
                var knife = __0.GetNonRuinedItem(ItemDefinitions.BearClawKnife);
                if (!knife || __1.Contains(knife)) return;

                bool accepted = IsSourceKnife(__instance.m_RequiredTool);
                var optional = __instance.GetFilteredOptionalTools();
                if (!accepted && optional != null)
                    foreach (var tool in optional)
                        if (IsSourceKnife(tool)) { accepted = true; break; }

                if (!accepted) return;
                __1.Add(knife);
                __result = true;
            }
        }
    }
}

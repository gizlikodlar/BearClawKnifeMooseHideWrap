using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace BearClawKnifeMooseHideWrap
{
    internal static class ConditionSalvage
    {
        private const string KnifeData = "GearItemData_BearClawKnife";
        private const string WrapData = "GearItemData_MooseHideWrap";
        private static Yields fullKnife;
        private static Yields wornKnife;
        private static Yields fullWrap;
        private static Yields wornWrap;
        private static GearItem scheduledItem;
        private static Yields scheduledYields;

        internal static void Configure(GearItem knife, GearItem wrap, GearItem claw, GearItem hide,
            GearItem scrap, GearItem leather)
        {
            var knifeFull = new Yields((scrap, 1), (claw, 1));
            var knifeWorn = new Yields((scrap, 1));
            var wrapFull = new Yields((hide, 1));
            var wrapWorn = new Yields((leather, 2));
            knifeFull.Set(knife.GetComponent<Harvest>());
            wrapFull.Set(wrap.GetComponent<Harvest>());

            fullKnife = knifeFull;
            wornKnife = knifeWorn;
            fullWrap = wrapFull;
            wornWrap = wrapWorn;
        }

        internal static void ApplyYields(GearItem item)
        {
            var yields = item && item == scheduledItem ? scheduledYields : GetYields(item);
            yields?.Set(item.GetComponent<Harvest>());
        }

        private static Yields GetYields(GearItem item)
        {
            if (!item || !item.m_GearItemData || fullKnife == null) return null;
            return item.m_GearItemData.name switch
            {
                KnifeData => AtFullCondition(item) ? fullKnife : wornKnife,
                // Full clothing can drift slightly below 100% during native condition updates.
                WrapData => item.GetNormalizedCondition() >= 0.9995f ? fullWrap : wornWrap,
                _ => null
            };
        }

        private static bool AtFullCondition(GearItem item) => item.GetNormalizedCondition() >= 1f;

        private static void ClearScheduledYields()
        {
            scheduledItem = null;
            scheduledYields = null;
        }

        private sealed class Yields
        {
            private readonly Il2CppReferenceArray<GearItem> gear;
            private readonly Il2CppStructArray<int> units;

            internal Yields(params (GearItem Item, int Count)[] entries)
            {
                gear = new Il2CppReferenceArray<GearItem>(entries.Length);
                units = new Il2CppStructArray<int>(entries.Length);
                for (int i = 0; i < entries.Length; i++)
                {
                    gear[i] = entries[i].Item;
                    units[i] = entries[i].Count;
                }
            }

            internal void Set(Harvest harvest)
            {
                harvest.m_YieldGear = gear;
                harvest.m_YieldGearUnits = units;
            }
        }

        [HarmonyPatch(typeof(Panel_Inventory_Examine), nameof(Panel_Inventory_Examine.RefreshHarvest))]
        private static class RefreshPreview
        {
            private static void Prefix(Panel_Inventory_Examine __instance) => ApplyYields(__instance.m_GearItem);
        }

        [HarmonyPatch(typeof(Panel_Inventory_Examine), nameof(Panel_Inventory_Examine.StartHarvest))]
        private static class StartHarvest
        {
            private static void Prefix(Panel_Inventory_Examine __instance)
            {
                if (__instance.IsHarvesting()) return;
                var item = __instance.m_GearItem;
                scheduledYields = GetYields(item);
                scheduledItem = scheduledYields != null ? item : null;
                ApplyYields(item);
            }

            private static void Postfix(Panel_Inventory_Examine __instance)
            {
                if (!__instance.IsHarvesting()) ClearScheduledYields();
            }
        }

        [HarmonyPatch(typeof(Panel_Inventory_Examine), nameof(Panel_Inventory_Examine.OnProgressBarCancel))]
        private static class CancelHarvest
        {
            private static void Prefix() => ClearScheduledYields();
        }

        [HarmonyPatch(typeof(Panel_Inventory_Examine), nameof(Panel_Inventory_Examine.HarvestSuccessful))]
        private static class CompleteHarvest
        {
            private static void Prefix(Panel_Inventory_Examine __instance,
                out (Inventory Inventory, int Knives, int Claws, int GroundClaws) __state)
            {
                __state = default;
                var item = __instance.m_GearItem;
                var yields = item && item == scheduledItem ? scheduledYields : GetYields(item);
                ApplyYields(item);
                if (yields != fullKnife || yields == null || !item.m_InPlayerInventory)
                    return;

                var inventory = GameManager.GetInventoryComponent();
                if (!inventory) return;
                __state = (inventory, inventory.GetNumGearWithName(ItemDefinitions.BearClawKnife),
                    inventory.GetNumGearWithName(ItemDefinitions.BearClaw), CountGroundClaws());
            }

            private static void Postfix((Inventory Inventory, int Knives, int Claws, int GroundClaws) __state)
            {
                ClearScheduledYields();
                var inventory = __state.Inventory;
                if (!inventory || inventory.GetNumGearWithName(ItemDefinitions.BearClawKnife) >= __state.Knives ||
                    inventory.GetNumGearWithName(ItemDefinitions.BearClaw) > __state.Claws ||
                    CountGroundClaws() > __state.GroundClaws)
                    return;

                BearClawMod.TryGive(ItemDefinitions.BearClaw);
            }
        }

        private static int CountGroundClaws()
        {
            int count = 0;
            foreach (var item in UnityEngine.Object.FindObjectsByType<GearItem>(FindObjectsSortMode.None))
                if (item && !item.m_InPlayerInventory && item.m_GearItemData &&
                    item.m_GearItemData.name == "GearItemData_BearClaw")
                    count++;
            return count;
        }
    }
}

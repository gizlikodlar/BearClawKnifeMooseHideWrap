using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace BearClawKnifeMooseHideWrap
{
    [HarmonyPatch(typeof(Panel_Inventory_Examine), nameof(Panel_Inventory_Examine.HarvestSuccessful))]
    internal static class KnifeSalvageCompatibility
    {
        private static void Prefix(Panel_Inventory_Examine __instance,
            out (Inventory Inventory, int Knives, int Claws, int GroundClaws) __state)
        {
            __state = default;
            var item = __instance.m_GearItem;
            if (!item || !item.m_GearItemData || item.m_GearItemData.name != "GearItemData_BearClawKnife")
                return;

            var inventory = GameManager.GetInventoryComponent();
            if (!inventory) return;
            __state = (inventory,
                inventory.GetNumGearWithName(ItemDefinitions.BearClawKnife),
                inventory.GetNumGearWithName(ItemDefinitions.BearClaw),
                CountGroundClaws());
        }

        private static void Postfix((Inventory Inventory, int Knives, int Claws, int GroundClaws) __state)
        {
            var inventory = __state.Inventory;
            if (!inventory || inventory.GetNumGearWithName(ItemDefinitions.BearClawKnife) >= __state.Knives ||
                inventory.GetNumGearWithName(ItemDefinitions.BearClaw) > __state.Claws ||
                CountGroundClaws() > __state.GroundClaws)
                return;

            BearClawMod.TryGive(ItemDefinitions.BearClaw);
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

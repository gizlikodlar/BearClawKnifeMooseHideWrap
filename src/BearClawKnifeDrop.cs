using System.Collections;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;

namespace BearClawKnifeMooseHideWrap
{
    [HarmonyPatch(typeof(GearItem), nameof(GearItem.Drop))]
    internal static class BearClawKnifeDrop
    {
        private static void Postfix(GearItem __result)
        {
            if (__result && __result.name == ItemDefinitions.BearClawKnife)
                MelonCoroutines.Start(EnsureWorldVisibility(__result));
        }

        private static IEnumerator EnsureWorldVisibility(GearItem item)
        {
            // Native placement can change the object's activation again after Drop returns.
            yield return null;
            yield return null;
            if (item && !item.m_InPlayerInventory && !item.IsInsideContainer() &&
                !item.IsMarkedForNextUpdateDestroy() && !item.gameObject.activeSelf)
                item.gameObject.SetActive(true);
        }
    }
}

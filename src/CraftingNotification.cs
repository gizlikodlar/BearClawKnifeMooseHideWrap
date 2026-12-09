using System;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppTLD.Gear;

namespace BearClawKnifeMooseHideWrap
{
    internal static class CraftingNotification
    {
        private const string CraftedText = "GAMEPLAY_Crafted";
        private static CraftingReport activeReport;

        private sealed class CraftingReport
        {
            internal GearItem Output;
            internal Inventory Inventory;
            internal int InitialCount;
            internal int InitialUnits;
            internal IntPtr InitialResult;
            internal Panel_HUD Hud;
            internal GearMessage.GearMessageInfo Message;
            internal bool QueueFlag;
            internal bool HasMessage;
        }

        [HarmonyPatch(typeof(CraftingOperation), nameof(CraftingOperation.HandleSuccess))]
        private static class ReportCraftingSession
        {
            private static void Prefix(CraftingOperation __instance, out CraftingReport __state)
            {
                __state = activeReport;
                var blueprint = __instance.Blueprint;
                activeReport = null;
                if (!blueprint) return;

                var output = blueprint.m_CraftedResultGear;
                var inventory = GameManager.GetInventoryComponent();
                activeReport = new CraftingReport
                {
                    Output = output,
                    Inventory = inventory,
                    InitialCount = output && inventory ? inventory.GetNumGearWithName(output.name) : 0,
                    InitialUnits = __instance.m_UnitsCompleted,
                    InitialResult = __instance.LastCraftedItem?.Pointer ?? IntPtr.Zero
                };
            }

            private static void Finalizer(CraftingOperation __instance, CraftingReport __state, Exception __exception)
            {
                var report = activeReport;
                activeReport = __state;
                if (__exception != null || report == null) return;

                // A session can succeed with unfinished work. Use the native result and
                // unit count so non-inventory outputs and batches are covered as well.
                var result = __instance.LastCraftedItem;
                var gearResult = result?.TryCast<GearItem>();
                bool finishedResult = result != null && result.Pointer != report.InitialResult &&
                    (!gearResult || !gearResult.GetComponent<InProgressCraftItem>());
                bool completed = __instance.m_UnitsCompleted > report.InitialUnits || finishedResult ||
                    (report.Output && report.Inventory &&
                     report.Inventory.GetNumGearWithName(report.Output.name) > report.InitialCount);
                if (!completed) return;

                if (report.HasMessage)
                {
                    GearMessage.AddMessageToQueue(report.Hud, report.Message, report.QueueFlag);
                    return;
                }

                var gear = gearResult && !gearResult.GetComponent<InProgressCraftItem>() ? gearResult : report.Output;
                if (gear)
                    GearMessage.AddMessage(gear, Localization.Get(CraftedText), gear.DisplayName, false, false);
                else if (finishedResult)
                    GearMessage.AddMessage(result.GetObjectName(), Localization.Get(CraftedText),
                        result.GetCraftingDisplayName(), false, false);
            }
        }

        [HarmonyPatch(typeof(GearMessage), nameof(GearMessage.AddMessageToQueue))]
        private static class QueueCraftedNotification
        {
            private static bool Prefix(Panel_HUD __0, GearMessage.GearMessageInfo __1, bool __2)
            {
                var report = activeReport;
                if (report == null) return true;

                if (__1.m_HeaderText != CraftedText && __1.m_HeaderText != Localization.Get(CraftedText))
                    return true;

                // Defer the notification until native crafting has applied the session.
                report.Hud = __0;
                report.Message = __1;
                report.QueueFlag = __2;
                report.HasMessage = true;
                return false;
            }
        }
    }
}

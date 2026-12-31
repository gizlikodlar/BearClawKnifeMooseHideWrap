using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;
using Il2CppTLD.IntBackedUnit;
using UnityEngine;

namespace BearClawKnifeMooseHideWrap
{
    internal static class ClawHarvest
    {
        private const string SaveField = "\"BearClawKnifeMooseHideWrap_Claw\":";
        private const int ClawChancePercent = 15;
        private enum Roll { Absent, Available, Taken }

        private sealed class Claim
        {
            internal Roll State;
            internal Claim Parent;
            internal Claim Root => Parent == null ? this : Parent.Root;
        }

        private sealed class Record
        {
            internal readonly BodyHarvest Carcass;
            internal readonly Claim Claim;
            internal Roll State { get => Claim.Root.State; set => Claim.Root.State = value; }
            internal Record(BodyHarvest carcass, Claim claim) { Carcass = carcass; Claim = claim; }
        }

        private static readonly Dictionary<int, Record> Records = new();
        private static Panel_BodyHarvest currentPanel;
        private static bool clawSelected;
        private static Transform sourceRow;
        private static Transform clawRow;
        private static UILabel clawCount;
        private static UIButton increaseArrow;
        private static UIButton decreaseArrow;
        private static UIButton disabledHarvestButton;
        private static Record pendingClaw;

        private static bool measuringHideDuration;

        private static Record Find(BodyHarvest carcass)
        {
            if (!carcass) return null;
            return Records.TryGetValue(carcass.GetInstanceID(), out var record) && record.Carcass == carcass ? record : null;
        }

        private static void Save(BodyHarvest carcass, Roll roll)
        {
            if (!carcass) return;
            var record = Find(carcass);
            if (record == null)
                Records[carcass.GetInstanceID()] = new Record(carcass, new Claim { State = roll });
            else if (record.State != Roll.Taken)
                record.State = roll;
        }

        internal static void CheckSaveState(BodyHarvest carcass)
        {
            if (!carcass) throw new InvalidOperationException("The bear prefab has no carcass component.");
            foreach (Roll state in Enum.GetValues<Roll>())
            {
                Records.Remove(carcass.GetInstanceID());
                Save(carcass, state);
                string data = carcass.Serialize();
                if (string.IsNullOrWhiteSpace(data) || !data.Contains(SaveField, StringComparison.Ordinal))
                    throw new InvalidOperationException("Native carcass serialization did not contain the claw roll.");
                Records.Remove(carcass.GetInstanceID());
                carcass.Deserialize(data, false);
                if (Find(carcass)?.State != state)
                    throw new InvalidOperationException($"Native carcass deserialization did not restore {state}.");
            }
            Records.Remove(carcass.GetInstanceID());
        }

        internal static void Prune()
        {
            var removed = new List<int>();
            foreach (var entry in Records)
                if (!entry.Value.Carcass) removed.Add(entry.Key);
            foreach (int key in removed) Records.Remove(key);
        }

        private static void ResetPanel()
        {
            RestoreHarvestButton();
            currentPanel = null;
            if (clawRow)
            {
                clawRow.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(clawRow.gameObject);
            }
            clawRow = null;
            sourceRow = null;

            clawCount = null;
            increaseArrow = null;
            decreaseArrow = null;
            clawSelected = false;
        }

        private static void ShowRow(Panel_BodyHarvest panel)
        {
            var gut = panel.m_MenuItem_Gut;
            var hide = panel.m_MenuItem_Hide;
            var offset = gut.m_Label.transform.position - hide.m_Label.transform.position;
            sourceRow = gut.m_Label.transform.parent;
            clawRow = UnityEngine.Object.Instantiate(sourceRow.gameObject, sourceRow.parent, false).transform;
            clawRow.name = "MenuItem_BearClaw";
            clawRow.position += offset;

            FindRowCopy(gut.m_MeatTexture.transform).GetComponent<UITexture>().mainTexture = BearClawMod.BearClawPrefab?.GetInventoryIconTexture();
            FindRowCopy(gut.m_Label.transform).GetComponent<UILabel>().text = "BEAR CLAW";
            clawCount = FindRowCopy(gut.m_LabelItemAmount.transform).GetComponent<UILabel>();
            increaseArrow = BindArrow(FindRowCopy(gut.m_Button_Increase.transform).gameObject, true);
            decreaseArrow = BindArrow(FindRowCopy(gut.m_Button_Decrease.transform).gameObject, false);
            SetClawSelection(false);
        }

        private static Transform FindRowCopy(Transform source)
        {
            if (source == sourceRow) return clawRow;
            return FindRowCopy(source.parent).GetChild(source.GetSiblingIndex());
        }

        private static UIButton BindArrow(GameObject arrow, bool selected)
        {
            var button = arrow.GetComponent<UIButton>();
            var listener = arrow.GetComponent<UIEventListener>();
            if (listener) listener.onClick = null;
            if (button)
                EventDelegate.Set(button.onClick, new Action(() => SetClawSelection(selected)));
            else
                UIEventListener.Get(arrow).onClick = new Action<GameObject>(_ => SetClawSelection(selected));
            arrow.SetActive(true);
            return button;
        }

        private static void SetClawSelection(bool selected)
        {
            bool available = currentPanel && Find(currentPanel.m_BodyHarvest)?.State == Roll.Available;
            clawSelected = available && selected;
            if (clawCount) clawCount.text = available ? clawSelected ? "1 / 1 units" : "0 / 1 units" : "0 / 0 units";
            SetArrowAvailable(increaseArrow, available && !clawSelected);
            SetArrowAvailable(decreaseArrow, clawSelected);
            if (currentPanel)
            {
                currentPanel.RefreshEstimatedTimeLabel();
                RefreshHarvestButton(currentPanel);
            }
        }

        private static void SetArrowAvailable(UIButton arrow, bool available)
        {
            if (!arrow) return;
            arrow.isEnabled = available;
            // The separate arrow background stays visible when the foreground arrow is unavailable.
            arrow.gameObject.SetActive(available);
        }

        private static bool Grant(Record record)
        {
            if (record?.State != Roll.Available) return false;
            record.State = Roll.Taken;
            bool given = false;
            try { given = BearClawMod.TryGive(ItemDefinitions.BearClaw); }
            finally { if (!given) record.State = Roll.Available; }
            if (given)
            {
                var claw = BearClawMod.BearClawPrefab;
                GearMessage.AddMessage(claw, Localization.Get("GAMEPLAY_Harvested"), claw.DisplayName);
            }
            return given;
        }

        private static bool Selected(Panel_BodyHarvest panel) =>
            panel == currentPanel && clawSelected && panel.IsTabHarvestSelected()
            && Find(panel.m_BodyHarvest)?.State == Roll.Available;

        private static bool HasOtherSelection(Panel_BodyHarvest panel) =>
            panel.m_MenuItem_Meat.HarvestAmount > ItemWeight.Zero
            || panel.m_MenuItem_Hide.HarvestUnits > 0 || panel.m_MenuItem_Gut.HarvestUnits > 0;

        private static bool HasHideHarvestTool(Panel_BodyHarvest panel)
        {
            var tool = panel.GetSelectedTool();
            return tool && tool.GetNormalizedCondition() > 0 && tool.m_BodyHarvestItem
                && tool.m_BodyHarvestItem.m_HarvestHideMinutesPerUnit > 0f;
        }

        private static void RestoreHarvestButton()
        {
            // The game reuses this button. Undo only a disabled state set by this mod.
            if (disabledHarvestButton) disabledHarvestButton.isEnabled = true;
            disabledHarvestButton = null;
        }

        private static void RefreshHarvestButton(Panel_BodyHarvest panel)
        {
            if (panel != currentPanel || measuringHideDuration || panel.IsHarvestingOrQuartering()) return;
            if (!panel.IsTabHarvestSelected() || HasOtherSelection(panel) || (Selected(panel) && HasHideHarvestTool(panel)))
            {
                RestoreHarvestButton();
                return;
            }

            if (disabledHarvestButton || !panel.m_Mouse_Button_Harvest) return;
            var button = panel.m_Mouse_Button_Harvest.GetComponent<UIButton>();
            if (!button || !button.isEnabled) return;
            disabledHarvestButton = button;
            button.isEnabled = false;
        }

        [HarmonyPatch]
        private static class UpdateHarvestButton
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var panel = typeof(Panel_BodyHarvest);
                yield return AccessTools.Method(panel, nameof(Panel_BodyHarvest.Refresh));
                yield return AccessTools.Method(panel, nameof(Panel_BodyHarvest.RefreshToolSelection));
                yield return AccessTools.Method(panel, nameof(Panel_BodyHarvest.OnIncreaseMeatHarvest));
                yield return AccessTools.Method(panel, nameof(Panel_BodyHarvest.OnDecreaseMeatHarvest));
                yield return AccessTools.Method(panel, nameof(Panel_BodyHarvest.OnIncreaseHideHarvest));
                yield return AccessTools.Method(panel, nameof(Panel_BodyHarvest.OnDecreaseHideHarvest));
                yield return AccessTools.Method(panel, nameof(Panel_BodyHarvest.OnIncreaseGutHarvest));
                yield return AccessTools.Method(panel, nameof(Panel_BodyHarvest.OnDecreaseGutHarvest));
            }

            private static void Postfix(Panel_BodyHarvest __instance) => RefreshHarvestButton(__instance);
        }

        [HarmonyPatch(typeof(Panel_BodyHarvest), nameof(Panel_BodyHarvest.RefreshEstimatedTimeLabel))]
        private static class IncludeClawInEstimate
        {
            private static void Prefix(Panel_BodyHarvest __instance, out int? __state)
            {
                __state = null;
                if (measuringHideDuration || !Selected(__instance) || !HasHideHarvestTool(__instance)) return;
                var hide = __instance.m_MenuItem_Hide;
                __state = hide.HarvestUnits;
                measuringHideDuration = true;
                hide._HarvestUnits_k__BackingField = __state.Value + 1;
            }

            private static void Finalizer(Panel_BodyHarvest __instance, int? __state)
            {
                if (!__state.HasValue) return;
                __instance.m_MenuItem_Hide._HarvestUnits_k__BackingField = __state.Value;
                measuringHideDuration = false;
            }
        }

        [HarmonyPatch(typeof(Panel_BodyHarvest), nameof(Panel_BodyHarvest.GetHarvestDurationMinutes))]
        private static class IncludeClawTime
        {
            private static void Postfix(Panel_BodyHarvest __instance, ref float __result)
            {
                if (measuringHideDuration || !Selected(__instance) || !HasHideHarvestTool(__instance)) return;
                var hide = __instance.m_MenuItem_Hide;
                int originalUnits = hide.HarvestUnits;
                // Read the native total for one extra unit of hide without changing the UI selection.
                measuringHideDuration = true;
                try
                {
                    hide._HarvestUnits_k__BackingField = originalUnits + 1;
                    __result = __instance.GetHarvestDurationMinutes();
                }
                finally
                {
                    hide._HarvestUnits_k__BackingField = originalUnits;
                    measuringHideDuration = false;
                }
            }
        }

        [HarmonyPatch(typeof(Panel_BodyHarvest), nameof(Panel_BodyHarvest.OnHarvest))]
        private static class HarvestSelection
        {
            private static bool Prefix(Panel_BodyHarvest __instance)
            {
                if (!Selected(__instance)) return true;
                if (!HasHideHarvestTool(__instance))
                {
                    HUDMessage.AddMessage("Select a tool that can harvest hide to harvest the Bear Claw", false, false);
                    return false;
                }
                if (HasOtherSelection(__instance)) return true;
                if (!__instance.IsHarvestingOrQuartering() && __instance.HarvestTimeUnderLimit)
                    __instance.StartHarvest(Mathf.CeilToInt(__instance.GetHarvestDurationMinutes()), __instance.GetHarvestAudio());
                return false;
            }
        }

        [HarmonyPatch(typeof(Panel_BodyHarvest), nameof(Panel_BodyHarvest.StartHarvest))]
        private static class TrackCombinedHarvest
        {
            private static void Prefix(Panel_BodyHarvest __instance)
            {
                pendingClaw = Selected(__instance) ? Find(__instance.m_BodyHarvest) : null;
            }
        }

        [HarmonyPatch(typeof(Panel_BodyHarvest), nameof(Panel_BodyHarvest.InterruptHarvest))]
        private static class CancelCombinedHarvest
        {
            private static void Postfix() => pendingClaw = null;
        }

        [HarmonyPatch(typeof(Panel_BodyHarvest), nameof(Panel_BodyHarvest.HarvestSuccessful))]
        private static class CompleteCombinedHarvest
        {
            private static void Prefix(Panel_BodyHarvest __instance)
            {
                var record = pendingClaw;
                pendingClaw = null;
                if (record?.Carcass != __instance.m_BodyHarvest || !Grant(record)) return;
                SetClawSelection(false);
            }
        }

        [HarmonyPatch(typeof(Panel_BodyHarvest), nameof(Panel_BodyHarvest.QuarterSuccessful))]
        private static class CompleteQuarter
        {
            private static void Prefix(Panel_BodyHarvest __instance)
            {
                if (Grant(Find(__instance.m_BodyHarvest))) SetClawSelection(false);
            }
        }

        [HarmonyPatch(typeof(BaseAi), nameof(BaseAi.EnterDead))]
        private static class BearDeath
        {
            private static void Postfix(BaseAi __instance)
            {
                if (!BearClawMod.Ready || !__instance.Bear) return;
                var carcass = __instance.m_BodyHarvest;
                if (carcass && Find(carcass) == null)
                    Save(carcass, UnityEngine.Random.Range(0, 100) < ClawChancePercent ? Roll.Available : Roll.Absent);
            }
        }

        [HarmonyPatch(typeof(BodyHarvest), nameof(BodyHarvest.Copy))]
        private static class CarcassTransfer
        {
            private static void Postfix(BodyHarvest __0, BodyHarvest __1)
            {
                if (!__1 || Find(__0) is not Record source) return;
                var destination = Find(__1);
                if (destination == null)
                {
                    Records[__1.GetInstanceID()] = new Record(__1, source.Claim);
                    return;
                }

                // The live carcass and its replacement share one claim even when both already have records.
                var sourceClaim = source.Claim.Root;
                var destinationClaim = destination.Claim.Root;
                if (sourceClaim == destinationClaim) return;
                if (destinationClaim.State == Roll.Taken) sourceClaim.State = Roll.Taken;
                destinationClaim.Parent = sourceClaim;
            }
        }

        [HarmonyPatch(typeof(BodyHarvest), nameof(BodyHarvest.Serialize))]
        private static class SerializeCarcass
        {
            private static void Postfix(BodyHarvest __instance, ref string __result)
            {
                if (Find(__instance) is not Record record || string.IsNullOrWhiteSpace(__result)) return;
                string json = __result.TrimEnd();
                if (json[0] != '{' || json[^1] != '}') return;
                string body = json.Substring(0, json.Length - 1).TrimEnd();
                string separator = body[^1] == '{' ? "" : ",";
                __result = body + separator + SaveField + ((int)record.State).ToString(CultureInfo.InvariantCulture) + "}";
            }
        }

        [HarmonyPatch(typeof(BodyHarvest), nameof(BodyHarvest.Deserialize))]
        private static class DeserializeCarcass
        {
            private static void Prefix(BodyHarvest __instance, ref string __0)
            {
                if (string.IsNullOrWhiteSpace(__0)) return;
                string json = __0.TrimEnd();
                int start = json.LastIndexOf(SaveField, StringComparison.Ordinal);
                int value = start + SaveField.Length;
                if (start > 0 && value + 2 == json.Length && json[^1] == '}' && json[value] is >= '0' and <= '2' &&
                    (json[start - 1] == ',' || json[start - 1] == '{'))
                {
                    Save(__instance, (Roll)(json[value] - '0'));
                    __0 = json.Substring(0, json[start - 1] == ',' ? start - 1 : start) + "}";
                }
            }
        }

        [HarmonyPatch(typeof(Panel_BodyHarvest), nameof(Panel_BodyHarvest.Enable),
            new[] { typeof(bool), typeof(BodyHarvest), typeof(bool), typeof(ComingFromScreenCategory) })]
        private static class HarvestPanel
        {
            private static void Prefix() => ResetPanel();

            private static void Postfix(Panel_BodyHarvest __instance, bool __0)
            {
                if (!__0 || !__instance.IsEnabled()) return;
                currentPanel = __instance;
                if (Find(__instance.m_BodyHarvest) is Record record && record.State != Roll.Absent)
                    ShowRow(__instance);
                else
                    RefreshHarvestButton(__instance);
            }
        }

        [HarmonyPatch(typeof(Panel_BodyHarvest), nameof(Panel_BodyHarvest.Enable), new[] { typeof(bool) })]
        private static class CloseHarvestPanel
        {
            private static void Prefix(Panel_BodyHarvest __instance, bool __0)
            {
                if (!__0 && __instance == currentPanel) ResetPanel();
            }
        }
    }
}




using System;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppTLD.Gear;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace BearClawKnifeMooseHideWrap
{
    internal static class ItemDefinitions
    {
        internal const string BearClaw = "GEAR_BearClaw";
        internal const string BearClawKnife = "GEAR_BearClawKnife";
        internal const string MooseHideWrap = "GEAR_MooseHideWrap";
        internal const string CougarClaw = "GEAR_CougarClaw";
        internal const string CougarHideDried = "GEAR_CougarHideDried";
        internal const string MooseHideDried = "GEAR_MooseHideDried";
        internal const string GutDried = "GEAR_GutDried";

        internal static BlueprintData CreateRecipe(
            BlueprintData source, GearItem result, string originalIngredient, GearItem replacement)
        {
            if (!source || !result || !replacement)
                throw new ArgumentException("A source recipe, custom result, and replacement material are required.");

            var original = source.m_RequiredGear;
            var ingredients = new Il2CppReferenceArray<BlueprintData.RequiredGearItem>(original.Length);
            int replacements = 0;
            for (int i = 0; i < original.Length; i++)
            {
                var ingredient = original[i];
                bool replace = ingredient.m_Item &&
                    string.Equals(ingredient.m_Item.name, originalIngredient, StringComparison.Ordinal);
                if (replace)
                    replacements++;

                ingredients[i] = new BlueprintData.RequiredGearItem
                {
                    m_Item = replace ? replacement : ingredient.m_Item,
                    m_Count = ingredient.m_Count,
                    m_Weight = ingredient.m_Weight,
                    m_Units = ingredient.m_Units
                };
            }

            if (replacements != 1)
                throw new InvalidOperationException($"Expected one {originalIngredient} entry in {source.name}, found {replacements}.");

            var recipe = UnityEngine.Object.Instantiate(source);
            recipe.name = "BLUEPRINT_" + result.name;
            recipe.m_RequiredGear = ingredients;
            recipe.SetCraftedResult(result);
            recipe.m_CraftingIcon = source.m_CraftingIcon;
            recipe.m_Locked = false;
            recipe.m_IgnoreLockInSurvival = true;
            recipe.Locked = false;
            recipe.m_AppearsInStoryOnly = false;
            recipe.m_AppearsInSurvivalOnly = true;
            return recipe;
        }

        internal static void ReplaceSalvage(GearItem item, string originalId, GearItem replacement)
        {
            var harvest = item.GetComponent<Harvest>();
            if (!harvest) harvest = item.gameObject.AddComponent<Harvest>();
            var source = harvest.m_YieldGear;
            var counts = harvest.m_YieldGearUnits;
            int count = source?.Length ?? 0;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (source[i] && source[i].name == originalId) found = true;
            }

            int length = count + (found ? 0 : 1);
            var outputs = new Il2CppReferenceArray<GearItem>(length);
            var units = new Il2CppStructArray<int>(length);
            for (int i = 0; i < count; i++)
            {
                outputs[i] = source[i] && source[i].name == originalId ? replacement : source[i];
                units[i] = counts != null && i < counts.Length ? counts[i] : 1;
            }
            if (!found)
            {
                outputs[count] = replacement;
                units[count] = 1;
            }
            harvest.m_YieldGear = outputs;
            harvest.m_YieldGearUnits = units;
            item.m_Harvest = harvest;
        }

        internal static void ConfigureWrapRepair(
            Repairable customWrap, Repairable bearskinCoat, GearItem curedMooseHide, GearItem curedGut)
        {
            if (!customWrap || !bearskinCoat || !curedMooseHide || !curedGut)
                throw new ArgumentException("The custom wrap, Bearskin Coat, cured moose hide, and cured gut are required.");

            if (customWrap.Pointer == bearskinCoat.Pointer)
                throw new ArgumentException("The custom wrap must have its own repair component.");

            var materials = new Il2CppReferenceArray<GearItem>(2);
            materials[0] = curedMooseHide;
            materials[1] = curedGut;
            var units = new Il2CppStructArray<int>(2);
            units[0] = 1;
            units[1] = 1;

            customWrap.m_RequiredGear = materials;
            customWrap.m_RequiredGearUnits = units;
            customWrap.m_DurationMinutes = bearskinCoat.m_DurationMinutes;
            customWrap.m_ConditionIncrease = bearskinCoat.m_ConditionIncrease;
        }
    }
}







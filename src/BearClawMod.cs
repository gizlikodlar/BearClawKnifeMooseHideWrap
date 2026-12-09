using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppTLD.AddressableAssets;
using Il2CppTLD.Gear;
using Il2CppTLD.OptionalContent;
using Il2CppTLD.Platform;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using Object = UnityEngine.Object;

[assembly: MelonInfo(typeof(BearClawKnifeMooseHideWrap.BearClawMod), "Bear Claw Knife & Moose Hide Wrap", "0.9.30", "BearClawKnifeMooseHideWrap")]
[assembly: MelonGame("Hinterland", "TheLongDark")]
[assembly: HarmonyDontPatchAll]

namespace BearClawKnifeMooseHideWrap
{
    public sealed class BearClawMod : MelonMod
    {
        private const string ProviderId = "BearClawKnifeMooseHideWrap.Runtime";
        private static readonly Dictionary<string, Object> Assets = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> Text = new(StringComparer.Ordinal);
        private static readonly List<BlueprintData> Recipes = new();
        private static readonly Dictionary<string, Texture2D> InventoryIcons = new(StringComparer.Ordinal);
        private static GearItem cougarKnifeTimelineSource;
        internal static Texture2D BearClawIcon =>
            Assets.TryGetValue(ItemDefinitions.BearClaw, out var prefab)
                ? prefab.Cast<GameObject>().GetComponent<GearItem>().GetInventoryIconTexture()
                : null;
        private static ResourceLocationMap locations;
        private static Transform templateRoot;
        private static bool ready;
        private static MooseFurArt mooseFur;
        private const string SourcePaperDoll = "CLTH_HED_CougarWrap";
        private const string WrapPaperDollKey = "CLTH_HED_MooseHideWrap";
        private const string WrapCoverflowKey = "CLTH_HED_CVR_MooseHideWrap";
        private static readonly string[] PaperDollVariants = { "", "_dmg", "_F", "_dmg_F", "_blend", "_blend_F" };
        private static readonly Dictionary<int, (Material Original, Material Private, Texture OriginalTexture)> WornMaterials = new();
        private readonly System.Diagnostics.Stopwatch startupClock = new();
        private bool started;
        private static BearClawMod startupOwner;
        private bool startupComplete;
        private bool introObserved;
        private RenderTexture heldLogo;
        private Panel_MainMenu pendingSurvivalMenu;
        private Panel_Clothing wornPanel;
        private ClothingSlot wornWrapSlot;
        internal static bool Ready => ready;

        public override void OnInitializeMelon()
        {
            startupOwner = this;
            PatchStartupMenu(nameof(Panel_MainMenu.OnSandbox), nameof(WaitBeforeOpeningSurvival));
            PatchStartupMenu(nameof(Panel_MainMenu.UpdateFading), nameof(WaitBeforeFadingInMenu));
            HarmonyInstance.Patch(AccessTools.Method(typeof(Panel_MainMenu), nameof(Panel_MainMenu.ShouldDisableMainMenuButtons)),
                postfix: new HarmonyMethod(typeof(BearClawMod), nameof(DisableMenuDuringStartup)));
        }

        private void PatchStartupMenu(string method, string prefix) =>
            HarmonyInstance.Patch(AccessTools.Method(typeof(Panel_MainMenu), method),
                prefix: new HarmonyMethod(typeof(BearClawMod), prefix));

        public override void OnSceneWasUnloaded(int buildIndex, string sceneName) => ClawHarvest.Prune();

        private static bool WaitBeforeOpeningSurvival(Panel_MainMenu __instance)
        {
            var mod = startupOwner;
            if (mod == null || mod.startupComplete) return true;
            mod.pendingSurvivalMenu = __instance;
            return false;
        }

        private static bool WaitBeforeFadingInMenu() =>
            startupOwner == null || startupOwner.startupComplete || !startupOwner.introObserved || MoviePlayer.IsPlaying();

        private static void DisableMenuDuringStartup(ref bool __result)
        {
            if (startupOwner != null && startupOwner.started && !startupOwner.startupComplete)
                __result = true;
        }

        public override void OnUpdate()
        {
            if (ready) UpdateWornWrap();
            if (startupComplete && pendingSurvivalMenu)
            {
                var menu = pendingSurvivalMenu;
                pendingSurvivalMenu = null;
                if (InterfaceManager.IsMainMenuEnabled()) menu.OnSandbox();
            }
            if (startupComplete) return;

            var mainMenu = InterfaceManager.GetPanel<Panel_MainMenu>();
            if (!mainMenu) return;
            if (MoviePlayer.IsPlaying())
            {
                introObserved |= MoviePlayer.m_Filename?.IndexOf("intro_cards", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!introObserved) return;
                CaptureLogo();
            }
            else if (!introObserved && (!mainMenu.m_PlayedIntroMovie || mainMenu.ShouldDisableMainMenuButtons()))
            {
                return;
            }

            if (started) return;
            started = true;
            startupClock.Start();
            StartupTiming("Initialization requested");
            MelonCoroutines.Start(CompleteStartup());
        }

        private void CaptureLogo()
        {
            if (heldLogo) return;
            var player = MoviePlayer.m_Player;
            if (!player || !player.texture || player.length <= 0 || player.time < player.length * 0.84)
                return;
            var frame = player.texture;
            heldLogo = new RenderTexture(frame.width, frame.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(frame, heldLogo);
            StartupTiming("Captured the intro logo frame");
        }

        public override void OnGUI()
        {
            if (startupComplete || !heldLogo || MoviePlayer.IsPlaying() || Event.current.type != EventType.Repaint) return;
            var previous = GUI.depth;
            GUI.depth = int.MinValue;
            var viewport = new Rect(0, 0, Screen.width, Screen.height);
            GUI.DrawTexture(viewport, Texture2D.blackTexture);
            GUI.DrawTexture(viewport, heldLogo, ScaleMode.ScaleToFit, false);
            GUI.depth = previous;
        }

        private IEnumerator CompleteStartup()
        {
            var operations = new Stack<IEnumerator>();
            operations.Push(InitializeWithEntitlement());
            try
            {
                while (operations.Count != 0)
                {
                    var operation = operations.Peek();
                    bool more;
                    try { more = operation.MoveNext(); }
                    catch (Exception exception)
                    {
                        LoggerInstance.Error($"Mod startup failed: {exception}");
                        break;
                    }
                    if (!more)
                    {
                        (operations.Pop() as IDisposable)?.Dispose();
                        continue;
                    }
                    if (operation.Current is IEnumerator nested) operations.Push(nested);
                    else yield return operation.Current;
                }
            }
            finally
            {
                while (operations.Count != 0) (operations.Pop() as IDisposable)?.Dispose();
                startupComplete = true;
                if (heldLogo)
                {
                    heldLogo.Release();
                    Object.Destroy(heldLogo);
                    heldLogo = null;
                }
                StartupTiming("Released the main menu");
            }
        }

        private void StartupTiming(string stage) =>
            LoggerInstance.Msg($"Startup: {stage} at {startupClock.Elapsed.TotalMilliseconds:F0} ms, movie playing={MoviePlayer.IsPlaying()}.");

        private IEnumerator InitializeWithEntitlement()
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < deadline)
            {
                string denial;
                bool verified;
                try { verified = VerifyEntitlement(out denial); }
                catch (Exception exception)
                {
                    DisableForDlc("ownership check failed: " + exception.GetType().Name);
                    yield break;
                }
                if (verified)
                {
                    LoggerInstance.Msg("Tales from the Far Territory ownership and availability verified by the game's Steam OptionalContentManager.");
                    HarmonyInstance.PatchAll(typeof(BearClawMod).Assembly);
                    StartupTiming("Harmony patches installed");
                    yield return Initialize();
                    yield break;
                }
                if (denial != null)
                {
                    DisableForDlc(denial);
                    yield break;
                }
                yield return new WaitForSecondsRealtime(0.25f);
            }
            DisableForDlc("the game did not finish verifying the Steam DLC in time");
        }

        private static bool VerifyEntitlement(out string denial)
        {
            denial = null;
            var provider = PlatformManager.Provider;
            if (provider == null) return false;
            var steam = provider.TryCast<SteamPlatformProvider>();
            if (steam == null)
            {
                denial = "the active platform is not Steam";
                return false;
            }

            var content = OptionalContentManager.Instance;
            if (!SteamPlatformProvider.IsInitialized || content == null || !content.IsInitialized) return false;
            if (content.InitializationResult != OptionalContentProviderResult.Success)
            {
                denial = $"the game reported {content.InitializationResult}";
                return false;
            }
            var menu = InterfaceManager.GetPanel<Panel_MainMenu>();
            var config = menu ? menu.m_DLC01Config : null;
            if (!config) return false;
            if (!content.IsContentOwned(config))
            {
                denial = "the game did not report Tales from the Far Territory as owned";
                return false;
            }
            return content.IsReadyToBeUsed && content.CanUseContent(config);
        }

        private void DisableForDlc(string reason)
        {
            LoggerInstance.Warning($"Mod disabled: Tales from the Far Territory must be owned and available on Steam ({reason}).");
        }

        private IEnumerator Initialize()
        {
            var templates = new Dictionary<string, GameObject>();
            foreach (string key in new[]
            {
                ItemDefinitions.CougarClaw, "GEAR_CougarClawKnife", "GEAR_CougarWrap",
                "GEAR_BearSkinCoat", ItemDefinitions.MooseHideDried, ItemDefinitions.GutDried, "GEAR_MooseHideCloak", "GEAR_MooseHideBag",
                ItemDefinitions.ScrapMetal, ItemDefinitions.CuredLeather
            })
            {
                var handle = AssetHelper.SafeLoadAssetAsync<GameObject>(key, false);
                while (handle.IsValid() && !handle.IsDone) yield return null;
                if (!handle.IsValid() || handle.Status != AsyncOperationStatus.Succeeded || !handle.Result)
                {
                    LoggerInstance.Error($"Required game asset unavailable: {key}");
                    yield break;
                }
                templates.Add(key, handle.Result);
            }

            StartupTiming("Native prefab references loaded");
            var originals = new List<BlueprintData>();
            foreach (string key in new[] { "BLUEPRINT_GEAR_CougarClawKnife", "BLUEPRINT_GEAR_CougarWrap" })
            {
                var handle = AssetHelper.SafeLoadAssetAsync<BlueprintData>(key, false);
                while (handle.IsValid() && !handle.IsDone) yield return null;
                if (!handle.IsValid() || handle.Status != AsyncOperationStatus.Succeeded || !handle.Result)
                {
                    LoggerInstance.Error($"Required game recipe unavailable: {key}");
                    yield break;
                }
                originals.Add(handle.Result);
            }

            StartupTiming("Native recipe references loaded");
            var preview = AssetHelper.SafeLoadAssetAsync<Texture2D>("CLTH_HED_CVR_CougarWrap", false);
            while (preview.IsValid() && !preview.IsDone) yield return null;
            var previewTexture = preview.IsValid() && preview.Status == AsyncOperationStatus.Succeeded ? preview.Result : null;
            var damagedPreview = AssetHelper.SafeLoadAssetAsync<Texture2D>("CLTH_HED_CVR_CougarWrap_dmg", false);
            while (damagedPreview.IsValid() && !damagedPreview.IsDone) yield return null;
            var damagedPreviewTexture = damagedPreview.IsValid() && damagedPreview.Status == AsyncOperationStatus.Succeeded ? damagedPreview.Result : null;
            var paperDoll = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
            foreach (string suffix in PaperDollVariants)
            {
                var handle = AssetHelper.SafeLoadAssetAsync<Texture2D>(SourcePaperDoll + suffix, false);
                while (handle.IsValid() && !handle.IsDone) yield return null;
                if (handle.IsValid() && handle.Status == AsyncOperationStatus.Succeeded && handle.Result)
                    paperDoll.Add(suffix, handle.Result);
                else
                    LoggerInstance.Warning($"Clothing source texture unavailable: {SourcePaperDoll}{suffix}");
            }

            yield return Register(templates, originals, paperDoll, previewTexture, damagedPreviewTexture);
            StartupTiming("Items and recipes ready including startup self-tests");
        }

        private IEnumerator Register(Dictionary<string, GameObject> templates, List<BlueprintData> originals, Dictionary<string, Texture2D> paperDoll, Texture2D previewTexture, Texture2D damagedPreviewTexture)
        {
            StartupTiming("Native clothing textures loaded");
            var root = new GameObject("BearClawKnifeMooseHideWrap templates");
            root.SetActive(false);
            Object.DontDestroyOnLoad(root);
            templateRoot = root.transform;
            locations = new ResourceLocationMap(ProviderId, 12);

            GearItem claw = null;
            yield return CreateItem(templates[ItemDefinitions.CougarClaw], ItemDefinitions.BearClaw,
                "Bear Claw", "A thick, curved claw harvested from a bear.", item => claw = item);
            StartupTiming("Bear Claw prefab and art completed");
            var cougarKnifePrefab = templates["GEAR_CougarClawKnife"];
            cougarKnifeTimelineSource = cougarKnifePrefab.GetComponent<GearItem>();
            GearItem knife = null;
            yield return CreateItem(cougarKnifePrefab, ItemDefinitions.BearClawKnife,
                "Bear Claw Knife", "A bear claw bound to a carved wooden handle.", item => knife = item);
            StartupTiming("Bear Claw Knife prefab and art completed");
            var cloakSurface = FindSurface(templates["GEAR_MooseHideCloak"]);
            var bagSurface = FindSurface(templates["GEAR_MooseHideBag"]);
            var peltSurface = FindSurface(templates[ItemDefinitions.MooseHideDried]);
            LoggerInstance.Msg($"Moose texture references: cloak={cloakSurface?.name}, satchel={bagSurface?.name}, cured hide={peltSurface?.name}.");
            var donor = peltSurface ? peltSurface : cloakSurface;
            if (!donor) throw new InvalidOperationException("No native moose fur texture was available.");
            mooseFur = new MooseFurArt();
            yield return mooseFur.PrepareDonor(donor);
            if (previewTexture)
            {
                Texture2D coverflow = null;
                yield return mooseFur.Apply(previewTexture, false, texture => coverflow = texture);
                coverflow.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                AddAsset(WrapCoverflowKey, coverflow);
                if (damagedPreviewTexture)
                {
                    Texture2D damagedCoverflow = null;
                    yield return mooseFur.Apply(damagedPreviewTexture, false, texture => damagedCoverflow = texture);
                    damagedCoverflow.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    AddAsset(WrapCoverflowKey + "_dmg", damagedCoverflow);
                }
            }
            foreach (var layer in paperDoll)
            {
                var texture = layer.Value;
                if (!layer.Key.StartsWith("_blend", StringComparison.Ordinal))
                    yield return mooseFur.Apply(layer.Value, false, result => texture = result);
                if (texture != layer.Value)
                    texture.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                AddAsset(WrapPaperDollKey + layer.Key, texture);
                LoggerInstance.Msg($"Registered worn texture {WrapPaperDollKey}{layer.Key}: {layer.Value.name} -> {texture.name}.");
            }
            StartupTiming("Moose clothing textures composed");
            GearItem wrap = null;
            yield return CreateItem(templates["GEAR_CougarWrap"], ItemDefinitions.MooseHideWrap,
                "Moose Hide Wrap", "A hood made from cured moose hide, with long sides to cover the ears.", item => wrap = item);

            StartupTiming("Moose Hide Wrap prefab and art completed");
            ItemDefinitions.ConfigureWrapRepair(wrap.GetComponent<Repairable>(), templates["GEAR_BearSkinCoat"].GetComponent<Repairable>(),
                templates[ItemDefinitions.MooseHideDried].GetComponent<GearItem>(), templates[ItemDefinitions.GutDried].GetComponent<GearItem>());
            var sourceKnife = templates["GEAR_CougarClawKnife"].GetComponent<GearItem>();
            if (!knife.GetComponent<BodyHarvestItem>() || !knife.GetComponent<StruggleBonus>() ||
                !knife.GetComponent<Sharpenable>() || !knife.GetComponent<ToolsItem>())
                throw new InvalidOperationException("Bear Claw Knife is missing a native harvesting, struggle, sharpening, or crafting component.");
            CheckKnifeTimings(sourceKnife, knife);
            var sourceFps = sourceKnife.GetComponent<Il2CppTLD.Gameplay.FPSItem>();
            var customFps = knife.GetComponent<Il2CppTLD.Gameplay.FPSItem>();
            if ((bool)sourceFps != (bool)customFps ||
                (sourceFps && sourceFps.m_FPSWeaponPrefab?.RuntimeKey?.ToString() != customFps.m_FPSWeaponPrefab?.RuntimeKey?.ToString()))
                throw new InvalidOperationException("Bear Claw Knife first-person asset reference differs from the source.");
            LoggerInstance.Msg($"Knife components verified: carcass harvest, struggle, sharpening, crafting; FPS item={(bool)customFps}.");
            ConditionSalvage.Configure(knife, wrap, claw, templates[ItemDefinitions.MooseHideDried].GetComponent<GearItem>(),
                templates[ItemDefinitions.ScrapMetal].GetComponent<GearItem>(), templates[ItemDefinitions.CuredLeather].GetComponent<GearItem>());
            Recipes.Add(ItemDefinitions.CreateRecipe(originals[0], knife, ItemDefinitions.CougarClaw, claw));
            var wrapRecipe = ItemDefinitions.CreateRecipe(originals[1], wrap, ItemDefinitions.CougarHideDried,
                templates[ItemDefinitions.MooseHideDried].GetComponent<GearItem>());
            Recipes.Add(wrapRecipe);

            Addressables.AddResourceLocator(locations.Cast<IResourceLocator>());
            ready = true;
            AppendRecipes(BlueprintManager.Instance?.m_AllBlueprints);
            uConsole.RegisterCommand("bearclaw_add", "Add Bear Claw gear by ID", new Action(AddCommand));
            uConsole.RegisterCommand("bearclaw_check", "Check registered gear and recipes", new Action(() => CheckCommand(false)));
            LoggerInstance.Msg("Registered Bear Claw, Bear Claw Knife, Moose Hide Wrap, and both recipes.");
            StartupTiming("Starting item and recipe self-tests");
            CheckCommand(true);
            StartupTiming("Item and recipe self-tests completed");
            CheckCarcassRoundTrip();
            StartupTiming("Carcass self-test completed");
        }

        private void CheckKnifeTimings(GearItem original, GearItem knife)
        {
            var sourceHarvest = original.GetComponent<BodyHarvestItem>();
            var harvest = knife.GetComponent<BodyHarvestItem>();
            var sourceSharpen = original.GetComponent<Sharpenable>();
            var sharpen = knife.GetComponent<Sharpenable>();
            var sourceCraft = original.GetComponent<ToolsItem>();
            var craft = knife.GetComponent<ToolsItem>();
            if (sourceHarvest.m_HarvestMeatMinutesPerKG != harvest.m_HarvestMeatMinutesPerKG ||
                sourceHarvest.m_HarvestFrozenMeatMinutesPerKG != harvest.m_HarvestFrozenMeatMinutesPerKG ||
                sourceHarvest.m_HarvestHideMinutesPerUnit != harvest.m_HarvestHideMinutesPerUnit ||
                sourceHarvest.m_HarvestGutMinutesPerUnit != harvest.m_HarvestGutMinutesPerUnit ||
                sourceSharpen.m_DurationMinutesMin != sharpen.m_DurationMinutesMin ||
                sourceSharpen.m_DurationMinutesMax != sharpen.m_DurationMinutesMax ||
                sourceCraft.m_CraftingAndRepairTimeModifier != craft.m_CraftingAndRepairTimeModifier)
                LoggerInstance.Warning("Bear Claw Knife timing differs from Cougar Claw Knife.");
            else
                LoggerInstance.Msg($"Knife timing matches Cougar Claw Knife: meat={harvest.m_HarvestMeatMinutesPerKG} min/kg, frozen meat={harvest.m_HarvestFrozenMeatMinutesPerKG} min/kg, hide={harvest.m_HarvestHideMinutesPerUnit} min/unit, gut={harvest.m_HarvestGutMinutesPerUnit} min/unit, sharpening={sharpen.m_DurationMinutesMin}-{sharpen.m_DurationMinutesMax} min, crafting time modifier={craft.m_CraftingAndRepairTimeModifier}.");
        }

        private IEnumerator CreateItem(GameObject original, string id, string name, string description, Action<GearItem> complete)
        {
            var prefab = Object.Instantiate(original, templateRoot);
            prefab.name = id;
            var item = prefab.GetComponent<GearItem>();
            var data = Object.Instantiate(item.m_GearItemData);
            data.name = "GearItemData_" + id.Substring(5);
            string prefabKey = id switch
            {
                ItemDefinitions.BearClaw => "ad35d2a9942e41cb9ea3fd00df46380a",
                ItemDefinitions.BearClawKnife => "ee4193286f184253a22bc9da0cf949bb",
                ItemDefinitions.MooseHideWrap => "74990158c55841cbbd6070c72f126e7e",
                _ => throw new ArgumentException("Unexpected mod gear ID.", nameof(id))
            };
            data.m_PrefabReference = new AssetReferenceGearItem(prefabKey);
            Text.Add(id + "_Name", name);
            Text.Add(id + "_Description", description);
            data.m_LocalizedName = new LocalizedString { m_LocalizationID = id + "_Name" };
            data.m_LocalizedDescription = new LocalizedString { m_LocalizationID = id + "_Description" };
            item.m_DisplayNameOverrideLocID = id + "_Name";
            item.m_DescriptionOverrideLocID = id + "_Description";
            item.m_GearItemData = data;
            if (item.m_BlueprintItemUnlock)
            {
                Object.Destroy(item.m_BlueprintItemUnlock);
                item.m_BlueprintItemUnlock = null;
            }

            var sourceItem = original.GetComponent<GearItem>();
            var sourceData = sourceItem.GearItemData;
            var sourceIcon = sourceItem.GetInventoryIconTexture();
            if (!sourceIcon) throw new InvalidOperationException($"{id}: source inventory texture unavailable.");
            data.m_CoverFlowMainTexture = sourceData.m_CoverFlowMainTexture;
            data.m_CoverFlowDamageTexture = sourceData.m_CoverFlowDamageTexture;
            data.m_CoverFlowBlendTexture = sourceData.m_CoverFlowBlendTexture;
            data.m_CoverFlowOpenedTexture = sourceData.m_CoverFlowOpenedTexture;

            StartupTiming($"{id} prefab clone and metadata built");
            bool knife = id == ItemDefinitions.BearClawKnife;
            Texture2D selectedIcon = null;
            if (knife || id == ItemDefinitions.BearClaw)
            {
                yield return ApplyRuntimeMaterials(original, prefab, id);
                StartupTiming($"{id} claw materials ready");
                yield return RuntimeArt.TintClaw(sourceIcon, knife, false, result => selectedIcon = result);
            }
            else
            {
                yield return mooseFur.Apply(sourceIcon, false, result => selectedIcon = result);
            }
            StartupTiming($"{id} icon texture ready");
            var icon = ScriptableObject.CreateInstance<GearItemInventoryIconSimpleData>();
            icon.m_Icon = selectedIcon;
            data.m_IconData = icon;
            InventoryIcons.Add(data.name, selectedIcon);

            if (id == ItemDefinitions.MooseHideWrap)
            {
                var originalClothing = sourceItem.GetComponent<ClothingItem>();
                var customClothing = item.GetComponent<ClothingItem>();
                if (!originalClothing || !customClothing)
                    throw new InvalidOperationException("Moose Hide Wrap clothing component unavailable.");
                customClothing.m_PaperDollTextureName = WrapPaperDollReference(originalClothing.m_PaperDollTextureName);
                customClothing.m_PaperDollBlendmapName = WrapPaperDollReference(originalClothing.m_PaperDollBlendmapName);
                yield return ApplyWrapMaterials(prefab);
                StartupTiming($"{id} wrap materials ready");
                if (Assets.ContainsKey(WrapCoverflowKey))
                    LoggerInstance.Msg("Moose Hide Wrap right preview uses the native Cougar Wrap damage artwork and blend.");
            }

            if (item.GetInventoryIconTexture() != selectedIcon)
                throw new InvalidOperationException($"{id}: inventory texture could not be bound.");
            LoggerInstance.Msg(id == ItemDefinitions.BearClaw
                ? $"{id}: darkened native icon at {sourceIcon.width}x{sourceIcon.height}; dimensions and alpha preserved."
                : id == ItemDefinitions.MooseHideWrap
                    ? $"{id}: native icon canvas {sourceIcon.width}x{sourceIcon.height} with sampled moose pelt."
                    : $"{id}: native icon canvas ({sourceIcon.width}x{sourceIcon.height}) with a masked claw tint.");
            prefab.SetActive(true);

            AddAsset(id, prefab);
            AddAsset(prefabKey, prefab);
            AddAsset(data.name, data);
            complete(item);
        }

        private static Texture FindSurface(GameObject prefab)
        {
            foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                    if (material && material.mainTexture) return material.mainTexture;
            return null;
        }

        private IEnumerator ApplyWrapMaterials(GameObject prefab)
        {
            var copies = new Dictionary<int, Material>();
            foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
            {
                var source = renderer.sharedMaterials;
                var slots = new Il2CppReferenceArray<Material>(source.Length);
                for (int i = 0; i < source.Length; i++)
                {
                    var original = source[i];
                    if (!original || !original.mainTexture) { slots[i] = original; continue; }
                    if (!copies.TryGetValue(original.GetInstanceID(), out var material))
                    {
                        var originalTexture = original.mainTexture;
                        material = new Material(original) { name = "MooseHideWrap_" + original.name };
                        yield return mooseFur.Apply(originalTexture, true, texture => material.mainTexture = texture);
                        foreach (string property in material.GetTexturePropertyNames())
                            if (property.Equals("_DamageTex", StringComparison.OrdinalIgnoreCase) || property.Equals("_DmgTex", StringComparison.OrdinalIgnoreCase))
                                if (original.GetTexture(property) is Texture damageTexture && damageTexture)
                                    yield return mooseFur.Apply(damageTexture, true, texture => material.SetTexture(property, texture));
                        if (material.mainTexture == originalTexture || original.mainTexture != originalTexture)
                            throw new InvalidOperationException("Wrap material isolation failed.");
                        copies.Add(original.GetInstanceID(), material);
                    }
                    slots[i] = material;
                }
                renderer.sharedMaterials = slots;
            }
            if (copies.Count == 0) throw new InvalidOperationException("No wrap surface was available to retexture.");
            LoggerInstance.Msg($"Wrap: {copies.Count} private materials with native moose fur; the original mesh and UVs are retained.");
        }

        private static bool IsWrap(GearItem item) =>
            item && item.m_GearItemData && item.m_GearItemData.name == "GearItemData_MooseHideWrap";

        private static string WrapPaperDollReference(string source)
        {
            if (string.IsNullOrEmpty(source)) return source;
            string replacement = source.Replace(SourcePaperDoll, WrapPaperDollKey, StringComparison.Ordinal);
            return Assets.ContainsKey(replacement) ? replacement : source;
        }

        private void UpdateWornWrap()
        {
            if (!wornPanel) InterfaceManager.TryGetPanel(out wornPanel);
            ClothingSlot activeWrap = null;
            if (wornPanel && wornPanel.IsEnabled() && wornPanel.m_ClothingSlots != null)
                foreach (var slot in wornPanel.m_ClothingSlots)
                    if (slot && IsWrap(slot.m_GearItem))
                    {
                        activeWrap = slot;
                        break;
                    }

            if (wornWrapSlot && wornWrapSlot != activeWrap) RestoreWornMaterials(wornWrapSlot);
            wornWrapSlot = activeWrap;
            if (!activeWrap) return;

            var player = GameManager.GetPlayerManagerComponent();
            if (player) BindWornMaterials(activeWrap, activeWrap.m_GearItem, PlayerManager.m_VoicePersona == VoicePersona.Female);
        }

        private static void RestoreWornMaterials(ClothingSlot slot)
        {
            if (slot.m_PaperDollSlots == null) return;
            foreach (var widget in slot.m_PaperDollSlots)
            {
                if (!widget || !WornMaterials.Remove(widget.GetInstanceID(), out var state)) continue;
                if (widget.material == state.Private)
                {
                    widget.material = state.Original;
                    widget.mainTexture = state.OriginalTexture;
                }
                if (state.Private) Object.Destroy(state.Private);
            }
        }

        private static void BindWornMaterials(ClothingSlot slot, GearItem item, bool female)
        {
            if (!IsWrap(item) || slot.m_PaperDollSlots == null) return;
            string sex = female ? "_F" : "";
            if (!Assets.TryGetValue(WrapPaperDollKey + sex, out var normalAsset))
                return;

            var normal = normalAsset.Cast<Texture2D>();
            var damage = Assets.TryGetValue(WrapPaperDollKey + "_dmg" + sex, out var damagedAsset)
                ? damagedAsset.Cast<Texture2D>() : normal;
            if (!normal || !damage) return;
            foreach (var widget in slot.m_PaperDollSlots)
            {
                if (!widget || !widget.material) continue;
                int key = widget.GetInstanceID();
                var original = widget.material;
                if (!WornMaterials.TryGetValue(key, out var state) || original != state.Private)
                {
                    if (state.Private) Object.Destroy(state.Private);
                    state = (original, new Material(original), widget.mainTexture);
                    WornMaterials[key] = state;
                    widget.material = state.Private;
                }

                bool hasDamageTexture = state.Private.HasProperty(ClothingSlot.DAMAGE_TEXTURE_NAME);
                if (widget.mainTexture == normal && (!hasDamageTexture ||
                    state.Private.GetTexture(ClothingSlot.DAMAGE_TEXTURE_NAME) == damage))
                    continue;

                widget.mainTexture = normal;
                state.Private.SetTexture(ClothingSlot.MAIN_TEXTURE_NAME, normal);
                if (hasDamageTexture)
                    state.Private.SetTexture(ClothingSlot.DAMAGE_TEXTURE_NAME, damage);
            }
        }

        [HarmonyPatch(typeof(Panel_Clothing), nameof(Panel_Clothing.RefreshVisuals))]
        private static class RefreshWornWrap
        {
            private static void Postfix(Panel_Clothing __instance)
            {
                if (!ready || __instance.m_ClothingSlots == null) return;
                bool female = PlayerManager.m_VoicePersona == VoicePersona.Female;
                foreach (var slot in __instance.m_ClothingSlots)
                    if (slot && IsWrap(slot.m_GearItem))
                        BindWornMaterials(slot, slot.m_GearItem, female);
            }
        }

        [HarmonyPatch(typeof(ClothingSlot), nameof(ClothingSlot.ClearAndReleasePaperDollTextures))]
        private static class ClearWornWrap
        {
            private static void Prefix(ClothingSlot __instance) => RestoreWornMaterials(__instance);
        }

        [HarmonyPatch(typeof(ClothingSlot), nameof(ClothingSlot.SetPaperDollTexture))]
        private static class ChangeWornWrap
        {
            private static void Prefix(ClothingSlot __instance) => RestoreWornMaterials(__instance);
        }

        private static readonly Dictionary<int, (Material Original, Material Private, Texture Main, Texture Plain)> WrapPreviews = new();

        private static void RestoreWrapPreview(GearItemCoverflow entry)
        {
            if (!WrapPreviews.Remove(entry.GetInstanceID(), out var state)) return;
            if (entry.m_TextureWithDamage && entry.m_TextureWithDamage.material == state.Private)
            {
                entry.m_TextureWithDamage.material = state.Original;
                entry.m_TextureWithDamage.mainTexture = state.Main;
            }
            if (entry.m_TextureWithDamageMaterial == state.Private) entry.m_TextureWithDamageMaterial = state.Original;
            if (entry.m_Texture) entry.m_Texture.mainTexture = state.Plain;
            if (state.Private) Object.Destroy(state.Private);
        }

        private static void BindWrapPreview(GearItemCoverflow entry, GearItem item)
        {
            if (!IsWrap(item) || !Assets.TryGetValue(WrapCoverflowKey, out var asset) || !asset) return;
            var texture = asset.Cast<Texture2D>();
            var widget = entry.m_TextureWithDamage;
            if (!widget || !widget.material) return;
            int key = entry.GetInstanceID();
            var current = widget.material;
            if (!WrapPreviews.TryGetValue(key, out var state) || current != state.Private)
            {
                if (state.Private) Object.Destroy(state.Private);
                state = (current, new Material(current), widget.mainTexture, entry.m_Texture ? entry.m_Texture.mainTexture : null);
                WrapPreviews[key] = state;
                widget.material = state.Private;
                entry.m_TextureWithDamageMaterial = state.Private;
            }

            if (entry.m_Texture) entry.m_Texture.mainTexture = texture;
            widget.mainTexture = texture;
            var damage = Assets.TryGetValue(WrapCoverflowKey + "_dmg", out var damagedAsset)
                ? damagedAsset.Cast<Texture2D>() : texture;
            state.Private.SetTexture(GearItemCoverflow.DAMAGE_TEXTURE_NAME, damage);
            state.Private.SetFloat(GearItemCoverflow.BLENDAMOUNT_PARAM_NAME, item.GetDamageBlendValue());
        }

        [HarmonyPatch(typeof(GearItemCoverflow), nameof(GearItemCoverflow.SetGearItem))]
        private static class WrapPreviewSelection
        {
            private static void Prefix(GearItemCoverflow __instance) => RestoreWrapPreview(__instance);

            private static void Postfix(GearItemCoverflow __instance, GearItem __0) => BindWrapPreview(__instance, __0);
        }

        [HarmonyPatch(typeof(GearItemCoverflow), nameof(GearItemCoverflow.SetDamageTextures))]
        private static class WrapPreviewCondition
        {
            private static void Postfix(GearItemCoverflow __instance) => BindWrapPreview(__instance, __instance.m_GearItem);
        }

        [HarmonyPatch(typeof(Utils), nameof(Utils.GetGearCoverflowTexture))]
        private static class WrapInspectionTexture
        {
            private static void Postfix(GearItem __0, ref Texture2D __result)
            {
                if (IsWrap(__0) && Assets.TryGetValue(WrapCoverflowKey, out var preview))
                    __result = preview.Cast<Texture2D>();
                else if (__0 && __0.m_GearItemData && __0.m_GearItemData.name == "GearItemData_BearClawKnife" &&
                    InventoryIcons.TryGetValue(__0.m_GearItemData.name, out var knifeIcon))
                    __result = knifeIcon;
            }
        }

        [HarmonyPatch(typeof(Utils), nameof(Utils.GetGearCoverflowDamageTexture))]
        private static class WrapInspectionDamageTexture
        {
            private static void Postfix(GearItem __0, ref Texture2D __result)
            {
                if (IsWrap(__0) && Assets.TryGetValue(WrapCoverflowKey + "_dmg", out var damage))
                    __result = damage.Cast<Texture2D>();
            }
        }

        [HarmonyPatch(typeof(Il2CppTLD.Gameplay.BodyHarvestTimelineSet),
            nameof(Il2CppTLD.Gameplay.BodyHarvestTimelineSet.GetHarvestTimeline))]
        private static class BearKnifeHarvestTimeline
        {
            private static void Prefix(ref GearItem __0)
            {
                if (__0 && __0.name == ItemDefinitions.BearClawKnife && cougarKnifeTimelineSource)
                    __0 = cougarKnifeTimelineSource;
            }
        }

        [HarmonyPatch(typeof(TLD_SpawnedAnimationTrack), nameof(TLD_SpawnedAnimationTrack.SpawnObject))]
        private static class BearKnifeHarvestProp
        {
            private static void Postfix(TLD_SpawnedAnimationTrack __instance, GameObject __result)
            {
                if (!__result || __result.name != "OBJ_CougarClawKnife" || __instance.m_ParentGameObject)
                    return;

                var panel = InterfaceManager.GetPanel<Panel_BodyHarvest>();
                var tool = panel ? panel.GetSelectedTool() : null;
                if (!tool || tool.name != ItemDefinitions.BearClawKnife) return;
                var anchor = panel.m_BodyHarvestTimelineData.m_FPAnchor;
                var root = __instance.m_RootObject;
                if (!anchor || !root) return;

                // Keep the authored track motion relative to the same anchor as the first-person hands.
                __instance.m_ParentGameObject = anchor;
                root.transform.SetParent(anchor.transform, false);
            }
        }

        private IEnumerator ApplyRuntimeMaterials(GameObject original, GameObject prefab, string id)
        {
            var sourceMeshes = original.GetComponentsInChildren<MeshFilter>(true);
            var cloneMeshes = prefab.GetComponentsInChildren<MeshFilter>(true);
            var sourceSkins = original.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var cloneSkins = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (sourceMeshes.Length != cloneMeshes.Length || sourceSkins.Length != cloneSkins.Length)
                throw new InvalidOperationException($"{id}: cloned mesh hierarchy differs from its source.");
            for (int i = 0; i < sourceMeshes.Length; i++)
                if (sourceMeshes[i].sharedMesh != cloneMeshes[i].sharedMesh)
                    throw new InvalidOperationException($"{id}: mesh reference changed.");
            for (int i = 0; i < sourceSkins.Length; i++)
                if (sourceSkins[i].sharedMesh != cloneSkins[i].sharedMesh)
                    throw new InvalidOperationException($"{id}: skinned mesh reference changed.");

            var sources = original.GetComponentsInChildren<Renderer>(true);
            var clones = prefab.GetComponentsInChildren<Renderer>(true);
            if (sources.Length != clones.Length)
                throw new InvalidOperationException($"{id}: cloned renderer hierarchy differs from its source.");

            var materials = new Dictionary<int, Material>();
            int tinted = 0;


            bool knife = id == ItemDefinitions.BearClawKnife;
            for (int i = 0; i < clones.Length; i++)
            {
                var sourceSlots = sources[i].sharedMaterials;
                var slots = new Il2CppReferenceArray<Material>(sourceSlots.Length);
                for (int j = 0; j < sourceSlots.Length; j++)
                {
                    var source = sourceSlots[j];
                    if (!source) continue;
                    if (!materials.TryGetValue(source.GetInstanceID(), out var material))
                    {
                        material = new Material(source) { name = id + "_" + source.name };
                        materials.Add(source.GetInstanceID(), material);
                        if (source.mainTexture)
                        {
                            yield return RuntimeArt.TintClaw(source.mainTexture, knife, true, texture => material.mainTexture = texture);
                            tinted++;
                        }
                    }
                    slots[j] = material;
                }
                clones[i].sharedMaterials = slots;
                var originalAfter = sources[i].sharedMaterials;
                for (int j = 0; j < sourceSlots.Length; j++)
                    if (originalAfter[j] != sourceSlots[j] || (slots[j] && slots[j] == sourceSlots[j]))
                        throw new InvalidOperationException($"{id}: renderer material ownership check failed.");
            }
            LoggerInstance.Msg($"{id}: shared mesh references verified, {materials.Count} private materials, {tinted} tinted.");
        }

        private static void AddAsset(string key, Object asset)
        {
            Assets.Add(key, asset);
            locations.Add((Il2CppSystem.Object)key, new ResourceLocationBase(key, key, ProviderId,
                asset.GetIl2CppType(), Array.Empty<IResourceLocation>()).Cast<IResourceLocation>());
        }

        private void CheckCommand(bool roundTrip)
        {
            foreach (string id in new[] { ItemDefinitions.BearClaw, ItemDefinitions.BearClawKnife, ItemDefinitions.MooseHideWrap })
            {
                var handle = AssetHelper.SafeLoadAssetAsync<GameObject>(id, false);
                if (!handle.IsValid())
                {
                    LoggerInstance.Error($"{id}: invalid addressable handle.");
                    continue;
                }
                var prefab = handle.WaitForCompletion();
                var item = prefab ? prefab.GetComponent<GearItem>() : null;
                LoggerInstance.Msg(item
                    ? $"{id}: {item.DisplayName}, icon={item.GetInventoryIconTexture()?.width}, maxHP={item.GearItemData.MaxHP}"
                    : $"{id}: addressable load failed.");
                if (item && roundTrip) CheckGearRoundTrip(id);
                Addressables.Release(handle);
            }
            foreach (var recipe in Recipes)
                LoggerInstance.Msg($"{recipe.name}: {recipe.m_DurationMinutes} min, {recipe.m_RequiredCraftingLocation}, locked={recipe.Locked}");
        }

        private void CheckGearRoundTrip(string id)
        {
            GearItem first = null;
            GearItem restored = null;
            try
            {
                first = GearItem.InstantiateGearItem(id);
                if (!first) throw new InvalidOperationException("Native gear instantiation returned null.");
                first.SkipSpawnChanceRollInitialDecayAndAutoEvolve();
                first.SetNormalizedHP(0.73f, false);
                string serialized = first.SerializeToString();
                restored = GearItem.InstantiateAndDeserializeGearItem(id, serialized, templateRoot,
                    applyPositioningFix: false, preDeserializeCallback: null);
                if (!restored || !restored.name.StartsWith(id, StringComparison.Ordinal))
                    throw new InvalidOperationException("Native deserialization did not restore the custom gear.");
                if (Mathf.Abs(restored.GetNormalizedCondition() - 0.73f) > 0.01f)
                    throw new InvalidOperationException($"Unexpected restored condition: {restored.GetNormalizedCondition():P0}");
                LoggerInstance.Msg($"{id}: native instantiate / deserialize passed at {restored.GetNormalizedCondition():P0}.");
                if (id == ItemDefinitions.BearClawKnife)
                    CheckSalvageAfterRestore(restored, ItemDefinitions.ScrapMetal, 1, ItemDefinitions.BearClaw);
                else if (id == ItemDefinitions.MooseHideWrap)
                    CheckSalvageAfterRestore(restored, ItemDefinitions.CuredLeather, 2, ItemDefinitions.MooseHideDried);
                if (id == ItemDefinitions.MooseHideWrap)
                {
                    var repair = restored.GetComponent<Repairable>();
                    if (!repair || repair.m_RequiredGear.Length != 2 ||
                        repair.m_RequiredGear[0].name != ItemDefinitions.MooseHideDried ||
                        repair.m_RequiredGear[1].name != ItemDefinitions.GutDried ||
                        repair.m_RequiredGearUnits[0] != 1 || repair.m_RequiredGearUnits[1] != 1)
                        throw new InvalidOperationException("Custom wrap repair materials did not survive instantiation.");
                    LoggerInstance.Msg($"{id}: repair {repair.m_DurationMinutes} min / {repair.m_ConditionIncrease} condition, 1 cured moose hide + 1 cured gut.");
                }
            }
            catch (Exception exception)
            {
                LoggerInstance.Error($"{id}: instance/save smoke check failed. {exception}");
            }
            finally
            {
                if (first) Object.Destroy(first.gameObject);
                if (restored) Object.Destroy(restored.gameObject);
            }
        }

        private void CheckSalvageAfterRestore(GearItem restored, string wornOutput, int wornCount, string fullOutput)
        {
            ConditionSalvage.ApplyYields(restored);
            var harvest = restored.m_Harvest;
            if (harvest.YieldCount != 1 || harvest.GetPrefab(0).name != wornOutput || harvest.GetAmount(0) != wornCount)
                throw new InvalidOperationException("Incorrect worn-item salvage output after loading.");

            restored.SetNormalizedHP(1f, false);
            ConditionSalvage.ApplyYields(restored);
            int last = harvest.YieldCount - 1;
            if (last < 0 || harvest.GetPrefab(last).name != fullOutput || harvest.GetAmount(last) != 1)
                throw new InvalidOperationException("Missing full-condition salvage output after loading.");
            LoggerInstance.Msg($"{restored.name}: worn and full-condition salvage outputs verified after loading.");
        }

        private void CheckCarcassRoundTrip()
        {
            var handle = AssetHelper.SafeLoadAssetAsync<GameObject>("WILDLIFE_Bear", false);
            if (!handle.IsValid()) return;
            GameObject bear = null;
            try
            {
                var prefab = handle.WaitForCompletion();
                if (!prefab) throw new InvalidOperationException("Bear prefab is unavailable.");
                bear = Object.Instantiate(prefab, templateRoot);
                ClawHarvest.CheckSaveState(bear.GetComponentInChildren<BodyHarvest>(true));
                LoggerInstance.Msg("Bear claw absent / available / taken states passed native carcass serialization.");
            }
            catch (Exception exception)
            {
                LoggerInstance.Error($"Carcass save smoke check failed. {exception}");
            }
            finally
            {
                if (bear) Object.Destroy(bear);
                Addressables.Release(handle);
            }
        }

        private void AddCommand()
        {
            var args = uConsole.GetAllParameters();
            string id = args != null && args.Count > 0 ? ResolveConsoleGearId(args[0]) : null;
            if (id == null) uConsole.Log("Usage: bearclaw_add <bearclaw|bearclawknife|moosewrap> [quantity] [condition%]");
            else GiveFromConsole(id, args);
        }

        private static string ResolveConsoleGearId(string input)
        {
            if (input == null) return null;
            string name = input.Trim();
            if (!name.StartsWith("GEAR_", StringComparison.OrdinalIgnoreCase)) name = "GEAR_" + name;
            if (string.Equals(name, ItemDefinitions.BearClaw, StringComparison.OrdinalIgnoreCase)) return ItemDefinitions.BearClaw;
            if (string.Equals(name, ItemDefinitions.BearClawKnife, StringComparison.OrdinalIgnoreCase) ||
                name.Equals("GEAR_BearKnife", StringComparison.OrdinalIgnoreCase)) return ItemDefinitions.BearClawKnife;
            if (string.Equals(name, ItemDefinitions.MooseHideWrap, StringComparison.OrdinalIgnoreCase) ||
                name.Equals("GEAR_MooseWrap", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("GEAR_MouseWrap", StringComparison.OrdinalIgnoreCase)) return ItemDefinitions.MooseHideWrap;
            return null;
        }

        [HarmonyPatch(typeof(ConsoleManager), nameof(ConsoleManager.CONSOLE_gear_add))]
        private static class NativeAddCommand
        {
            private static bool Prefix()
            {
                if (!ready) return true;
                var args = uConsole.GetAllParameters();
                string id = args != null && args.Count > 0 ? ResolveConsoleGearId(args[0]) : null;
                if (id == null) return true;
                GiveFromConsole(id, args);
                return false;
            }
        }

        private static GearItem consoleStack;

        private static void GiveFromConsole(string id, Il2CppSystem.Collections.Generic.List<string> args)
        {
            int quantity = 1;
            float percent = 100f;
            if (args.Count > 3 ||
                (args.Count >= 2 && (!int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out quantity) || quantity < 1)) ||
                (args.Count == 3 && (!float.TryParse(args[2], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out percent) ||
                    !float.IsFinite(percent) || percent < 0f || percent > 100f)))
            {
                uConsole.Log("Usage: add <item> [positive quantity] [condition 0-100]");
                return;
            }

            if (!ready || InterfaceManager.IsMainMenuEnabled() || !GameManager.GetInventoryComponent())
            {
                uConsole.Log("Start or load a Survival career before adding an item.");
                return;
            }

            int added = 0;
            while (added < quantity)
            {
                int units = GiveItem(id, percent / 100f, quantity - added, true);
                if (units == 0) break;
                added += units;
            }
            string name = Assets[id].Cast<GameObject>().GetComponent<GearItem>().DisplayName;
            if (added == quantity) uConsole.Log($"Added {added} x {name} ({percent:0.##}%) to inventory.");
            else uConsole.Log($"Added {added} of {quantity} x {name} to inventory.");
        }

        internal static bool TryGive(string id) => GiveItem(id, 1f, 1, false) != 0;

        private static int GiveItem(string id, float condition, int remaining, bool fromConsole)
        {
            if (!ready || InterfaceManager.IsMainMenuEnabled()) return 0;
            var player = GameManager.GetPlayerManagerComponent();
            if (!player || !GameManager.GetInventoryComponent()) return 0;
            var item = GearItem.InstantiateGearItem(id);
            if (!item) return 0;
            item.SkipSpawnChanceRollInitialDecayAndAutoEvolve();
            item.SetNormalizedHP(condition, false);
            int units = 1;
            if (fromConsole && item.m_StackableItem)
            {
                units = remaining;
                item.m_StackableItem.m_Units = units;
                consoleStack = item;
            }
            GearItem received;
            try { received = player.AddItemToPlayerInventory(item, false, true); }
            finally { consoleStack = null; }
            // The game can return the existing stack while leaving the staged pickup in the scene.
            if (item && received != item && !item.m_InPlayerInventory)
                Object.Destroy(item.gameObject);
            return received ? units : 0;
        }

        [HarmonyPatch(typeof(StackableItem), nameof(StackableItem.CanStackItems))]
        private static class ConsoleStackCondition
        {
            private static void Postfix(GearItem __0, GearItem __1, ref bool __result)
            {
                // Keep console grants at their requested condition when older stacks already exist.
                if (__result && consoleStack && (__0 == consoleStack || __1 == consoleStack))
                    __result = Mathf.Approximately(__0.GetNormalizedCondition(), __1.GetNormalizedCondition());
            }
        }

        private static void AppendRecipes(Il2CppSystem.Collections.Generic.List<BlueprintData> destination)
        {
            if (!ready || destination == null) return;
            foreach (var recipe in Recipes)
                if (!destination.Contains(recipe)) destination.Add(recipe);
        }

        [HarmonyPatch(typeof(ResourceManager), nameof(ResourceManager.ProvideResource),
            new[] { typeof(IResourceLocation), typeof(Il2CppSystem.Type), typeof(bool) })]
        private static class RuntimeResource
        {
            private static bool Prefix(ResourceManager __instance, IResourceLocation __0,
                Il2CppSystem.Type __1, ref AsyncOperationHandle __result)
            {
                if (__0 == null || __0.ProviderId != ProviderId || !Assets.TryGetValue(__0.InternalId, out var asset))
                    return true;
                if (__1 == Il2CppType.Of<GameObject>())
                    __result = __instance.CreateCompletedOperation(asset.Cast<GameObject>(), null);
                else if (__1 == Il2CppType.Of<Texture2D>())
                    __result = __instance.CreateCompletedOperation(asset.Cast<Texture2D>(), null);
                else if (__1 == Il2CppType.Of<GearItemData>())
                    __result = __instance.CreateCompletedOperation(asset.Cast<GearItemData>(), null);
                else
                    __result = __instance.CreateCompletedOperation(asset, null);
                return false;
            }
        }

        [HarmonyPatch(typeof(Localization), nameof(Localization.Get), new[] { typeof(string) })]
        private static class CustomLocalization
        {
            private static bool Prefix(string __0, ref string __result) => __0 == null || !Text.TryGetValue(__0, out __result);
        }

        [HarmonyPatch(typeof(GearItem), nameof(GearItem.GetInventoryIconTexture))]
        private static class NativeInventoryIcon
        {
            private static bool Prefix(GearItem __instance, ref Texture2D __result)
            {
                var data = __instance.m_GearItemData;
                if (!data || !InventoryIcons.TryGetValue(data.name, out var icon)) return true;
                __result = icon;
                return false;
            }
        }


        [HarmonyPatch(typeof(BlueprintManager), nameof(BlueprintManager.GetAllBlueprints))]
        private static class CustomBlueprints
        {
            private static void Postfix(Il2CppSystem.Collections.Generic.List<BlueprintData> __result) => AppendRecipes(__result);
        }

        [HarmonyPatch(typeof(BlueprintManager), nameof(BlueprintManager.GetFilteredBlueprints))]
        private static class FilteredBlueprints
        {
            private static void Prefix(BlueprintManager __instance) => AppendRecipes(__instance.m_AllBlueprints);
        }

    }
}
























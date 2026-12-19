using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppTLD.AddressableAssets;
using Il2CppTLD.Gear;
using Il2CppTLD.OptionalContent;
using Il2CppTLD.Platform;
using MelonLoader;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using Object = UnityEngine.Object;

[assembly: MelonInfo(typeof(BearClawKnifeMooseHideWrap.BearClawMod), "Bear Claw Knife & Moose Hide Wrap", "1.0.1", "gizlikodlar")]
[assembly: MelonGame("Hinterland", "TheLongDark")]
[assembly: HarmonyDontPatchAll]

namespace BearClawKnifeMooseHideWrap
{
    public sealed class BearClawMod : MelonMod
    {
        private const string ProviderId = "BearClawKnifeMooseHideWrap.Runtime";
        private const string AddCommandName = "bearclaw_add";
        private const string CheckCommandName = "bearclaw_check";
        private const double EntitlementTimeoutSeconds = 30;
        private const double StartupTimeoutSeconds = 180;
        private const double DiagnosticsTimeoutSeconds = 30;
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
        private static MelonPreferences_Entry<bool> debugMode;
        private System.Diagnostics.Stopwatch startupClock;
        private double startupDeadline;
        private double initializationStartedAt;
        private HarmonyLib.Harmony startupMenuHarmony;
        private bool gameplayPatchesStarted;
        private IResourceLocator registeredLocator;
        private Il2CppSystem.Collections.Generic.List<BlueprintData> initialBlueprints;
        private readonly List<string> registeredCommands = new();
        private readonly List<AsyncOperationHandle> startupHandles = new();
        private readonly List<Object> startupAssets = new();
        private bool diagnosticsRunning;
        private bool started;
        private static BearClawMod startupOwner;
        private bool startupComplete;
        private bool introObserved;
        private RenderTexture heldLogo;
        private Panel_MainMenu pendingSurvivalMenu;
        private Panel_Clothing wornPanel;
        private ClothingSlot wornWrapSlot;
        internal static bool Ready => ready;
        internal static bool DebugEnabled => debugMode?.Value == true;
        internal static MelonLogger.Instance DiagnosticLogger => startupOwner.LoggerInstance;

        public override void OnInitializeMelon()
        {
            startupOwner = this;
            try
            {
                debugMode = MelonPreferences.CreateCategory("BearClaw").CreateEntry("DebugMode", false);
            }
            catch (Exception exception)
            {
                LoggerInstance.Warning($"Could not load the BearClaw debug preference: {exception}");
            }
            try
            {
                startupDeadline = Time.realtimeSinceStartupAsDouble + StartupTimeoutSeconds;
                startupMenuHarmony = new HarmonyLib.Harmony(HarmonyInstance.Id + ".StartupMenu");
                PatchStartupMenu(nameof(Panel_MainMenu.OnSandbox), nameof(WaitBeforeOpeningSurvival));
                PatchStartupMenu(nameof(Panel_MainMenu.UpdateFading), nameof(WaitBeforeFadingInMenu));
                var target = GetStartupMenuMethod(nameof(Panel_MainMenu.ShouldDisableMainMenuButtons));
                startupMenuHarmony.Patch(target,
                    postfix: new HarmonyMethod(typeof(BearClawMod), nameof(DisableMenuDuringStartup)));
            }
            catch (Exception exception)
            {
                LoggerInstance.Error($"Could not install the startup menu hooks: {exception}");
                FinishStartup();
            }
        }

        private void PatchStartupMenu(string method, string prefix) =>
            startupMenuHarmony.Patch(GetStartupMenuMethod(method),
                prefix: new HarmonyMethod(typeof(BearClawMod), prefix));

        private static System.Reflection.MethodInfo GetStartupMenuMethod(string method) =>
            AccessTools.Method(typeof(Panel_MainMenu), method)
            ?? throw new MissingMethodException(typeof(Panel_MainMenu).FullName, method);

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

            try
            {
                if (!ready) CheckStartupDeadline();
                UpdateStartup();
            }
            catch (Exception exception)
            {
                LoggerInstance.Error($"Mod startup failed: {exception}");
                FinishStartup();
            }
        }

        private void UpdateStartup()
        {
            var mainMenu = InterfaceManager.GetPanel<Panel_MainMenu>();
            if (!mainMenu) return;
            if (MoviePlayer.IsPlaying())
            {
                introObserved |= MoviePlayer.m_Filename?.IndexOf("intro_cards", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!introObserved) return;
                CaptureLogo();
            }
            else if (!introObserved &&
                ((!mainMenu.m_PlayedIntroMovie && !Panel_MainMenu.m_HasMainMenuFadedIn) || mainMenu.ShouldDisableMainMenuButtons()))
            {
                return;
            }

            if (started) return;
            started = true;
            initializationStartedAt = Time.realtimeSinceStartupAsDouble;
            if (DebugEnabled) startupClock = System.Diagnostics.Stopwatch.StartNew();
            LoggerInstance.Msg($"Initializing v{Info.Version}.");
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
                while (!startupComplete && operations.Count != 0)
                {
                    var operation = operations.Peek();
                    bool more;
                    object current;
                    try
                    {
                        if (!ready) CheckStartupDeadline();
                        more = operation.MoveNext();
                        current = more ? operation.Current : null;
                    }
                    catch (Exception exception)
                    {
                        LoggerInstance.Error($"Mod startup failed: {exception}");
                        break;
                    }
                    if (!more)
                    {
                        DisposeStartupOperation(operations.Pop());
                        continue;
                    }
                    if (current is IEnumerator nested) operations.Push(nested);
                    else yield return current;
                }
            }
            finally
            {
                while (operations.Count != 0) DisposeStartupOperation(operations.Pop());
                FinishStartup();
            }

            if (ready && DebugEnabled) MelonCoroutines.Start(CheckCommand(true));
        }

        private void CheckStartupDeadline()
        {
            if (Time.realtimeSinceStartupAsDouble >= startupDeadline)
                throw new TimeoutException($"Initialization did not finish within {StartupTimeoutSeconds:F0} seconds.");
        }

        private void DisposeStartupOperation(IEnumerator operation)
        {
            if (operation is IDisposable disposable)
                TryStartupCleanup("dispose the startup operation", disposable.Dispose);
        }

        private void FinishStartup()
        {
            if (startupComplete) return;
            startupComplete = true;
            if (!ready)
            {
                // Only a fresh user action should open Survival after a failed startup.
                pendingSurvivalMenu = null;
                RollBackRegistration();
                LoggerInstance.Warning("Mod content is unavailable. Keep backups and avoid resaving careers that contain this mod's items.");
            }

            if (startupMenuHarmony != null)
                TryStartupCleanup("remove the startup menu hooks", startupMenuHarmony.UnpatchSelf);
            if (heldLogo)
            {
                TryStartupCleanup("release the intro frame", heldLogo.Release);
                TryStartupCleanup("destroy the intro frame", () => Object.Destroy(heldLogo));
                heldLogo = null;
            }
            if (ready)
            {
                // Addressables retains the successful source loads for the mod's lifetime.
                startupHandles.Clear();
                startupAssets.Clear();
                initialBlueprints = null;
                LoggerInstance.Msg($"Registered {InventoryIcons.Count} items and {Recipes.Count} recipes. Initialization completed in {(Time.realtimeSinceStartupAsDouble - initializationStartedAt) * 1000:F0} ms.");
            }
            StartupTiming("Released the main menu");
        }

        private void RollBackRegistration()
        {
            foreach (string command in registeredCommands)
                TryStartupCleanup($"unregister {command}", () => uConsole.UnRegisterCommand(command));
            registeredCommands.Clear();

            if (initialBlueprints != null)
                foreach (var recipe in Recipes)
                    TryStartupCleanup("remove the staged recipe", () => initialBlueprints.Remove(recipe));
            initialBlueprints = null;
            if (registeredLocator != null)
                TryStartupCleanup("remove the mod resource locator", () => Addressables.RemoveResourceLocator(registeredLocator));
            registeredLocator = null;
            if (gameplayPatchesStarted)
                TryStartupCleanup("remove the mod gameplay hooks", HarmonyInstance.UnpatchSelf);

            if (templateRoot)
                TryStartupCleanup("destroy the mod templates", () => Object.Destroy(templateRoot.gameObject));
            templateRoot = null;
            for (int i = startupAssets.Count - 1; i >= 0; i--)
            {
                var asset = startupAssets[i];
                if (asset) TryStartupCleanup("destroy a staged mod asset", () => Object.Destroy(asset));
            }
            foreach (var handle in startupHandles)
                TryStartupCleanup("release a startup asset handle", () =>
                {
                    if (handle.IsValid()) Addressables.Release(handle);
                });
            startupAssets.Clear();
            startupHandles.Clear();
            Recipes.Clear();
            Assets.Clear();
            Text.Clear();
            InventoryIcons.Clear();
            locations = null;
            mooseFur = null;
            cougarKnifeTimelineSource = null;
        }

        private void TryStartupCleanup(string operation, Action cleanup)
        {
            try { cleanup(); }
            catch (Exception exception) { LoggerInstance.Error($"Could not {operation}: {exception}"); }
        }

        private void StartupTiming(string stage)
        {
            if (startupClock != null)
                LoggerInstance.Msg($"Startup: {stage} at {startupClock.Elapsed.TotalMilliseconds:F0} ms, movie playing={MoviePlayer.IsPlaying()}.");
        }

        private IEnumerator InitializeWithEntitlement()
        {
            double deadline = Time.realtimeSinceStartupAsDouble + EntitlementTimeoutSeconds;
            while (Time.realtimeSinceStartupAsDouble < deadline)
            {
                string denial;
                bool verified;
                try { verified = VerifyEntitlement(out denial); }
                catch (Exception exception)
                {
                    LoggerInstance.Error($"Could not verify the game's Steam DLC entitlement: {exception}");
                    yield break;
                }
                if (verified)
                {
                    LoggerInstance.Msg("Tales from the Far Territory ownership and availability verified by the game's Steam OptionalContentManager.");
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

        private AsyncOperationHandle<T> LoadStartupAsset<T>(string key) where T : Object
        {
            var handle = AssetHelper.SafeLoadAssetAsync<T>(key, false);
            if (handle.IsValid()) startupHandles.Add(handle);
            return handle;
        }

        internal static T TrackStartupAsset<T>(T asset) where T : Object
        {
            startupOwner.startupAssets.Add(asset);
            return asset;
        }

        private IEnumerator Initialize()
        {
            var templates = new Dictionary<string, GameObject>();
            foreach (string key in new[]
            {
                ItemDefinitions.CougarClaw, "GEAR_CougarClawKnife", "GEAR_CougarWrap",
                "GEAR_BearSkinCoat", ItemDefinitions.MooseHideDried, ItemDefinitions.GutDried, "GEAR_MooseHideCloak",
                ItemDefinitions.ScrapMetal, ItemDefinitions.CuredLeather
            })
            {
                var handle = LoadStartupAsset<GameObject>(key);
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
                var handle = LoadStartupAsset<BlueprintData>(key);
                while (handle.IsValid() && !handle.IsDone) yield return null;
                if (!handle.IsValid() || handle.Status != AsyncOperationStatus.Succeeded || !handle.Result)
                {
                    LoggerInstance.Error($"Required game recipe unavailable: {key}");
                    yield break;
                }
                originals.Add(handle.Result);
            }

            StartupTiming("Native recipe references loaded");
            var preview = LoadStartupAsset<Texture2D>("CLTH_HED_CVR_CougarWrap");
            while (preview.IsValid() && !preview.IsDone) yield return null;
            var previewTexture = preview.IsValid() && preview.Status == AsyncOperationStatus.Succeeded ? preview.Result : null;
            var damagedPreview = LoadStartupAsset<Texture2D>("CLTH_HED_CVR_CougarWrap_dmg");
            while (damagedPreview.IsValid() && !damagedPreview.IsDone) yield return null;
            var damagedPreviewTexture = damagedPreview.IsValid() && damagedPreview.Status == AsyncOperationStatus.Succeeded ? damagedPreview.Result : null;
            var paperDoll = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
            foreach (string suffix in PaperDollVariants)
            {
                var handle = LoadStartupAsset<Texture2D>(SourcePaperDoll + suffix);
                while (handle.IsValid() && !handle.IsDone) yield return null;
                if (handle.IsValid() && handle.Status == AsyncOperationStatus.Succeeded && handle.Result)
                    paperDoll.Add(suffix, handle.Result);
                else
                    LoggerInstance.Warning($"Clothing source texture unavailable: {SourcePaperDoll}{suffix}");
            }

            yield return Register(templates, originals, paperDoll, previewTexture, damagedPreviewTexture);
        }

        private IEnumerator Register(Dictionary<string, GameObject> templates, List<BlueprintData> originals, Dictionary<string, Texture2D> paperDoll, Texture2D previewTexture, Texture2D damagedPreviewTexture)
        {
            StartupTiming("Native clothing textures loaded");
            var root = new GameObject("BearClawKnifeMooseHideWrap templates");
            templateRoot = root.transform;
            root.SetActive(false);
            Object.DontDestroyOnLoad(root);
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
            var peltSurface = FindSurface(templates[ItemDefinitions.MooseHideDried]);
            if (DebugEnabled)
                LoggerInstance.Msg($"Moose texture references: cloak={cloakSurface?.name}, cured hide={peltSurface?.name}.");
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
                if (DebugEnabled)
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
            if (DebugEnabled)
                LoggerInstance.Msg($"Knife components verified: carcass harvest, struggle, sharpening, crafting; FPS item={(bool)customFps}.");
            var mooseHide = templates[ItemDefinitions.MooseHideDried].GetComponent<GearItem>();
            var scrap = templates[ItemDefinitions.ScrapMetal].GetComponent<GearItem>();
            var leather = templates[ItemDefinitions.CuredLeather].GetComponent<GearItem>();
            if (!claw || !knife.GetComponent<Harvest>() || !wrap.GetComponent<Harvest>() || !mooseHide || !scrap || !leather)
                throw new InvalidOperationException("A required mod item or salvage component is unavailable.");
            Recipes.Add(TrackStartupAsset(ItemDefinitions.CreateRecipe(originals[0], knife, ItemDefinitions.CougarClaw, claw)));
            var wrapRecipe = TrackStartupAsset(ItemDefinitions.CreateRecipe(originals[1], wrap, ItemDefinitions.CougarHideDried, mooseHide));
            Recipes.Add(wrapRecipe);

            // Publish on the main thread without yielding once all required assets are prepared.
            CheckStartupDeadline();
            gameplayPatchesStarted = true;
            HarmonyInstance.PatchAll(typeof(BearClawMod).Assembly);
            StartupTiming("Harmony patches installed");
            foreach (var item in new[] { claw, knife, wrap })
                if (item.GetInventoryIconTexture() != InventoryIcons[item.m_GearItemData.name])
                    throw new InvalidOperationException($"{item.name}: inventory texture could not be resolved.");

            registeredLocator = locations.Cast<IResourceLocator>();
            Addressables.AddResourceLocator(registeredLocator);
            initialBlueprints = BlueprintManager.Instance?.m_AllBlueprints;
            AppendRecipes(initialBlueprints);
            RegisterOwnedCommand(AddCommandName, "Add Bear Claw gear by ID", AddCommand);
            RegisterOwnedCommand(CheckCommandName, "Check registered gear and recipes", () => MelonCoroutines.Start(CheckCommand(false)));
            CheckStartupDeadline();
            ConditionSalvage.Configure(knife, wrap, claw, mooseHide, scrap, leather);
            ready = true;
        }

        private void RegisterOwnedCommand(string name, string description, Action action)
        {
            if (uConsole.m_CommandsDict?.ContainsKey(name) == true)
                throw new InvalidOperationException($"The console command {name} is already registered.");
            registeredCommands.Add(name);
            uConsole.RegisterCommand(name, description, action);
            if (uConsole.m_CommandsDict?.ContainsKey(name) != true)
                throw new InvalidOperationException($"Could not register the console command {name}.");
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
            else if (DebugEnabled)
                LoggerInstance.Msg($"Knife timing matches Cougar Claw Knife: meat={harvest.m_HarvestMeatMinutesPerKG} min/kg, frozen meat={harvest.m_HarvestFrozenMeatMinutesPerKG} min/kg, hide={harvest.m_HarvestHideMinutesPerUnit} min/unit, gut={harvest.m_HarvestGutMinutesPerUnit} min/unit, sharpening={sharpen.m_DurationMinutesMin}-{sharpen.m_DurationMinutesMax} min, crafting time modifier={craft.m_CraftingAndRepairTimeModifier}.");
        }

        private IEnumerator CreateItem(GameObject original, string id, string name, string description, Action<GearItem> complete)
        {
            var prefab = Object.Instantiate(original, templateRoot);
            prefab.name = id;
            var item = prefab.GetComponent<GearItem>();
            if (!item || !item.m_GearItemData)
                throw new InvalidOperationException($"{id}: required gear data is missing from the source prefab.");
            var data = TrackStartupAsset(Object.Instantiate(item.m_GearItemData));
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

            if (DebugEnabled) StartupTiming($"{id} prefab clone and metadata built");
            bool knife = id == ItemDefinitions.BearClawKnife;
            Texture2D selectedIcon = null;
            if (knife || id == ItemDefinitions.BearClaw)
            {
                yield return ApplyRuntimeMaterials(original, prefab, id);
                if (DebugEnabled) StartupTiming($"{id} claw materials ready");
                yield return RuntimeArt.TintClaw(sourceIcon, knife, false, result => selectedIcon = result);
            }
            else
            {
                yield return mooseFur.Apply(sourceIcon, false, result => selectedIcon = result);
            }
            if (DebugEnabled) StartupTiming($"{id} icon texture ready");
            if (!selectedIcon) throw new InvalidOperationException($"{id}: inventory texture could not be generated.");
            var icon = TrackStartupAsset(ScriptableObject.CreateInstance<GearItemInventoryIconSimpleData>());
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
                if (DebugEnabled) StartupTiming($"{id} wrap materials ready");
                if (DebugEnabled && Assets.ContainsKey(WrapCoverflowKey))
                    LoggerInstance.Msg("Moose Hide Wrap right preview uses the native Cougar Wrap damage artwork and blend.");
            }

            if (data.m_IconData != icon || icon.m_Icon != selectedIcon)
                throw new InvalidOperationException($"{id}: inventory texture could not be bound.");
            if (DebugEnabled)
                LoggerInstance.Msg($"{id}: generated an inventory icon at {sourceIcon.width}x{sourceIcon.height}.");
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
                        material = TrackStartupAsset(new Material(original) { name = "MooseHideWrap_" + original.name });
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
            if (DebugEnabled)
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

        private static readonly Dictionary<int, (Material Original, Material Private, Texture Main, Texture Plain, GearItemCoverflow Entry)> WrapPreviews = new();

        private static void RestoreWrapPreview(GearItemCoverflow entry)
        {
            if (entry && WrapPreviews.Remove(entry.GetInstanceID(), out var state)) ReleaseWrapPreview(state);
        }

        private static void ReleaseWrapPreview((Material Original, Material Private, Texture Main, Texture Plain, GearItemCoverflow Entry) state)
        {
            var entry = state.Entry;
            if (!entry)
            {
                if (state.Private) Object.Destroy(state.Private);
                return;
            }

            var widget = entry.m_TextureWithDamage;
            if (widget && widget.material == state.Private && state.Original)
            {
                widget.material = state.Original;
                widget.mainTexture = state.Main;
                if (entry.m_Texture) entry.m_Texture.mainTexture = state.Plain;
            }

            if (entry.m_TextureWithDamageMaterial == state.Private)
            {
                var current = widget ? widget.material : null;
                if (current && current != state.Private) entry.m_TextureWithDamageMaterial = current;
                else if (state.Original) entry.m_TextureWithDamageMaterial = state.Original;
            }

            // A destroyed original cannot be restored. Keep a live replacement if the game still uses it.
            if (state.Private && entry.m_TextureWithDamageMaterial != state.Private &&
                (!widget || widget.material != state.Private)) Object.Destroy(state.Private);
        }

        private static void RestoreAllWrapPreviews()
        {
            foreach (var state in WrapPreviews.Values) ReleaseWrapPreview(state);
            WrapPreviews.Clear();
        }

        private static void BindWrapPreview(GearItemCoverflow entry, GearItem item)
        {
            if (!IsWrap(item) || !Assets.TryGetValue(WrapCoverflowKey, out var asset) || !asset) return;
            var texture = asset.Cast<Texture2D>();
            var widget = entry.m_TextureWithDamage;
            if (!widget || !widget.material) return;
            int key = entry.GetInstanceID();
            var current = widget.material;
            if (!WrapPreviews.TryGetValue(key, out var state) || state.Entry != entry || current != state.Private)
            {
                WrapPreviews.Remove(key);
                ReleaseWrapPreview(state);
                current = widget.material;
                if (!current) return;
                state = (current, new Material(current), widget.mainTexture, entry.m_Texture ? entry.m_Texture.mainTexture : null, entry);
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

        [HarmonyPatch]
        private static class ClearWrapPreviewSelection
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(GearItemCoverflow), nameof(GearItemCoverflow.SetEmptySlot));
                yield return AccessTools.Method(typeof(GearItemCoverflow), nameof(GearItemCoverflow.SetDecorationItem));
            }

            private static void Prefix(GearItemCoverflow __instance) => RestoreWrapPreview(__instance);
        }

        [HarmonyPatch]
        private static class RestoreWrapPreviewsBeforeSceneChange
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(GameManager), nameof(GameManager.DoExitToMainMenu));
                yield return AccessTools.Method(typeof(GameManager), nameof(GameManager.LoadMainMenu));
                yield return AccessTools.Method(typeof(GameManager), nameof(GameManager.AsyncDirectLoadMainMenu));
                yield return AccessTools.Method(typeof(GameManager), nameof(GameManager.LoadScene));
            }

            private static void Prefix() => RestoreAllWrapPreviews();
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
            bool diagnostics = DebugEnabled;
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
                        material = TrackStartupAsset(new Material(source) { name = id + "_" + source.name });
                        materials.Add(source.GetInstanceID(), material);
                        if (source.mainTexture)
                        {
                            yield return RuntimeArt.TintClaw(source.mainTexture, knife, true, texture => material.mainTexture = texture);
                            if (diagnostics) tinted++;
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
            if (diagnostics)
                LoggerInstance.Msg($"{id}: shared mesh references verified, {materials.Count} private materials, {tinted} tinted.");
        }

        private static void AddAsset(string key, Object asset)
        {
            Assets.Add(key, asset);
            locations.Add((Il2CppSystem.Object)key, new ResourceLocationBase(key, key, ProviderId,
                asset.GetIl2CppType(), Array.Empty<IResourceLocation>()).Cast<IResourceLocation>());
        }

        private IEnumerator CheckCommand(bool roundTrip)
        {
            if (!ready || diagnosticsRunning) yield break;
            diagnosticsRunning = true;
            double deadline = Time.realtimeSinceStartupAsDouble + DiagnosticsTimeoutSeconds;
            try
            {
                foreach (string id in new[] { ItemDefinitions.BearClaw, ItemDefinitions.BearClawKnife, ItemDefinitions.MooseHideWrap })
                {
                    var handle = AssetHelper.SafeLoadAssetAsync<GameObject>(id, false);
                    try
                    {
                        while (handle.IsValid() && !handle.IsDone && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                        var prefab = GetDiagnosticPrefab(id, handle);
                        var item = prefab ? prefab.GetComponent<GearItem>() : null;
                        if (item)
                        {
                            LoggerInstance.Msg($"{id}: {item.DisplayName}, icon={item.GetInventoryIconTexture()?.width}, maxHP={item.GearItemData.MaxHP}");
                            if (roundTrip) CheckGearRoundTrip(id);
                        }
                        else if (prefab)
                            LoggerInstance.Error($"{id}: diagnostic prefab is missing a GearItem component.");
                    }
                    finally
                    {
                        if (handle.IsValid()) Addressables.Release(handle);
                    }
                }

                foreach (var recipe in Recipes)
                    LoggerInstance.Msg($"{recipe.name}: {recipe.m_DurationMinutes} min, {recipe.m_RequiredCraftingLocation}, locked={recipe.Locked}");

                if (!roundTrip) yield break;
                const string bearId = "WILDLIFE_Bear";
                var bearHandle = AssetHelper.SafeLoadAssetAsync<GameObject>(bearId, false);
                try
                {
                    while (bearHandle.IsValid() && !bearHandle.IsDone && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                    var prefab = GetDiagnosticPrefab(bearId, bearHandle);
                    if (prefab) CheckCarcassRoundTrip(prefab);
                }
                finally
                {
                    if (bearHandle.IsValid()) Addressables.Release(bearHandle);
                }
            }
            finally { diagnosticsRunning = false; }
        }

        private GameObject GetDiagnosticPrefab(string key, AsyncOperationHandle<GameObject> handle)
        {
            if (handle.IsValid() && handle.IsDone && handle.Status == AsyncOperationStatus.Succeeded && handle.Result)
                return handle.Result;
            LoggerInstance.Error($"{key}: diagnostic addressable load failed or timed out.");
            return null;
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

        private void CheckCarcassRoundTrip(GameObject prefab)
        {
            GameObject bear = null;
            try
            {
                bear = Object.Instantiate(prefab, templateRoot);
                ClawHarvest.CheckSaveState(bear.GetComponentInChildren<BodyHarvest>(true));
                LoggerInstance.Msg("Bear claw absent / available / taken states passed native carcass serialization.");
            }
            catch (Exception exception)
            {
                LoggerInstance.Error($"Carcass save smoke check failed. {exception}");
            }
            finally { if (bear) Object.Destroy(bear); }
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
            if (destination == null) return;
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
            private static void Postfix(Il2CppSystem.Collections.Generic.List<BlueprintData> __result)
            {
                if (ready) AppendRecipes(__result);
            }
        }

        [HarmonyPatch(typeof(BlueprintManager), nameof(BlueprintManager.GetFilteredBlueprints))]
        private static class FilteredBlueprints
        {
            private static void Prefix(BlueprintManager __instance)
            {
                if (ready) AppendRecipes(__instance.m_AllBlueprints);
            }
        }

    }
}
























using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Eremite;
using Eremite.Characters.Behaviours;
using Eremite.Characters.Villagers;
using Eremite.Controller;
using Eremite.Model.Sound;
using Eremite.Services;
using HarmonyLib;
using UnityEngine;
using UniverseLib;
using UniverseLib.UI;

namespace ATS.RenameVillager
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        public static Plugin Instance { get; private set; }
        private Harmony _harmony;
        private bool _active;
        private bool _uiReady;
        private static Dictionary<int, Villager> _roster;
        private static Type _newsFailure;
        private static Type _refreshFailure;
        internal static bool InSettlement => Instance && Instance._active && _roster != null;
        internal static bool UiAvailable => InSettlement && OverlayUiBase != null && OverlayUiBase.RootObject;
        private static bool RosterAvailable => UiAvailable && vPanel != null && vPanel.UIRoot;
        internal static bool Owns(Villager v) => InSettlement && v && _roster.TryGetValue(v.Id, out var current)
            && ReferenceEquals(v, current) && v.IsAlive();

        public static void LogInfo(object obj) { if (Instance) Instance.Logger.LogInfo(obj); }
        internal static void LogError(Exception error) { if (Instance) Instance.Logger.LogError(error); }

        internal static void LogWarning(string message) { if (Instance) Instance.Logger.LogWarning(message); }

        public static void UniverseLog(string obj, LogType lt)
        {
            if (!Instance) return;
            var message = $"UniverseLog [{lt}]: {obj}";
            if (lt == LogType.Warning) LogWarning(message);
            else if (lt is LogType.Error or LogType.Exception or LogType.Assert) Instance.Logger.LogError(message);
            else LogInfo(message);
        }

        public static UIBase OverlayUiBase { get; private set; }
        internal static VillagerUIPanel vPanel { get; private set; }
        internal static BuildingsUIPanel bPanel { get; private set; }

        private void Awake()
        {
            if (!ReferenceEquals(Instance, null)) return;
            Instance = this;
            try
            {
                PluginConfig.Initialize();
                OpinionsManager.LoadOpinions(Path.Combine(Paths.ConfigPath, "opinions.ini"));
                _harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
                _harmony.PatchAll(typeof(Plugin));
                Universe.Init(onInitialized: OnUiReady, logHandler: UniverseLog);
                _active = true;
                Logger.LogInfo($"Plugin {MyPluginInfo.PLUGIN_GUID} is loaded!");
            }
            catch (Exception error)
            {
                Logger.LogFatal(error);
                OnDestroy();
            }
        }

        // UniverseLib retains this delegate. Do not capture a plugin or settlement.
        private static void OnUiReady()
        {
            if (!Instance) return;
            Instance._uiReady = true;
            if (InSettlement) OpenRoster();
        }

        private void OnDestroy()
        {
            if (!ReferenceEquals(Instance, this)) return;
            _active = _uiReady = false;
            EndSettlement();
            OpinionsManager.Clear();
            PluginConfig.Reset();
            try
            {
                _harmony?.UnpatchSelf();
                _harmony = null;
                Instance = null;
            }
            catch (Exception error)
            {
                // Retain the handle for a retry; hooks are already inert.
                Logger.LogError(error);
            }
        }

        [HarmonyPatch(typeof(GameController), nameof(GameController.StartGame))]
        [HarmonyPostfix]
        private static void HookEveryGameStart()
        {
            if (!Instance || !Instance._active) return;
            try
            {
                var controller = GameController.Instance;
                var next = controller is UnityEngine.Object unity && !unity
                    ? null : controller?.GameServices?.VillagersService?.Villagers;
                if (!ReferenceEquals(next, _roster)) EndSettlement();
                _roster = next;
                if (_roster != null && Instance._uiReady) OpenRoster();
            }
            catch (Exception error)
            {
                LogError(error);
                EndSettlement();
            }
        }

        private static void OpenRoster()
        {
            try
            {
                // UniverseLib 1.5.1 owns the registration for the lifetime of the process.
                OverlayUiBase ??= UniversalUI.RegisterUI<UIBase>(MyPluginInfo.PLUGIN_GUID, null);
                if (OverlayUiBase == null || !OverlayUiBase.RootObject)
                    throw new InvalidOperationException("UniverseLib overlay is unavailable");
                if (vPanel != null && !vPanel.UIRoot) ReleasePanels();
                vPanel ??= new VillagerUIPanel(OverlayUiBase, _roster, PluginConfig.ShowPanel.Value.ToString());
                vPanel.SetActive(true);
                vPanel.RefreshPanel();
            }
            catch (Exception error)
            {
                LogError(error);
                ReleasePanels();
            }
        }

        [HarmonyPatch(typeof(GameController), nameof(GameController.OnDestroy))]
        [HarmonyPrefix]
        private static void HookEveryGameStop() => EndSettlement();

        private static void EndSettlement()
        {
            _roster = null;
            _newsFailure = _refreshFailure = null;
            ReleasePanels();
        }

        internal static void OpenBuildings(Villager villager)
        {
            if (!UiAvailable || !Owns(villager)) return;
            try
            {
                if (bPanel != null && !bPanel.UIRoot) ReleaseBuildings();
                bPanel ??= new BuildingsUIPanel(OverlayUiBase, villager);
                bPanel.Select(villager);
                bPanel.FillPanel();
                bPanel.SetActive(true);
            }
            catch (Exception error)
            {
                LogError(error);
                ReleaseBuildings();
            }
        }

        private static void ReleaseBuildings()
        {
            var buildings = bPanel;
            bPanel = null;
            buildings?.Detach();
            Release(buildings);
        }

        private static void ReleasePanels()
        {
            ReleaseBuildings();
            var villagers = vPanel;
            vPanel = null;
            villagers?.Detach();
            Release(villagers);
            try
            {
                if (OverlayUiBase != null && OverlayUiBase.RootObject && OverlayUiBase.Enabled)
                    UniversalUI.SetUIActive(MyPluginInfo.PLUGIN_GUID, false);
            }
            catch (Exception error) { LogError(error); }
        }

        private static void Release(UIPanel panel)
        {
            if (panel == null || !panel.UIRoot) return;
            try { panel.Destroy(); }
            catch (Exception error) { LogError(error); }
        }

        private static void ReportFailure(ref Type previous, Exception error)
        {
            if (previous == error.GetType()) return;
            previous = error.GetType();
            LogError(error);
        }

        internal static void RefreshRoster()
        {
            if (!RosterAvailable) return;
            try
            {
                vPanel.RefreshPanel();
                _refreshFailure = null;
            }
            catch (Exception error) { ReportFailure(ref _refreshFailure, error); }
        }

        [HarmonyPatch(typeof(Villager), nameof(Villager.SetUp))]
        [HarmonyPostfix]
        private static void onAddVillager()
        {
            RefreshRoster();
        }

        [HarmonyPatch(typeof(Villager), "Die", new Type[] {
            typeof(VillagerLossType),
            typeof(string),
            typeof(bool),
            typeof(float),
            typeof(SoundModel)
        })]
        [HarmonyPostfix]
        private static void onDelVillager()
        {
            RefreshRoster();
        }

        [HarmonyPatch(typeof(FulfillNeeds), nameof(FulfillNeeds.OnStart))]
        [HarmonyPostfix]
        private static void villagerIsHavingBreak(FulfillNeeds __instance)
        {
            if (!InSettlement || !PluginConfig.ShowOpinion) return;
            try
            {
                var villager = __instance?.villager;
                if (!Owns(villager)) return;
                var message = OpinionsManager.GetRandomOpinion(villager);
                if (message == null || Serviceable.NewsService == null) return;
                Serviceable.NewsService.PublishNews(message, message);
                _newsFailure = null;
            }
            catch (Exception error) { ReportFailure(ref _newsFailure, error); }
        }

        internal void Update()
        {
            if (!_active || !RosterAvailable)
                return;

            if (!GameController.IsGameActive || MB.InputService.IsLocked())
                return;
            if (PluginConfig.ShowPanel.Value.IsDown()) ShowPanel();
        }

        public static void ShowPanel()
        {
            if (!RosterAvailable) return;
            try { vPanel.ShowPanel(); }
            catch (Exception error) { LogError(error); }
        }
    }
}

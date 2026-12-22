using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using Eremite;
using Eremite.Characters.Behaviours;
using Eremite.Characters.Villagers;
using Eremite.Controller;
using Eremite.Model.Sound;
using HarmonyLib;
using UnityEngine;
using UniverseLib;

namespace ATS.RenameVillager
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        internal static Plugin Instance { get; private set; }
        private Harmony _harmony;
        private bool _active;
        private bool _uiReady;
        private static Dictionary<int, Villager> _roster;
        private static readonly OpinionTriggers Opinions = new(new System.Random());
        internal static bool InSettlement => Instance && Instance._active && _roster != null;
        internal static bool Owns(Villager v) => InSettlement && v && _roster.TryGetValue(v.Id, out var current)
            && ReferenceEquals(v, current) && v.IsAlive();

        private static void LogInfo(object obj) { if (Instance) Instance.Logger.LogInfo(obj); }
        internal static void LogError(Exception error) { if (Instance) Instance.Logger.LogError(error); }

        internal static void LogWarning(string message) { if (Instance) Instance.Logger.LogWarning(message); }

        internal static void UniverseLog(string obj, LogType lt)
        {
            if (!Instance) return;
            var message = $"UniverseLog [{lt}]: {obj}";
            if (lt == LogType.Warning) LogWarning(message);
            else if (lt is LogType.Error or LogType.Exception or LogType.Assert) Instance.Logger.LogError(message);
            else LogInfo(message);
        }

        private KeyboardShortcut _panelShortcut;

        private void UpdateShortcut(object sender, EventArgs args)
        {
            var key = PluginConfig.PanelHotkey.Value;
            _panelShortcut = new KeyboardShortcut((KeyCode)key);
            VillagerUI.Villagers?.SetHotkey(key.ToString());
        }

        private void Awake()
        {
            if (!ReferenceEquals(Instance, null)) return;
            Instance = this;
            try
            {
                PluginConfig.Initialize(Config);
                PluginConfig.PanelHotkey.SettingChanged += UpdateShortcut;
                UpdateShortcut(null, EventArgs.Empty);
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
            if (InSettlement) VillagerUI.Attach(_roster);
        }

        private void OnDestroy()
        {
            if (!ReferenceEquals(Instance, this)) return;
            _active = _uiReady = false;
            EndSettlement();
            OpinionsManager.Clear();
            if (PluginConfig.PanelHotkey != null) PluginConfig.PanelHotkey.SettingChanged -= UpdateShortcut;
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
        private static void OnSettlementStarted()
        {
            if (!Instance || !Instance._active) return;
            try
            {
                var controller = GameController.Instance;
                var next = controller is UnityEngine.Object unity && !unity
                    ? null : controller?.GameServices?.VillagersService?.Villagers;
                if (!ReferenceEquals(next, _roster))
                {
                    EndSettlement();
                    _roster = next;
                    if (next == null) return;
                    foreach (var villager in next.Values) RestoreAlias(villager);
                    Opinions.Update(next);
                }
                if (_roster != null && Instance._uiReady) VillagerUI.Attach(_roster);
            }
            catch (Exception error)
            {
                LogError(error);
                EndSettlement();
            }
        }

        private static void RestoreAlias(Villager villager)
        {
            try { VillagerEntry.RestoreAlias(villager); }
            catch (Exception error) { LogError(error); }
        }

        [HarmonyPatch(typeof(GameController), nameof(GameController.OnDestroy))]
        [HarmonyPrefix]
        private static void OnSettlementEnding() => EndSettlement();

        private static void EndSettlement()
        {
            _roster = null;
            Opinions.Reset();
            VillagerUI.Detach();
        }

        internal static void ReportFailure(ref Type previous, Exception error)
        {
            if (previous == error.GetType()) return;
            previous = error.GetType();
            LogError(error);
        }

        [HarmonyPatch(typeof(Villager), nameof(Villager.SetUp))]
        [HarmonyPostfix]
        private static void OnVillagerSetup(Villager __instance)
        {
            if (!InSettlement) return;
            RestoreAlias(__instance);
            VillagerUI.Invalidate();
        }

        [HarmonyPatch(typeof(Villager), "Die", new Type[] {
            typeof(VillagerLossType), typeof(string), typeof(bool), typeof(float), typeof(SoundModel)
        })]
        [HarmonyPrefix]
        private static void OnVillagerLeaving(Villager __instance, VillagerLossType __0)
        {
            if (__0 == VillagerLossType.Leave) Opinions.TrySpeak(__instance);
        }

        [HarmonyPatch(typeof(Villager), "Die", new Type[] {
            typeof(VillagerLossType),
            typeof(string),
            typeof(bool),
            typeof(float),
            typeof(SoundModel)
        })]
        [HarmonyPostfix]
        private static void OnVillagerDied()
        {
            if (InSettlement) VillagerUI.Invalidate();
        }

        [HarmonyPatch(typeof(FulfillNeeds), nameof(FulfillNeeds.OnStart))]
        [HarmonyPostfix]
        private static void OnBreakStarted(FulfillNeeds __instance) => Opinions.TrySpeak(__instance?.villager);

        internal void Update()
        {
            if (!InSettlement) return;
            Opinions.Update(_roster);
            if (!_uiReady) return;

            VillagerUI.Update();
            if (!GameController.IsGameActive || MB.InputService.IsLocked())
                return;
            if (_panelShortcut.IsDown()) VillagerUI.Toggle();
        }
    }
}

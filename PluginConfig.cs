using System;
using BepInEx.Configuration;
using UnityEngine;

namespace ATS.RenameVillager;

internal static class PluginConfig
{
    private static ConfigEntry<bool> _showOpinion;
    public static bool ShowOpinion
    {
        get => _showOpinion.Value && OpinionsManager.HasAnyOpinions;
        set
        {
            _showOpinion.Value = value;
            Plugin.Instance.Config.Save();
        }
    }

    internal static ConfigEntry<KeyboardShortcut> ShowPanel { get; private set; }

    private static ConfigEntry<int> _opinionThreshold;

    internal static void Initialize()
    {
        _showOpinion = BindConfigParam("ShowOpinion", false, "Show a message with a villager's opinion");
        _opinionThreshold = BindConfigParam("OpinionThreshold", 10, "Probability of villager's opinion (%)");
        ShowPanel = BindHotkey();
    }

    internal static void Reset()
    {
        ShowPanel = null;
        _showOpinion = null;
        _opinionThreshold = null;
    }
    public static int OpinionThreshold
    {
        get => _opinionThreshold.Value;
        set
        {
            _opinionThreshold.Value = value;
            Plugin.Instance.Config.Save();
        }
    }

    private static ConfigEntry<KeyboardShortcut> BindHotkey()
    {
        var renameVillagersPanelHotkeyDefault = new KeyboardShortcut(KeyCode.F9, Array.Empty<KeyCode>());
        return BindConfigParam(
            "RenameVillagersPanel",
            renameVillagersPanelHotkeyDefault,
            "Show Rename Villagers Panel"
        );

    }


    private static ConfigEntry<T> BindConfigParam<T>(string configDefinitionName, T defaultValue, string description)
    {
        var configDefinition = new ConfigDefinition(MyPluginInfo.PLUGIN_NAME, configDefinitionName);
        var configDescription = new ConfigDescription(description, null, []);
        var bind = Plugin.Instance.Config.Bind<T>(
            configDefinition,
            defaultValue,
            configDescription
        );
        return bind;
    }
}

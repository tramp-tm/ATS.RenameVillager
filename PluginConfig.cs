using BepInEx.Configuration;
using UnityEngine;

namespace ATS.RenameVillager;

// The Mods tab builds its dropdown from the configuration enum.
internal enum PanelKey
{
    F1 = KeyCode.F1, F2 = KeyCode.F2, F3 = KeyCode.F3, F4 = KeyCode.F4,
    F5 = KeyCode.F5, F6 = KeyCode.F6, F7 = KeyCode.F7, F8 = KeyCode.F8,
    F9 = KeyCode.F9, F10 = KeyCode.F10, F11 = KeyCode.F11, F12 = KeyCode.F12
}

internal static class PluginConfig
{
    internal static ConfigEntry<bool> ShowOpinion { get; private set; }
    internal static ConfigEntry<int> OpinionThreshold { get; private set; }
    internal static ConfigEntry<PanelKey> PanelHotkey { get; private set; }

    internal static void Initialize(ConfigFile config)
    {
        ConfigEntry<T> Bind<T>(string key, T value, string description, AcceptableValueBase range = null) =>
            config.Bind(new ConfigDefinition(MyPluginInfo.PLUGIN_NAME, key), value, new ConfigDescription(description, range));

        ShowOpinion = Bind("ShowOpinion", false, "Show a message with a villager's opinion");
        OpinionThreshold = Bind("OpinionThreshold", 10, "Probability of villager's opinion (%)",
            new AcceptableValueRange<int>(0, 100));
        PanelHotkey = Bind("RenameVillagersPanel", PanelKey.F9, "Toggle the villagers panel (F1-F12)");
        NormalizeHotkey(null, System.EventArgs.Empty);
        PanelHotkey.SettingChanged += NormalizeHotkey;
    }

    internal static void Reset()
    {
        if (PanelHotkey != null) PanelHotkey.SettingChanged -= NormalizeHotkey;
        ShowOpinion = null;
        OpinionThreshold = null;
        PanelHotkey = null;
    }

    private static void NormalizeHotkey(object sender, System.EventArgs args)
    {
        if (!System.Enum.IsDefined(typeof(PanelKey), PanelHotkey.Value)) PanelHotkey.Value = PanelKey.F9;
    }
}

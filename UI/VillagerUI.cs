using System;
using System.Collections.Generic;
using Eremite.Buildings;
using Eremite.Characters.Villagers;
using UniverseLib.UI;

namespace ATS.RenameVillager;

internal static class VillagerUI
{
    // UniverseLib registers the overlay once per process. Panels belong to one settlement.
    private static UIBase _overlay;
    private static Dictionary<int, Villager> _roster;
    private static bool _dirty;
    private static Type _refreshFailure;
    internal static VillagerUIPanel Villagers { get; private set; }
    private static ChooserPanel _chooser;
    internal static BuildingsUIPanel Buildings => _chooser as BuildingsUIPanel;
    internal static HousesUIPanel Houses => _chooser as HousesUIPanel;
    internal static bool Available => _roster != null && _overlay != null && _overlay.RootObject;
    private static bool HasRoster => Available && Villagers != null && Villagers.UIRoot;

    internal static void Attach(Dictionary<int, Villager> roster)
    {
        _roster = roster;
        OpenRoster(false);
    }

    internal static void Detach()
    {
        _roster = null;
        _dirty = false;
        _refreshFailure = null;
        ReleasePanels();
    }

    private static void OpenRoster(bool show)
    {
        try
        {
            _overlay ??= UniversalUI.RegisterUI<UIBase>(MyPluginInfo.PLUGIN_GUID, null);
            if (!Available) throw new InvalidOperationException("UniverseLib overlay is unavailable");
            if (Villagers != null && !Villagers.UIRoot) ReleasePanels();
            if (show && !_overlay.Enabled) UniversalUI.SetUIActive(MyPluginInfo.PLUGIN_GUID, true);
            Villagers ??= new VillagerUIPanel(_overlay, _roster, PluginConfig.PanelHotkey.Value.ToString());
            Villagers.SetActive(true);
            RefreshRoster();
        }
        catch (Exception error)
        {
            Plugin.LogError(error);
            ReleasePanels();
        }
    }

    internal static void Toggle()
    {
        if (_roster == null) return;
        if (!HasRoster)
        {
            if (_overlay == null || _overlay.RootObject) OpenRoster(true);
            return;
        }
        try
        {
            Villagers.ShowStatus("");
            if (_overlay.Enabled) ReleaseChooser();
            UniversalUI.SetUIActive(MyPluginInfo.PLUGIN_GUID, !_overlay.Enabled);
            if (_overlay.Enabled) RefreshRoster();
        }
        catch (Exception error) { Plugin.LogError(error); }
    }

    internal static void Invalidate() => _dirty = true;

    internal static void Update()
    {
        if (_chooser != null && (!HasRoster || !_overlay.Enabled || !_chooser.UIRoot || !_chooser.Enabled
            || !Plugin.Owns(_chooser.CurrentVillager))) ReleaseChooser();
        if (_dirty) RefreshRoster();
    }

    internal static void RefreshRoster()
    {
        if (!HasRoster || !_overlay.Enabled) return;
        _dirty = false;
        try
        {
            Villagers.RefreshPanel();
            _refreshFailure = null;
        }
        catch (Exception error)
        {
            Plugin.ReportFailure(ref _refreshFailure, error);
            ReleasePanels();
        }
    }

    internal static void OpenBuildings(Villager villager, bool unavailable = false) =>
        OpenChooser(villager, () => new BuildingsUIPanel(_overlay, Assign), unavailable);

    internal static Villager Resident(int id) =>
        _roster != null && _roster.TryGetValue(id, out var v) && Plugin.Owns(v) ? v : null;

    internal static void OpenHouses(Villager villager) =>
        OpenChooser(villager, () => new HousesUIPanel(_overlay), false);

    private static void OpenChooser<T>(Villager villager, Func<T> create, bool unavailable) where T : ChooserPanel
    {
        if (!HasRoster || !_overlay.Enabled || !Plugin.Owns(villager) || villager.state == null) return;
        try
        {
            if (_chooser is not T || !_chooser.UIRoot || !_chooser.Enabled
                || (!unavailable && !ReferenceEquals(_chooser.CurrentVillager, villager))) ReleaseChooser();
            Villagers.ShowStatus("");
            if (_chooser == null)
            {
                _chooser = create();
                _overlay.Panels.OnClickedOutsidePanels += CancelSelection;
                _overlay.Panels.OnPanelsReordered += CheckChooserFocus;
            }
            _chooser.Select(villager);
            _chooser.SetActive(true);
            _chooser.FillPanel(unavailable);
        }
        catch (Exception error)
        {
            Plugin.LogError(error);
            ReleaseChooser();
        }
    }

    private static void Assign(ProductionBuilding target)
    {
        var panel = Buildings;
        var villager = panel?.CurrentVillager;
        if (!Plugin.Owns(villager) || !panel.UIRoot) return;
        // Consume before calling the game: service callbacks can change the selection.
        panel.Select(null);
        var result = WorkplaceAssignment.Transfer(villager, target);
        if (panel != Buildings || !panel.UIRoot || panel.CurrentVillager) return;
        if (!Plugin.Owns(villager))
        {
            ReleaseChooser();
            return;
        }
        if (result == AssignmentResult.Unavailable)
        {
            OpenBuildings(villager, unavailable: true);
            return;
        }
        ReleaseChooser();
        RefreshRoster();
        var message = result switch
        {
            AssignmentResult.Success when target => PanelText.Assigned + target.DisplayName,
            AssignmentResult.Restored => PanelText.Restored,
            _ => PanelText.Failed
        };
        Villagers?.ShowStatus($"{PanelText.Resident(villager)}: {message}");
    }

    private static void CheckChooserFocus()
    {
        if (HasRoster && _chooser != null && _chooser.UIRoot
            && Villagers.UIRoot.transform.GetSiblingIndex() > _chooser.UIRoot.transform.GetSiblingIndex())
            CancelSelection();
    }

    private static void CancelSelection()
    {
        // Clear the selection now. Destroy in Update, outside UniverseLib panel iteration.
        if (_chooser != null && _chooser.UIRoot) _chooser.SetActive(false);
    }

    private static void ReleaseChooser()
    {
        var panel = _chooser;
        if (panel == null) return;
        _chooser = null;
        _overlay.Panels.OnClickedOutsidePanels -= CancelSelection;
        _overlay.Panels.OnPanelsReordered -= CheckChooserFocus;
        Release(panel);
    }

    private static void ReleasePanels()
    {
        ReleaseChooser();
        var panel = Villagers;
        Villagers = null;
        Release(panel);
        try
        {
            if (_overlay != null && _overlay.RootObject && _overlay.Enabled)
                UniversalUI.SetUIActive(MyPluginInfo.PLUGIN_GUID, false);
        }
        catch (Exception error) { Plugin.LogError(error); }
    }

    private static void Release(UIPanel panel)
    {
        if (panel == null) return;
        try
        {
            panel.Detach();
            if (panel.UIRoot) panel.Destroy();
        }
        catch (Exception error) { Plugin.LogError(error); }
    }
}

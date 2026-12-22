using System;
using Eremite;
using Eremite.Buildings;
using Eremite.Services;
using UnityEngine;
using UniverseLib;
using UniverseLib.UI;
using UniverseLib.UI.Models;

namespace ATS.RenameVillager;

public class BuildingCell : PanelCell
{
    private ButtonRef _buildingBtn;
    private ProductionBuilding _currentBuilding;

    protected override void CreateRow()
    {
        var row = UIFactory.CreateHorizontalGroup(UIRoot, "Cell_Group",
            false, false, true, true, 3, default,
            UIPanel.darkColor);
        _buildingBtn = UIFactory.CreateButton(row, "BuildingBtn", "_");
        UIFactory.SetLayoutElement(_buildingBtn.Component.gameObject, minHeight: MinHeight - 2, minWidth: 280, flexibleWidth: 500);
        RuntimeHelper.SetColorBlock(_buildingBtn.Component, UIPanel.ligthColor, Color.gray, Color.black);
        _buildingBtn.ButtonText.alignment = TextAnchor.MiddleLeft;
        _buildingBtn.OnClick += Assign;
    }

    public void UpdateCell(ProductionBuilding build)
    {
        _currentBuilding = build;
        var text = build.DisplayName;
        foreach (var slot in build.Workers)
        {
            text += slot == 0 ? " [ ]" : " [x]";
        }

        _buildingBtn.ButtonText.text = text;
    }

    internal void Assign()
    {
        var panel = Plugin.bPanel;
        var currentBuilding = _currentBuilding;
        var villager = panel?.CurrentVillager;
        try
        {
            if (!Plugin.Owns(villager) || !panel.UIRoot) return;
            var freeWorkplace = BuildingsUIPanel.FindVacancy(currentBuilding);
            if (freeWorkplace < 0 || !Serviceable.BuildingsService.ProductionBuildings.Contains(currentBuilding)) return;
            var profession = currentBuilding.Profession;
            var service = GameMB.VillagersService;
            if (service == null) return;
            // Both game calls can mutate state before throwing. Never replay a stale selection.
            panel.Select(null);
            panel.SetActive(false);
            if (villager.Profession != MB.Settings.DefaultProfession.Name) service.ReleaseFromProfession(villager);
            service.SetProfession(villager, profession, currentBuilding, freeWorkplace);
            Plugin.RefreshRoster();
        }
        catch (Exception error)
        {
            Plugin.LogError(error);
            Plugin.RefreshRoster();
        }
    }

}

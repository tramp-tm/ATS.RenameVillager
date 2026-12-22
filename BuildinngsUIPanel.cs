using System;
using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Characters.Villagers;
using Eremite.Services;
using UnityEngine;
using UnityEngine.UI;
using UniverseLib.UI;
using UniverseLib.UI.Widgets.ScrollView;

namespace ATS.RenameVillager;

public class BuildingsUIPanel : UIPanel
{
    public override string Name => "Builders List";

    public override int MinWidth => 400;
    public override int MinHeight => 200;
    public override Vector2 DefaultAnchorMin => new(0.7f, 0.7f);
    public override Vector2 DefaultAnchorMax => new(0.7f, 0.7f);

    public override bool CanDragAndResize => true;

    private readonly List<ProductionBuilding> _buildings = new();
    internal Villager CurrentVillager { get; private set; }

    internal static int FindVacancy(ProductionBuilding building)
    {
        if (!building || !building.AreWorkplacesActive || !building.IsNot<Relic>()
            || building.Workplaces == null || building.Workers == null
            || string.IsNullOrWhiteSpace(building.Profession)
            || building.CountWorkers() >= building.Workplaces.Length) return -1;
        var slot = Array.IndexOf(building.Workers, 0);
        return slot < building.Workplaces.Length ? slot : -1;
    }

    private ListHandler<ProductionBuilding, BuildingCell> _dataHandler;
    private ScrollPool<BuildingCell> _scrollPool;

    public BuildingsUIPanel(UIBase owner, Villager v) : base(owner)
    {
        CurrentVillager = v;
    }

    public override void ConstructUI()
    {
        base.ConstructUI();
        Image img = uiRoot.GetComponent<Image>();
        img.color = darkColor;
        TitleBar.gameObject.GetComponent<Image>().color = ligthColor;
    }

    public void FillPanel()
    {
        _buildings.Clear();
        foreach (var building in Serviceable.BuildingsService.ProductionBuildings)
            if (FindVacancy(building) >= 0) _buildings.Add(building);
        _dataHandler.RefreshData();
        _scrollPool.Refresh(true, true);
    }

    protected override void ConstructPanelContent()
    {
        _dataHandler = new ListHandler<ProductionBuilding, BuildingCell>(() => _buildings.Count, SetCell);
        _scrollPool = UIFactory.CreateScrollPool<BuildingCell>(ContentRoot, "BuildingsList", out _, out _, darkColor);
        _scrollPool.Initialize(_dataHandler);
    }

    private void SetCell(BuildingCell cell, int index)
    {
        if (index >= _buildings.Count || FindVacancy(_buildings[index]) < 0)
        {
            cell.Disable();
            return;
        }
        cell.UpdateCell(_buildings[index]);
    }

    internal void Select(Villager villager) => CurrentVillager = villager;

    internal void Detach()
    {
        CurrentVillager = null;
        _buildings.Clear();
    }
}

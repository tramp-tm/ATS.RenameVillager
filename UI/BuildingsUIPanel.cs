using System;
using System.Collections.Generic;
using Eremite.Buildings;
using Eremite.Services;
using UnityEngine.UI;
using UniverseLib.UI;
using UniverseLib.UI.Widgets.ScrollView;

namespace ATS.RenameVillager;

internal sealed class BuildingsUIPanel : ChooserPanel
{
    public override string Name => PanelText.Workplace;

    public override int MinWidth => 400;

    private readonly List<ProductionBuilding> _buildings = new();

    private Action<ProductionBuilding> _onChosen;
    internal Action<ProductionBuilding> Choose { get; }
    private ListHandler<BuildingCell> _dataHandler;
    private ScrollPool<BuildingCell> _scrollPool;
    private Text _selectedVillager;
    private Text _vacancyStatus;

    public BuildingsUIPanel(UIBase owner, Action<ProductionBuilding> onChosen) : base(owner)
    {
        _onChosen = onChosen;
        Choose = building => _onChosen?.Invoke(building);
    }

    public override void FillPanel(bool unavailable = false)
    {
        var villager = CurrentVillager;
        if (!Plugin.Owns(villager) || villager.state == null)
        {
            SetActive(false);
            return;
        }
        var current = WorkplaceAssignment.Current(villager);
        var job = current ? current.DisplayName : villager.professionModel ? villager.professionModel.displayName.Text : null;
        _selectedVillager.text = PanelText.Resident(villager) + (string.IsNullOrEmpty(job) ? "" : "  |  " + job);
        _buildings.Clear();
        foreach (var building in Serviceable.BuildingsService.ProductionBuildings)
            if (building != current && WorkplaceAssignment.FindVacancy(building) >= 0) _buildings.Add(building);
        _vacancyStatus.text = (unavailable ? PanelText.Unavailable + " " : "")
            + (_buildings.Count == 0 ? PanelText.Empty : "");
        _vacancyStatus.gameObject.SetActive(unavailable || _buildings.Count == 0);
        _dataHandler.RefreshData();
        _scrollPool.Refresh(setCellData: true, jumpToTop: !unavailable);
    }

    protected override void ConstructPanelContent()
    {
        _selectedVillager = CreateStatusLine("SelectedVillager");
        _vacancyStatus = CreateStatusLine("VacancyStatus");
        _dataHandler = new ListHandler<BuildingCell>(() => _buildings.Count, SetCell);
        _scrollPool = UIFactory.CreateScrollPool<BuildingCell>(ContentRoot, "BuildingsList", out _, out _, DarkColor);
        _scrollPool.Initialize(_dataHandler);
    }

    private void SetCell(BuildingCell cell, int index)
    {
        if (index >= _buildings.Count || WorkplaceAssignment.FindVacancy(_buildings[index]) < 0)
        {
            cell.Disable();
            return;
        }
        cell.UpdateCell(_buildings[index], Choose);
    }

    internal override void Detach()
    {
        _onChosen = null;
        base.Detach();
        ReleasePool(ref _scrollPool);
        _buildings.Clear();
    }
}

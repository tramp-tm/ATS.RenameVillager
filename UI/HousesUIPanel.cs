using System;
using System.Collections.Generic;
using Eremite.Buildings;
using Eremite.Buildings.UI;
using Eremite.Characters.Villagers;
using Eremite.Services;
using UnityEngine.UI;
using UniverseLib.UI;
using UniverseLib.UI.Widgets.ScrollView;

namespace ATS.RenameVillager;

internal sealed class HousesUIPanel(UIBase owner) : ChooserPanel(owner)
{
    public override string Name => PanelText.Housing;
    public override int MinWidth => 620;
    public override int MinHeight => 300;
    private readonly List<(House house, int offset)> _rows = new();
    private ListHandler<HouseCell> _handler;
    private ScrollPool<HouseCell> _pool;
    private Text _status;
    private House _source;

    protected override void ConstructPanelContent()
    {
        _status = CreateStatusLine("HousingStatus");
        _handler = new ListHandler<HouseCell>(() => _rows.Count, SetCell);
        _pool = UIFactory.CreateScrollPool<HouseCell>(ContentRoot, "HousesList", out _, out _, DarkColor);
        _pool.Initialize(_handler);
    }

    public override void FillPanel(bool unavailable = false)
    {
        var houses = Serviceable.BuildingsService.Houses;
        houses.TryGetValue(CurrentVillager.state.house, out _source);
        _rows.Clear();
        foreach (var house in houses.Values)
        {
            if (!house || house.state == null) continue;
            var capacity = house.GetMaxHousingPlaces();
            for (var i = 0; i < Math.Max(1, capacity); i += HouseCell.PlacesPerRow) _rows.Add((house, i));
        }
        _status.text = PanelText.Resident(CurrentVillager) + " | " + (_source ? _source.DisplayName : PanelText.Homeless)
            + (_rows.Count == 0 ? " — " + PanelText.NoHousing : unavailable ? " — " + PanelText.Changed : "");
        _handler.RefreshData();
        _pool.Refresh(setCellData: true, jumpToTop: !unavailable);
    }

    private void SetCell(HouseCell cell, int index)
    {
        var (house, offset) = _rows[index];
        if (!CurrentVillager || !HousingAssignment.Registered(house)) cell.Disable();
        else cell.Bind(this, house, offset);
    }

    internal void Preview(House house)
    {
        if (!Plugin.Owns(CurrentVillager) || !HousingAssignment.Registered(house) || !HousePanel.Preview) return;
        // Building.Pick can demolish the building in destruction mode.
        HousePanel.Preview.Show(house);
    }

    internal void Move(House house, int slot, Villager occupant)
    {
        var v = CurrentVillager;
        if (!Plugin.Owns(v)) return;
        Select(null);
        try
        {
            var moved = HousingAssignment.Move(v, _source, house, slot, occupant);
            if (VillagerUI.Houses != this || !UIRoot || !Enabled || !Plugin.Owns(v)) return;
            if (!moved)
            {
                Select(v);
                FillPanel(true);
                return;
            }
            SetActive(false);
            VillagerUI.Villagers.ShowStatus($"{PanelText.Resident(v)} — {PanelText.Home}: {house.DisplayName}");
            VillagerUI.Invalidate();
        }
        catch (Exception error)
        {
            Plugin.LogError(error);
            if (VillagerUI.Houses != this) return;
            SetActive(false);
            VillagerUI.Villagers?.ShowStatus(PanelText.MoveFailed);
        }
    }

    internal override void Detach()
    {
        base.Detach();
        ReleasePool(ref _pool);
        _source = null;
        _rows.Clear();
    }
}

using Eremite.Buildings;
using Eremite.Characters.Villagers;
using UnityEngine;
using UniverseLib.UI;
using UniverseLib.UI.Models;

namespace ATS.RenameVillager;

internal sealed class HouseCell : PanelCell
{
    internal const int PlacesPerRow = 4;
    private readonly ButtonRef[] _buttons = new ButtonRef[PlacesPerRow];
    private readonly Villager[] _occupants = new Villager[PlacesPerRow];
    private HousesUIPanel _panel;
    private House _house;
    private int _offset;
    private ButtonRef _name;

    protected override void CreateRow()
    {
        var row = UIFactory.CreateHorizontalGroup(UIRoot, "HouseRow", false, false, true, true, 3, default, UIPanel.DarkColor);
        _name = UIPanel.CreateButton(row, "HouseButton", "", UIPanel.LightColor);
        _name.ButtonText.alignment = TextAnchor.MiddleLeft;
        UIFactory.SetLayoutElement(_name.GameObject, minWidth: 180, preferredWidth: 180, flexibleWidth: 1, minHeight: MinHeight);
        _name.OnClick += () => _panel.Preview(_house);
        for (var i = 0; i < PlacesPerRow; i++)
        {
            var index = i;
            var button = _buttons[i] = UIPanel.CreateButton(row, "Place" + i, "");
            button.ButtonText.supportRichText = false;
            UIFactory.SetLayoutElement(button.GameObject, minWidth: 92, preferredWidth: 92, flexibleWidth: 1, minHeight: MinHeight);
            button.OnClick += () =>
            {
                if (button.Component.interactable) _panel.Move(_house, _offset + index, _occupants[index]);
            };
        }
    }

    internal void Bind(HousesUIPanel panel, House house, int offset)
    {
        _panel = panel;
        _house = house;
        _offset = offset;
        var current = panel.CurrentVillager.state?.house == house.Id;
        _name.ButtonText.text = (offset == 0 ? "" : "… ") + (current ? $"[{PanelText.Home}] " : "") + house.DisplayName;
        var capacity = house.GetMaxHousingPlaces();
        var available = house.GetHousingPlaces();
        var allowed = HousingAssignment.Accepts(house, panel.CurrentVillager);
        for (var i = 0; i < PlacesPerRow; i++)
        {
            var slot = offset + i;
            var button = _buttons[i];
            var occupied = slot < house.state.residents.Count;
            var resident = _occupants[i] = occupied ? VillagerUI.Resident(house.state.residents[slot]) : null;
            button.GameObject.SetActive(slot < capacity);
            button.Component.interactable = allowed && slot < available && slot < capacity && (!occupied || resident);
            button.ButtonText.text = slot >= available ? PanelText.Locked : !occupied ? PanelText.Free
                : resident ? PanelText.Resident(resident) : "—";
        }
    }
}

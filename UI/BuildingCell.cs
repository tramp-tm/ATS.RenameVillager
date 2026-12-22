using System;
using Eremite.Buildings;
using UnityEngine;
using UniverseLib.UI;
using UniverseLib.UI.Models;

namespace ATS.RenameVillager;

internal sealed class BuildingCell : PanelCell
{
    private ButtonRef _buildingBtn;
    private ProductionBuilding _currentBuilding;
    private Action<ProductionBuilding> _onChosen;

    protected override void CreateRow()
    {
        var row = UIFactory.CreateHorizontalGroup(UIRoot, "Cell_Group",
            false, false, true, true, 3, default,
            UIPanel.DarkColor);
        _buildingBtn = UIPanel.CreateButton(row, "BuildingBtn", "_", UIPanel.LightColor);
        UIFactory.SetLayoutElement(_buildingBtn.Component.gameObject, minHeight: MinHeight - 2, minWidth: 280, flexibleWidth: 500);
        _buildingBtn.ButtonText.alignment = TextAnchor.MiddleLeft;
        _buildingBtn.OnClick += Assign;
    }

    public void UpdateCell(ProductionBuilding build, Action<ProductionBuilding> onChosen)
    {
        _onChosen = onChosen;
        _currentBuilding = build;
        var text = build.DisplayName;
        foreach (var slot in build.Workers)
        {
            text += slot == 0 ? " [_]" : " [x]";
        }

        _buildingBtn.ButtonText.text = text;
    }

    internal void Assign() => _onChosen?.Invoke(_currentBuilding);
}

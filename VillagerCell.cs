using Eremite;
using UnityEngine;
using UniverseLib;
using UniverseLib.UI;
using UniverseLib.UI.Models;
using UniverseLib.Utility;

namespace ATS.RenameVillager;

public class VillagerCell : PanelCell
{
    private ButtonRef _villagerBtn;
    private InputFieldRef _inputField;
    private VillagerRenameData _villagerData;

    protected override void CreateRow()
    {
        var row = UIFactory.CreateHorizontalGroup(UIRoot, "VillagerCell_Group",
            false, false, true, true, 3, default,
            UIPanel.darkColor);
        _villagerBtn = UIFactory.CreateButton(row, "VillagerBtn", "_");
        UIFactory.SetLayoutElement(_villagerBtn.Component.gameObject, minHeight: MinHeight - 2, minWidth: 280, flexibleWidth: 500);
        RuntimeHelper.SetColorBlock(_villagerBtn.Component, UIPanel.darkColor, Color.gray, Color.black);
        _villagerBtn.OnClick += OnVillagerButtonClicked;
        _villagerBtn.ButtonText.alignment = TextAnchor.MiddleLeft;

        ButtonRef assignBtn = UIFactory.CreateButton(row, "assignBtn", "assign");

        assignBtn.OnClick += AssignVillagerButtonClicked;
        UIFactory.SetLayoutElement(assignBtn.Component.gameObject, minWidth: 50, minHeight: MinHeight);

        GameObject obj = UIFactory.CreateUIObject("Spacer", row);
        UIFactory.SetLayoutElement(obj, minWidth: MinHeight, flexibleHeight: 0);
        _inputField = UIFactory.CreateInputField(row, "VillagerCell_Input", "");
        UIFactory.SetLayoutElement(_inputField.GameObject, minWidth: 125, minHeight: MinHeight - 2, flexibleWidth: 1000);
        _inputField.Component.GetOnEndEdit().AddListener(SetVillagerName);
    }

    private void OnVillagerButtonClicked()
    {
        if (_villagerData != null && Plugin.Owns(_villagerData.villager)) _villagerData.pick();
    }

    private void AssignVillagerButtonClicked()
    {
        Plugin.OpenBuildings(_villagerData?.villager);
    }

    private void SetVillagerName(string input)
    {
        if (_villagerData != null && Plugin.Owns(_villagerData.villager)) _villagerData.UpdateName(input);
    }

    public void UpdateCell(VillagerRenameData villagerData)
    {
        if (villagerData == null || !villagerData.villager || !villagerData.villager.raceModel
            || !villagerData.villager.professionModel || villagerData.villager.state == null)
        {
            _villagerData = null;
            Disable();
            return;
        }
        _villagerData = villagerData;
        var resolve = villagerData.villager.raceModel.initialResolve.RoundToInt() +
                      villagerData.villager.GetResolveImpact();
        var genderSign = villagerData.villager.state.isMale ? "<color=cyan>\u2642</color>" : "<color=magenta>\u2640</color>";
        var buttonText =
            $"<color=yellow>{villagerData.villager.raceModel.displayName.Text}</color> " +
            $" [{genderSign}] "+
            $" ({villagerData.villager.professionModel.displayName})" +
            $" {MB.RichTextService.GetColoredCounter(resolve, forceNoPlus: true)}";

        _villagerBtn.ButtonText.text = buttonText;
        _inputField.Text = villagerData.getName();
    }
}

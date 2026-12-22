using Eremite;
using UnityEngine;
using UniverseLib.UI;
using UniverseLib.UI.Models;
using UniverseLib.Utility;

namespace ATS.RenameVillager;

internal sealed class VillagerCell : PanelCell
{
    private ButtonRef _villagerBtn;
    private InputFieldRef _inputField;
    private NameInputLock _inputLock;
    private VillagerEntry _villagerData;
    private VillagerEntry _editing;

    protected override void CreateRow()
    {
        var row = UIFactory.CreateHorizontalGroup(UIRoot, "VillagerCell_Group",
            false, false, true, true, 3, default,
            UIPanel.DarkColor);
        _villagerBtn = UIPanel.CreateButton(row, "VillagerBtn", "_", UIPanel.DarkColor);
        SetDetailsWidth(_villagerBtn.GameObject);
        _villagerBtn.OnClick += OnVillagerButtonClicked;
        _villagerBtn.ButtonText.alignment = TextAnchor.MiddleLeft;

        var focus = UIPanel.CreateButton(row, "FocusButton", PanelText.Show);
        focus.OnClick += FocusVillager;
        UIFactory.SetLayoutElement(focus.GameObject, minWidth: FocusWidth, preferredWidth: FocusWidth, flexibleWidth: 0, minHeight: MinHeight);
        var assignBtn = UIPanel.CreateButton(row, "assignBtn", PanelText.Assign);
        assignBtn.OnClick += AssignVillagerButtonClicked;
        UIFactory.SetLayoutElement(assignBtn.GameObject, minWidth: AssignWidth, preferredWidth: AssignWidth, flexibleWidth: 0, minHeight: MinHeight);
        var home = UIPanel.CreateButton(row, "HomeButton", PanelText.Home);
        home.OnClick += () => VillagerUI.OpenHouses(_villagerData?.Villager);
        UIFactory.SetLayoutElement(home.GameObject, minWidth: HomeWidth, preferredWidth: HomeWidth, flexibleWidth: 0, minHeight: MinHeight);

        _inputField = UIFactory.CreateInputField(row, "VillagerCell_Input", "");
        _inputLock = _inputField.GameObject.AddComponent<NameInputLock>();
        SetNameWidth(_inputField.GameObject);
        _inputField.Component.onValueChanged.AddListener(_ =>
        {
            if (_inputField.Component.isFocused) _editing = _villagerData;
        });
        _inputField.Component.GetOnEndEdit().AddListener(SetVillagerName);
    }

    internal const int FocusWidth = 80, AssignWidth = 96, HomeWidth = 60;

    internal static void SetDetailsWidth(GameObject item) =>
        UIFactory.SetLayoutElement(item, minWidth: 250, preferredWidth: 250, flexibleWidth: 0, minHeight: MinHeight);

    internal static void SetNameWidth(GameObject item)
    {
        // InputField reports text width at priority 1. At equal priority Unity takes the larger width.
        var layout = UIFactory.SetLayoutElement(item, minWidth: 150, preferredWidth: 150, flexibleWidth: 1, minHeight: MinHeight);
        layout.layoutPriority = 2;
    }

    private void FocusVillager()
    {
        var villager = _villagerData?.Villager;
        if (Plugin.Owns(villager)) GameMB.GameBlackboardService?.OnFocusTransformRequested?.OnNext(villager.transform);
    }

    private void OnVillagerButtonClicked()
    {
        if (_villagerData != null && Plugin.Owns(_villagerData.Villager)) _villagerData.Pick();
    }

    private void AssignVillagerButtonClicked()
    {
        VillagerUI.OpenBuildings(_villagerData?.Villager);
    }

    private void SetVillagerName(string input)
    {
        _inputLock.Release();
        var owner = _editing;
        _editing = null;
        if (owner == null || owner != _villagerData || !Plugin.Owns(owner.Villager)
            || input != _inputField.Text || input == owner.GetName()) return;
        owner.UpdateName(input);
        BindName(owner);
        // Never rebind a pooled row inside its own EndEdit event.
        if (VillagerUI.Villagers?.SortByName == true) VillagerUI.Invalidate();
    }

    private void BindName(VillagerEntry owner)
    {
        var locked = owner.IsManagedExternally;
        var field = _inputField.Component;
        if (locked)
        {
            _editing = null;
            _inputLock.Release();
            if (field.isFocused) field.DeactivateInputField();
        }
        // A disabled InputField alone does not disable sibling pointer handlers.
        _inputLock.enabled = !locked;
        field.interactable = !locked;
        if (!field.isFocused) field.SetTextWithoutNotify(locked ? PanelText.Managed + owner.GetName() : owner.GetName());
    }

    public void UpdateCell(VillagerEntry villagerData)
    {
        if (_villagerData != villagerData)
        {
            // Deactivation can synchronously dispatch EndEdit for the previous row.
            _editing = null;
            _inputLock.Release();
            if (_inputField.Component.isFocused) _inputField.Component.DeactivateInputField();
        }
        var villager = villagerData?.Villager;
        if (!villager || !villager.raceModel || !villager.professionModel || villager.state == null)
        {
            _editing = _villagerData = null;
            Disable();
            return;
        }
        _villagerData = villagerData;
        var resolve = VillagerEntry.Resolve(villager);
        var genderSign = villager.state.isMale ? "<color=cyan>\u2642</color>" : "<color=magenta>\u2640</color>";
        var buttonText =
            $"<color=yellow>{villager.raceModel.displayName.Text}</color> " +
            $" [{genderSign}] " +
            $" ({villager.professionModel.displayName})" +
            $" {MB.RichTextService.GetColoredCounter(resolve, forceNoPlus: true)}";

        _villagerBtn.ButtonText.text = buttonText;
        BindName(villagerData);
    }
}

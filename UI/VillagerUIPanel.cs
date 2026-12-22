using System;
using System.Collections.Generic;
using Eremite;
using Eremite.Characters.Villagers;
using UnityEngine;
using UnityEngine.UI;
using UniverseLib.UI;
using UniverseLib.UI.Models;
using UniverseLib.UI.Widgets.ScrollView;

namespace ATS.RenameVillager;

internal sealed class VillagerUIPanel : UIPanel
{
    public override string Name => PanelText.Roster;

    public override int MinWidth => 770;
    public override int MinHeight => 300;
    public override Vector2 DefaultAnchorMin => new(0.5f, 0.5f);
    public override Vector2 DefaultAnchorMax => new(0.5f, 0.5f);

    public override bool CanDragAndResize => true;


    private ListHandler<VillagerCell> _dataHandler;
    private ScrollPool<VillagerCell> _scrollPool;
    private ButtonRef _closeButton;
    private Text _status;
    private bool _jumpToTop = true;
    private ButtonRef _raceHeader, _nameHeader;
    private bool _descending;
    internal bool SortByName { get; private set; }

    private Dictionary<int, Villager> _villagersList;
    private readonly Dictionary<int, VillagerEntry> _villagersData = new();
    private readonly List<VillagerEntry> _ordered = new();
    private readonly List<int> _removed = new();
    private bool _orderDirty;

    internal override void Detach()
    {
        _villagersList = null;
        ReleasePool(ref _scrollPool);
        _villagersData.Clear();
        _ordered.Clear();
    }

    public VillagerUIPanel(UIBase owner, Dictionary<int, Villager> villagers, string hotkey) :
        base(owner)
    {
        SetHotkey(hotkey);
        _villagersList = villagers;
    }

    internal void SetHotkey(string hotkey)
    {
        if (UIRoot && _closeButton != null) _closeButton.ButtonText.text = hotkey;
    }

    private void SyncVillagers()
    {
        _removed.Clear();
        foreach (var entry in _villagersData)
        {
            if (!_villagersList.TryGetValue(entry.Key, out var current) || !current || current.state == null
                || !current.IsAlive() || !ReferenceEquals(current, entry.Value.Villager)) _removed.Add(entry.Key);
        }
        foreach (var id in _removed)
        {
            _villagersData.Remove(id);
            _orderDirty = true;
        }

        foreach (var villager in _villagersList.Values)
        {
            if (!villager || villager.state == null || !villager.IsAlive()) continue;
            if (!_villagersData.TryGetValue(villager.Id, out var data))
            {
                _villagersData[villager.Id] = data = new VillagerEntry(villager);
                _orderDirty = true;
            }
            var key = SortByName
                ? (data.IsManagedExternally ? "" : data.GetName())
                : (villager.raceModel ? villager.raceModel.displayName.Text : null) ?? villager.Race;
            if (data.SortKey == key) continue;
            data.SortKey = key;
            _orderDirty = true;
        }

        if (!_orderDirty) return;
        _ordered.Clear();
        _ordered.AddRange(_villagersData.Values);
        _ordered.Sort(CompareRows);
        _orderDirty = false;
    }

    private int CompareRows(VillagerEntry left, VillagerEntry right)
    {
        var empty = string.IsNullOrEmpty(left.SortKey).CompareTo(string.IsNullOrEmpty(right.SortKey));
        if (empty != 0) return empty;
        var order = string.Compare(left.SortKey, right.SortKey, StringComparison.CurrentCultureIgnoreCase);
        if (order == 0) return left.Villager.Id.CompareTo(right.Villager.Id);
        return _descending ? -order : order;
    }

    private void Sort(bool byName)
    {
        _descending = SortByName == byName && !_descending;
        SortByName = byName;
        _orderDirty = _jumpToTop = true;
        UpdateHeaders();
        VillagerUI.RefreshRoster();
    }

    private void UpdateHeaders()
    {
        var direction = _descending ? " ↓" : " ↑";
        _raceHeader.ButtonText.text = PanelText.Race + (SortByName ? "" : direction);
        _nameHeader.ButtonText.text = PanelText.Alias + (SortByName ? direction : "");
    }

    protected override void ConfigurePanel()
    {
        Image img = uiRoot.GetComponent<Image>();
        img.color = DarkColor;
        TitleBar.gameObject.GetComponent<Image>().color = LightColor;

        var refresh = UIFactory.CreateButton(TitleBar, "RefreshListButton", PanelText.Refresh);
        var refreshColors = refresh.Component.colors;
        refreshColors.normalColor = refreshColors.selectedColor = DarkColor;
        refreshColors.highlightedColor = Color.gray;
        refreshColors.pressedColor = Color.black;
        refresh.Component.colors = refreshColors;
        UIFactory.SetLayoutElement(refresh.GameObject, minWidth: 100, preferredWidth: 100, flexibleWidth: 0, minHeight: 25);
        refresh.OnClick += VillagerUI.RefreshRoster;

        var holder = TitleBar.transform.Find("CloseHolder");
        if (!holder) return;
        refresh.GameObject.transform.SetSiblingIndex(holder.GetSiblingIndex());
        GameObject closeHolder = holder.gameObject;
        var close = holder.Find("CloseButton");
        GameObject closeButtonObj = close ? close.gameObject : null;

        if (closeButtonObj != null)
        {
            closeButtonObj.Destroy();

            _closeButton = UIFactory.CreateButton(closeHolder, "CloseButton", "X");
            UIFactory.SetLayoutElement(_closeButton.Component.gameObject, minWidth: 38, minHeight: 25, flexibleWidth: 0, preferredWidth: 38);
            // Unity can restore the selected state when the overlay is shown again.
            var colors = _closeButton.Component.colors;
            colors.selectedColor = colors.normalColor = new Color(0.63f, 0.32f, 0.31f);
            colors.highlightedColor = new Color(0.81f, 0.25f, 0.2f);
            colors.pressedColor = new Color(0.6f, 0.18f, 0.16f);
            _closeButton.Component.colors = colors;
            _closeButton.OnClick += VillagerUI.Toggle;
        }
        else
        {
            Plugin.LogWarning("ButtonRef и UnityEngine.UI.Button не найдены.");
        }
    }

    protected override void ConstructPanelContent()
    {
        // Match the scroll content insets (2 px each side) and its 25 px scrollbar.
        var header = UIFactory.CreateHorizontalGroup(ContentRoot, "RosterHeader", false, false, true, true, 3,
            new Vector4(0, 0, 2, 27), DarkColor);
        UIFactory.SetLayoutElement(header, minHeight: 25, flexibleHeight: 0, flexibleWidth: 1);
        _raceHeader = CreateButton(header, "SortRace", "");
        VillagerCell.SetDetailsWidth(_raceHeader.GameObject);
        _raceHeader.OnClick += () => Sort(byName: false);
        var gap = UIFactory.CreateUIObject("ActionsGap", header);
        const int actionsWidth = VillagerCell.FocusWidth + VillagerCell.AssignWidth + VillagerCell.HomeWidth + 6;
        UIFactory.SetLayoutElement(gap, minWidth: actionsWidth, preferredWidth: actionsWidth, flexibleWidth: 0);
        _nameHeader = CreateButton(header, "SortName", "");
        VillagerCell.SetNameWidth(_nameHeader.GameObject);
        _nameHeader.OnClick += () => Sort(byName: true);
        UpdateHeaders();

        _dataHandler = new ListHandler<VillagerCell>(() => _ordered.Count, SetCell);
        _scrollPool = UIFactory.CreateScrollPool<VillagerCell>(ContentRoot, "VillagersList", out _, out _, DarkColor);
        _scrollPool.Initialize(_dataHandler);
        _status = CreateStatusLine("RosterStatus");
    }

    internal void ShowStatus(string message) => _status.text = message;

    private void SetCell(VillagerCell cell, int index)
    {
        if (index >= _ordered.Count || !Plugin.Owns(_ordered[index].Villager))
        {
            cell.Disable();
            return;
        }
        cell.UpdateCell(_ordered[index]);
    }

    public void RefreshPanel()
    {
        if (_villagersList == null || !UIRoot) return;
        SyncVillagers();
        _dataHandler.RefreshData();
        _scrollPool.Refresh(setCellData: true, jumpToTop: _jumpToTop);
        _jumpToTop = false;
    }

}

using System;
using System.Collections.Generic;
using System.Linq;
using Eremite;
using Eremite.Characters.Villagers;
using UnityEngine;
using UnityEngine.UI;
using UniverseLib;
using UniverseLib.UI;
using UniverseLib.UI.Models;
using UniverseLib.UI.Widgets.ScrollView;

namespace ATS.RenameVillager;

public class VillagerUIPanel : UIPanel
{
    public override string Name => "Villagers List";

    public override int MinWidth => 700;
    public override int MinHeight => 300;
    public override Vector2 DefaultAnchorMin => new(0.5f, 0.5f);
    public override Vector2 DefaultAnchorMax => new(0.5f, 0.5f);

    public override bool CanDragAndResize => true;


    private bool ShowMenu
    {
        get => Plugin.OverlayUiBase != null && Plugin.OverlayUiBase.Enabled;
        set
        {
            if (Plugin.OverlayUiBase == null || !UIRoot || Plugin.OverlayUiBase.Enabled == value)
                return;

            UniversalUI.SetUIActive(MyPluginInfo.PLUGIN_GUID, value);
        }
    }

    private ListHandler<VillagerRenameData, VillagerCell> _dataHandler;
    private ScrollPool<VillagerCell> _scrollPool;
    private ButtonRef _closeButton;

    private Dictionary<int, Villager> _villagersList;
    private readonly Dictionary<int, VillagerRenameData> _villagersData = new();
    private readonly List<VillagerRenameData> _ordered = new();

    internal void Detach()
    {
        _villagersList = null;
        _villagersData.Clear();
        _ordered.Clear();
    }

    public VillagerUIPanel(UIBase owner, Dictionary<int, Villager> villagers, string hotkey) :
        base(owner)
    {
        if (_closeButton != null)
        {
            _closeButton.ButtonText.text = hotkey;
        }

        _villagersList = villagers;
    }

    private void SyncVillagers()
    {
        var idsToRemove = _villagersData.Keys.Where(id => !_villagersList.TryGetValue(id, out var current)
            || !current || current.state == null || !ReferenceEquals(current, _villagersData[id].villager)).ToList();
        foreach (var id in idsToRemove)
        {
            _villagersData.Remove(id);
        }

        foreach (var villager in _villagersList.Values)
        {
            if (villager && villager.state != null && !_villagersData.ContainsKey(villager.Id))
            {
                _villagersData[villager.Id] = new VillagerRenameData(villager);
            }
        }

        _ordered.Clear();
        _ordered.AddRange(_villagersData.Values);
        _ordered.Sort(static (left, right) =>
        {
            var race = string.Compare(left.villager.Race, right.villager.Race, StringComparison.CurrentCulture);
            return race != 0 ? race : left.villager.Id.CompareTo(right.villager.Id);
        });
    }

    public override void ConstructUI()
    {
        base.ConstructUI();
        Image img = uiRoot.GetComponent<Image>();
        img.color = darkColor;
        TitleBar.gameObject.GetComponent<Image>().color = ligthColor;

        var refreshButton = UIFactory.CreateButton(TitleBar, "RefreshListButton", "Refresh");
        UIFactory.SetLayoutElement(refreshButton.GameObject, minWidth: 50, minHeight: 25, flexibleWidth: 9999);
        RuntimeHelper.SetColorBlock((Selectable)refreshButton.Component, darkColor,
            Color.gray, Color.black);
        refreshButton.OnClick += Plugin.RefreshRoster;

        var holder = TitleBar.transform.Find("CloseHolder");
        if (!holder) return;
        GameObject closeHolder = holder.gameObject;
        var close = holder.Find("CloseButton");
        GameObject closeButtonObj = close ? close.gameObject : null;

        if (closeButtonObj != null)
        {
            closeButtonObj.Destroy();

            _closeButton = UIFactory.CreateButton(closeHolder, "CloseButton", "X");
            UIFactory.SetLayoutElement(_closeButton.Component.gameObject, minWidth: 25, minHeight: 25, 0, preferredWidth: 10);
            RuntimeHelper.SetColorBlock(_closeButton.Component, new Color(0.63f, 0.32f, 0.31f),
                new Color(0.81f, 0.25f, 0.2f), new Color(0.6f, 0.18f, 0.16f));
            _closeButton.OnClick += Plugin.ShowPanel;
        }
        else
        {
            Plugin.LogWarning("ButtonRef и UnityEngine.UI.Button не найдены.");
        }


        refreshButton.Component.transform.SetSiblingIndex(closeHolder.transform.GetSiblingIndex());
    }

    protected override void ConstructPanelContent()
    {
        _dataHandler = new ListHandler<VillagerRenameData, VillagerCell>(() => _ordered.Count, SetCell);
        _scrollPool = UIFactory.CreateScrollPool<VillagerCell>(ContentRoot, "VillagersList", out _, out _, darkColor);
        _scrollPool.Initialize(_dataHandler);
    }

    private void SetCell(VillagerCell cell, int index)
    {
        if (index >= _ordered.Count || !Plugin.Owns(_ordered[index].villager))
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
        _scrollPool.Refresh(true, true);
    }

    public void ShowPanel()
    {
        ShowMenu = !ShowMenu;
        RefreshPanel();
    }
}

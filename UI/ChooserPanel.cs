using Eremite.Characters.Villagers;
using UnityEngine;
using UnityEngine.UI;
using UniverseLib.UI;

namespace ATS.RenameVillager;

internal abstract class ChooserPanel(UIBase owner) : UIPanel(owner)
{
    public override int MinHeight => 200;
    public override Vector2 DefaultAnchorMin => new(0.7f, 0.7f);
    public override Vector2 DefaultAnchorMax => new(0.7f, 0.7f);
    public override bool CanDragAndResize => true;
    internal Villager CurrentVillager { get; private set; }
    internal void Select(Villager villager) => CurrentVillager = villager;
    public abstract void FillPanel(bool unavailable = false);

    protected override void ConfigurePanel()
    {
        uiRoot.GetComponent<Image>().color = DarkColor;
        TitleBar.gameObject.GetComponent<Image>().color = LightColor;
    }

    public override void SetActive(bool active)
    {
        if (!active) CurrentVillager = null;
        base.SetActive(active);
    }

    internal override void Detach()
    {
        CurrentVillager = null;
        if (UIRoot && Dragger != null && Dragger.WasResizing) Dragger.OnEndResize();
    }
}

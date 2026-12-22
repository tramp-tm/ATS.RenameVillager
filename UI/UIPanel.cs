using System;
using UnityEngine;
using UniverseLib.Input;
using UniverseLib.UI;
using UniverseLib.UI.Models;
using UniverseLib.UI.Panels;

namespace ATS.RenameVillager;

internal abstract class UIPanel : PanelBase
{
    internal static readonly Color DarkColor = new(0.051f, 0.071f, 0.129f);
    internal static readonly Color LightColor = new(0.137f, 0.188f, 0.337f);
    private static readonly Color ButtonColor = new(40f / 255, 51f / 255, 79f / 255); // #28334f
    private static readonly Color HoverColor = new(0.21f, 0.28f, 0.42f);

    internal static ButtonRef CreateButton(GameObject parent, string name, string text, Color? rowColor = null)
    {
        var button = UIFactory.CreateButton(parent, name, text);
        var colors = button.Component.colors;
        colors.normalColor = colors.selectedColor = rowColor ?? ButtonColor;
        colors.highlightedColor = rowColor.HasValue ? ButtonColor : HoverColor;
        colors.pressedColor = Color.black;
        button.Component.colors = colors;
        return button;
    }

    protected UIPanel(UIBase owner) : base(owner)
    {
    }

    internal abstract void Detach();

    protected override PanelDragger CreatePanelDragger() => new ResizeDragger(this);

    private sealed class ResizeDragger(PanelBase panel) : PanelDragger(panel)
    {
        private ResizeTypes _edges;
        private Vector2 _startMouse, _startMin, _startMax, _startSize;

        public override void OnBeginResize(ResizeTypes edges)
        {
            base.OnBeginResize(edges);
            _edges = edges;
            _startMouse = InputManager.MousePosition;
            _startMin = Rect.anchorMin;
            _startMax = Rect.anchorMax;
            var size = Rect.rect;
            _startSize = new Vector2(size.width, size.height);
        }

        public override void OnResize()
        {
            // UniverseLib 1.5.1 advances its mouse origin even when it rejects a size.
            // Keep the grab origin fixed and clamp only the moving edges.
            var mouse = InputManager.MousePosition;
            var width = Screen.width;
            var height = Screen.height;
            if (width <= 0 || height <= 0 || mouse.x < 0 || mouse.y < 0 || mouse.x > width || mouse.y > height) return;

            var dx = mouse.x - _startMouse.x;
            var dy = mouse.y - _startMouse.y;
            var min = _startMin;
            var max = _startMax;
            if ((_edges & ResizeTypes.Left) != 0) min.x += Math.Min(dx, _startSize.x - UIPanel.MinWidth) / width;
            if ((_edges & ResizeTypes.Right) != 0) max.x += Math.Max(dx, UIPanel.MinWidth - _startSize.x) / width;
            if ((_edges & ResizeTypes.Bottom) != 0) min.y += Math.Min(dy, _startSize.y - UIPanel.MinHeight) / height;
            if ((_edges & ResizeTypes.Top) != 0) max.y += Math.Max(dy, UIPanel.MinHeight - _startSize.y) / height;
            Rect.anchorMin = min;
            Rect.anchorMax = max;
        }
    }

    protected UnityEngine.UI.Text CreateStatusLine(string name)
    {
        var label = UIFactory.CreateLabel(ContentRoot, name, "", TextAnchor.MiddleLeft, supportRichText: false);
        UIFactory.SetLayoutElement(label.gameObject, minHeight: 24, flexibleHeight: 0, flexibleWidth: 1);
        return label;
    }
    protected abstract void ConfigurePanel();

    public sealed override void ConstructUI()
    {
        // PanelBase calls this before the constructor returns to the plugin.
        try
        {
            base.ConstructUI();
            ConfigurePanel();
        }
        catch
        {
            Detach();
            if (UIRoot)
            {
                try { Destroy(); }
                catch (System.Exception error) { Plugin.LogError(error); }
            }
            throw;
        }
    }

    // ScrollPool registers independently in UniverseLib, not as part of PanelBase.
    protected static void ReleasePool<T>(ref T pool) where T : UIBehaviourModel
    {
        var owned = pool;
        pool = null;
        try { owned?.Destroy(); }
        catch (System.Exception error) { Plugin.LogError(error); }
    }

    protected override void LateConstructUI()
    {
        if (!UIRoot) return;
        base.LateConstructUI();
        Dragger.OnEndResize();
    }
}
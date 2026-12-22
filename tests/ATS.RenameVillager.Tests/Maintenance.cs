using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ATS.RenameVillager;
using BepInEx;
using BepInEx.Configuration;
using Eremite.Buildings;
using Eremite.Characters.Behaviours;
using Eremite.Characters.Villagers;
using Eremite.Services;
using UnityEngine;
using UnityEngine.EventSystems;
using UniverseLib.UI;
using UniverseLib.Input;
using Edge = UniverseLib.UI.Panels.PanelDragger.ResizeTypes;

internal static partial class Stability
{
    // Bind once outside the measured loops. No reflection or console I/O in the samples.
    private static ListHandler<TCell> Handler<TCell>(UIPanel panel) where TCell : PanelCell =>
        (ListHandler<TCell>)panel.GetType().GetFields(Hidden)
            .Single(field => field.FieldType == typeof(ListHandler<TCell>)).GetValue(panel);

    private static void CheckMaintenance(Plugin plugin, VillagerUIPanel panel, Dictionary<int, Villager> roster, Villager v)
    {
        var log = plugin.Logger.Lines;
        var helpers = new[] { typeof(VillagerEntry), typeof(UIPanel), typeof(VillagerUIPanel),
            typeof(BuildingsUIPanel), typeof(VillagerCell), typeof(BuildingCell) };
        Check(typeof(Plugin).IsPublic && helpers.All(type => !type.IsPublic), "plugin entry point public, UI and data internal");
        var resident = typeof(VillagerEntry).GetProperty("Villager", Hidden | BindingFlags.Public);
        Check(resident?.PropertyType == typeof(Villager) && !resident.CanWrite, "resident binding is read-only");
        var handlerType = typeof(VillagerUIPanel).GetField("_dataHandler", Hidden).FieldType;
        Check(!handlerType.IsPublic && handlerType.GetGenericArguments().SequenceEqual(new[] { typeof(VillagerCell) }),
            "list adapter only depends on the cell type");
        Check(PluginConfig.OpinionThreshold.Value == 10, "default opinion probability remains ten percent");
        foreach (var value in new[] { -1, 0, 37, 100, 101 })
        {
            PluginConfig.OpinionThreshold.Value = value;
            Check(PluginConfig.OpinionThreshold.Value == Math.Clamp(value, 0, 100), $"opinion probability range: {value}");
        }
        PluginConfig.OpinionThreshold.Value = 10;
        Check(log.Count(line => line.StartsWith("Info:") && line.Contains("is loaded!")) == 1, "one startup notification");
        Plugin.UniverseLog("notice", LogType.Warning);
        Plugin.UniverseLog("failure", LogType.Exception);
        Check(log[^2].StartsWith("Warning:") && log[^1].StartsWith("Error:"), "Universe severity preserved");
        Check(!typeof(PluginConfig).GetFields(BindingFlags.Static | BindingFlags.Public).Any(f => !f.IsInitOnly)
            && !typeof(BuildingsUIPanel).GetFields(BindingFlags.Public | BindingFlags.Static).Any(f => f.FieldType == typeof(Villager)),
            "no publicly writable config or global resident selection");
        var count = log.Count;
        var objects = GameObject.Created;
        var registrations = UniversalUI.Calls;
        for (var i = 0; i < 100; i++) plugin.Update();
        KeyboardShortcut.Polls = 0;
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++) plugin.Update();
        var bytes = GC.GetAllocatedBytesForCurrentThread() - start;
        Console.WriteLine($"MEASURE: 1000 idle Update calls: {bytes} bytes, {KeyboardShortcut.Polls} key polls");
        Check(bytes == 0 && KeyboardShortcut.Polls == 1000, "idle key poll has no managed allocation on the harness");
        Check(count == log.Count && GameObject.Created == objects && registrations == UniversalUI.Calls, "idle updates do not log or recreate UI");
        var visible = UniversalUI.Root.Enabled;
        KeyboardShortcut.Pressed = true;
        plugin.Update();
        Check(UniversalUI.Root.Enabled != visible, "configured shortcut toggles UI");
        plugin.Update();
        KeyboardShortcut.Pressed = false;

        if (!UniversalUI.Root.Enabled) VillagerUI.Toggle();
        var close = UIFactory.Buttons["CloseButton"];
        var binding = PluginConfig.PanelHotkey;
        Check(Enum.GetNames<PanelKey>().SequenceEqual(Enumerable.Range(1, 12).Select(i => "F" + i)),
            "Mods offers only F1 through F12");
        Check(binding.Value == PanelKey.F9 && close.ButtonText.text == "F9", "default panel hotkey");
        binding.Value = PanelKey.F12;
        KeyboardShortcut.Pressed = true;
        plugin.Update();
        Check(UniversalUI.Root.Enabled && close.ButtonText.text == "F12", "rebind updates caption and releases F9");
        KeyboardShortcut.PressedKey = KeyCode.F12;
        plugin.Update();
        Check(!UniversalUI.Root.Enabled, "F12 toggles immediately without restart");
        binding.Value = PanelKey.F1;
        KeyboardShortcut.PressedKey = KeyCode.F1;
        plugin.Update();
        Check(UniversalUI.Root.Enabled && close.ButtonText.text == "F1", "change shortcut while panel is hidden");
        KeyboardShortcut.Pressed = false;
        KeyboardShortcut.PressedKey = KeyCode.F9;
        binding.Value = (PanelKey)KeyCode.F13;
        Check(binding.Value == PanelKey.F9 && close.ButtonText.text == "F9", "invalid numeric key resets binding and caption to F9");
        binding.Value = PanelKey.F9;
        close.OnClick();
        VillagerUI.Toggle();
        var colors = close.Component.colors;
        Check(UniversalUI.Root.Enabled && colors.selectedColor == colors.normalColor && colors.normalColor.r > colors.normalColor.g,
            "selected close button stays red after reopening");
        roster[2] = new Villager { Id = 2, Race = "Beaver", externalName = null };
        roster[3] = new Villager { Id = 3, Race = "Beaver", externalName = null };
        new VillagerEntry(roster[2]).UpdateName("Tom");
        new VillagerEntry(roster[3]).UpdateName("Ann");
        panel.RefreshPanel();
        var source = Handler<VillagerCell>(panel);
        var cell = new VillagerCell();
        cell.Prepare();
        source.SetCell(cell, -1);
        Check(!cell.Enabled, "negative row index disables cell");
        source.SetCell(cell, source.ItemCount);
        Check(!cell.Enabled, "past-end row index disables cell");
        source.SetCell(cell, 0);
        var input = (UniverseLib.UI.Models.InputFieldRef)typeof(VillagerCell).GetFields(Hidden)
            .Single(field => field.FieldType == typeof(UniverseLib.UI.Models.InputFieldRef)).GetValue(cell);
        Check(input.Text == "Tom", "first resident sorted by race then ID");
        var details = UIFactory.Buttons["VillagerBtn"].GameObject;
        var raceHeader = UIFactory.Buttons["SortRace"].GameObject;
        Check(details.MinWidth == 250 && details.FlexibleWidth == 0 && raceHeader.MinWidth == details.MinWidth
            && raceHeader.FlexibleWidth == 0, "compact race column matches header");
        var assign = UIFactory.Buttons["assignBtn"].GameObject;
        Check(details.PreferredWidth == details.MinWidth && input.GameObject.PreferredWidth == input.GameObject.MinWidth
            && assign.PreferredWidth == assign.MinWidth && assign.FlexibleWidth == 0, "explicit column sizes ignore label length");
        UIFactory.Buttons.TryGetValue("FocusButton", out var locate);
        Check(input.Component.EffectiveWidth(0) == input.Component.EffectiveWidth(209), "long names cannot widen the input column");
        Check(locate?.ButtonText.text == PanelText.Show, "focus uses localized caption");
        var header = UIFactory.Objects["RosterHeader"];
        Check(UIFactory.Buttons.TryGetValue("HomeButton", out var home) && home.ButtonText.text == "Home",
            "home action on resident row");
        Check(header.Padding.z == 2 && header.Padding.w == 27 && UIFactory.Objects.TryGetValue("ActionsGap", out var gap)
            && home != null && gap.PreferredWidth == assign.MinWidth + locate.GameObject.MinWidth + home.GameObject.MinWidth + 6
            && gap.FlexibleWidth == 0, "header accounts for scrollbar and all three actions");
        var refresh = UIFactory.Buttons["RefreshListButton"];
        Check(refresh.Component.Parent == panel.TitleBar, "refresh belongs to the title bar");
        var blue = new Color(40f / 255, 51f / 255, 79f / 255);
        Check(locate.Component.colors.normalColor == blue && UIFactory.Buttons["assignBtn"].Component.colors.normalColor == blue
            && UIFactory.Buttons["SortRace"].Component.colors.normalColor == blue
            && UIFactory.Buttons["VillagerBtn"].Component.colors.highlightedColor == blue, "blue buttons and row highlight replace gray");
        Check(refresh.Component.colors.normalColor == UIPanel.DarkColor && refresh.Component.colors.highlightedColor == Color.gray,
            "refresh retains original title-bar colors");
        CheckResize(panel);
        locate?.OnClick();
        Check(Eremite.GameMB.GameBlackboardService.Focused == roster[2].transform && roster[2].Picks == 0,
            "focus requests resident transform without opening card");
        source.SetCell(cell, 2);
        locate?.OnClick();
        Check(Eremite.GameMB.GameBlackboardService.Focused == v.transform, "focus follows recycled resident row");
        Check(!input.Component.interactable && !input.GameObject.Attached.enabled && input.Text.Contains("Alice") && input.Text.Contains("game"),
            "foreign name shown as managed and not editable");
        source.SetCell(cell, 0);
        Check(input.Component.interactable && input.Text == "Tom", "recycled input editable again for own alias");
        UIFactory.Buttons.TryGetValue("SortName", out var byName);
        UIFactory.Buttons.TryGetValue("SortRace", out var byRace);
        byName?.OnClick();
        source.SetCell(cell, 0);
        Check(input.Text == "Ann" && byName?.ButtonText.text.Contains("↑") == true, "assigned names first, ascending");
        byName?.OnClick();
        source.SetCell(cell, 0);
        Check(input.Text == "Tom" && byName?.ButtonText.text.Contains("↓") == true, "second click reverses name order");
        input.Component.isFocused = true;
        input.Text = "Aaa";
        input.Component.onValueChanged.Invoke(input.Text);
        input.Component.isFocused = false;
        input.Component.EndEdit(input.Text);
        plugin.Update();
        source.SetCell(cell, 0);
        Check(input.Text == "Ann", "committed rename reorders on next update");
        source.SetCell(cell, 2);
        Check(!input.Component.interactable, "unassigned game names stay last in descending order");
        new VillagerEntry(roster[2]).UpdateName("Tom");
        byRace?.OnClick();
        byRace?.OnClick();
        source.SetCell(cell, 0);
        Check(input.Text.Contains("Alice"), "race header reverses race order");
        byRace?.OnClick();
        source.SetCell(cell, 0);
        Check(input.Text == "Tom", "race header restores stable order");
        Villager.RaceReads = 0;
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) panel.RefreshPanel();
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Console.WriteLine($"MEASURE: 100 unchanged refreshes: {allocated} bytes, {Villager.RaceReads} race reads");
        Check(allocated == 0 && Villager.RaceReads <= 300, "unchanged roster avoids repeated sort and temporary collections");
        roster[2].Race = "Z";
        panel.RefreshPanel();
        source.SetCell(cell, 0);
        Check(input.Text == "Ann", "changed race reorders existing rows");
        roster[2].Race = "Beaver";
        panel.RefreshPanel();
        source.SetCell(cell, 0);
        var field = input.Component;
        var keys = Eremite.MB.InputService;
        var focus = input.GameObject.Attached;
        (focus as ISelectHandler)?.OnSelect(null);
        Check(keys.IsLocked(), "block shortcuts before first typed character");
        field.isFocused = true;
        input.Text = "Draft";
        field.onValueChanged.Invoke?.Invoke(input.Text);
        source.SetCell(cell, 0);
        Check(input.Text == "Draft", "refresh preserves active input");
        source.SetCell(cell, 1);
        field.EndEdit("Draft");
        Check(!keys.IsLocked(), "row reuse releases keyboard");
        Check(roster[2].externalName == "Tom" && roster[3].externalName == "Ann" && !field.isFocused,
            "rebound row cancels draft and ignores late end edit");
        field.isFocused = true;
        (focus as ISelectHandler)?.OnSelect(null);
        keys.HarvestShortcut();
        input.Text = "Anna";
        field.onValueChanged.Invoke?.Invoke(input.Text);
        field.isFocused = false;
        field.EndEdit(input.Text);
        field.EndEdit("duplicate");
        Check(roster[3].externalName == "Anna", "new edit commits once to its owner");
        var pick = (UniverseLib.UI.Models.ButtonRef)typeof(VillagerCell).GetField("_villagerBtn", Hidden).GetValue(cell);
        pick.OnClick();
        Check(!keys.IsLocked() && roster[3].Picks == 1, "typing a shortcut then clicking opens the correct resident");
        keys.HarvestMode = false;
        (focus as IPointerClickHandler)?.OnPointerClick(new PointerEventData());
        Check(keys.IsLocked(), "click after submit reacquires input even without a new select");
        keys.LockInput(plugin);
        (focus as IDeselectHandler)?.OnDeselect(null);
        Check(keys.Locks.SetEquals(new object[] { plugin }), "deselect preserves foreign input locks");
        keys.ReleaseInput(plugin);
        (focus as ISelectHandler)?.OnSelect(null);
        focus?.GetType().GetMethod("OnDisable", Hidden).Invoke(focus, null);
        Check(!keys.IsLocked(), "hidden row releases input without end edit");
        Villager.RaceReads = GameObject.Searches = 0;
        for (var i = 0; i < 100; i++) source.SetCell(cell, i % 3);
        Console.WriteLine($"MEASURE: 100 resident rows: {Villager.RaceReads} sort key reads, {GameObject.Searches} component searches");
        Check(Villager.RaceReads == 0 && GameObject.Searches == 0 && count == log.Count, "row binding reuses order and label");
        roster[2].Dead = true;
        source.SetCell(cell, 0);
        Check(!cell.Enabled, "destroyed row disabled until refresh");
        roster.Remove(2);
        roster.Remove(3);
        panel.RefreshPanel();
        source.SetCell(cell, 0);
        Check(source.ItemCount == 1 && cell.Enabled && input.Text == "[game] " + v.externalName, "next refresh rebuilds current order");
    }

    private static void CheckResize(UIPanel panel)
    {
        var drag = panel.Dragger;
        var rect = panel.Rect;
        void Move(float x, float y)
        {
            InputManager.MousePosition = new(x, y);
            drag.OnResize();
        }
        bool Size(float w, float h) => Math.Abs(rect.rect.width - w) < 0.01f && Math.Abs(rect.rect.height - h) < 0.01f;

        InputManager.MousePosition = new(1200, 500);
        drag.OnBeginResize(Edge.Right);
        Move(1300, 500);
        Move(600, 450);
        Move(700, 400);
        Check(Size(panel.MinWidth, 500), "right edge waits for cursor to cross minimum on return");
        Move(1250, 400);
        Check(Size(850, 500) && rect.anchorMax.x * Screen.width == 1250, "right edge rejoins pointer without releasing mouse");
        Move(1200, 500);
        drag.OnEndResize();

        InputManager.MousePosition = new(1200, 250);
        drag.OnBeginResize(Edge.BottomRight);
        Move(1300, 150);
        Check(drag.WasResizing && Size(900, 600), "resize follows the initial grab on both axes");
        Move(600, 650);
        Check(Size(panel.MinWidth, panel.MinHeight), "overshoot clamps at both minima");
        Move(700, 200);
        Check(Size(panel.MinWidth, 550), "width stays clamped until pointer returns while height follows");
        Move(1200, 250);
        Check(Size(800, 500) && rect.anchorMin == new Vector2(0.25f, 0.25f), "no drift after crossing minimum");
        drag.OnEndResize();
        InputManager.MousePosition = new(402, 748);
        drag.OnBeginResize(Edge.TopLeft);
        Move(1100, 300);
        Check(Size(panel.MinWidth, panel.MinHeight), "opposite corner also clamps");
        Move(302, 798);
        Check(Size(900, 550) && rect.anchorMin.x == 0.1875f && rect.anchorMax.y == 0.8f,
            "new grab preserves pointer offset on left and top");
        drag.OnEndResize();
    }

    private static void MeasureBuildings(BuildingsUIPanel panel, ProductionBuilding building)
    {
        CheckResize(panel);
        var service = Serviceable.BuildingsService;
        building.Workers[1] = 0;
        panel.FillPanel();
        var handler = Handler<BuildingCell>(panel);
        var cell = new BuildingCell();
        cell.Prepare();
        handler.SetCell(cell, 0);
        service.BuildingReads = GameObject.Searches = 0;
        for (var i = 0; i < 100; i++) handler.SetCell(cell, 0);
        Console.WriteLine($"MEASURE: 100 building rows: {service.BuildingReads} collection reads, {GameObject.Searches} component searches");
        Check(service.BuildingReads == 0 && GameObject.Searches == 0, "building rows reuse snapshot and label");
        building.Workers[1] = 2;
        handler.SetCell(cell, 0);
        Check(!cell.Enabled, "occupied workplace invalidates displayed candidate");
        panel.FillPanel();
        Check(handler.ItemCount == 0, "next building refresh drops full workplace");
        var clicks = 0;
        cell.UpdateCell(building, _ => clicks++);
        cell.UpdateCell(building, selected => { if (ReferenceEquals(selected, building)) clicks += 2; });
        cell.Assign();
        Check(clicks == 2, "recycled building cell calls only its latest handler");
    }

    private sealed class OpinionRoll : System.Random
    {
        public double Value;
        public int Rolls;
        public override double NextDouble() { Rolls++; return Value; }
    }

    private static void CheckMoodTriggers(Plugin plugin, Villager v, Dictionary<int, Villager> roster, List<string> news)
    {
        var path = Path.Combine(Paths.ConfigPath, "opinions.ini");
        var original = File.ReadAllBytes(path);
        var count = news.Count;
        var clock = Serviceable.GameTimeService;
        var seasons = Serviceable.CalendarService.OnSeasonChanged;
        var other = roster[95] = new Villager { Id = 95, externalName = "Bob", raceModel = v.raceModel };
        var unnamed = roster[96] = new Villager { Id = 96, externalName = null };
        try
        {
            File.WriteAllLines(path, new[] { "[happy]", "happy", "[normal]", "normal", "[sad]", "sad" });
            OpinionsManager.LoadOpinions(path);
            plugin.Update();
            plugin.Update();
            Check(news.Count == count && seasons.Subscribers == 1, "silent initial resolve snapshot and one season listener");
            v.Impact = -8;
            other.Impact = 7;
            clock.Time = 1.99f;
            plugin.Update();
            Check(news.Count == count, "no early personal reaction");
            clock.Time = 2;
            plugin.Update();
            Check(news.Skip(count).SequenceEqual(new[] { "Alice normal" }), "individual drop by eight, not race average or smaller change");
            v.Impact = 0;
            clock.Time = 4;
            plugin.Update();
            Check(news.Count == count + 2 && news.Last() == "Alice happy", "rise by eight uses new mood");
            Eremite.Controller.GameController.IsGameActive = false;
            var before = news.Count;
            seasons.Change();
            v.Impact = -20;
            other.Impact = -20;
            plugin.Update();
            Check(news.Count == before, "no reaction in season frame");
            Time.frameCount++;
            plugin.Update();
            plugin.Update();
            Check(news.Skip(before).OrderBy(s => s).SequenceEqual(new[] { "Alice sad", "Bob sad" }),
                "paused next frame merges season and personal drops exactly once per villager");
            clock.Time = 6;
            plugin.Update();
            Check(news.Count == before + 2 && unnamed.ImpactReads == 0, "no repeated reaction or monitoring unnamed residents");
            PluginConfig.OpinionThreshold.Value = 0;
            var reads = v.ImpactReads;
            seasons.Change();
            Time.frameCount++;
            plugin.Update();
            Check(v.ImpactReads == reads && seasons.Subscribers == 0, "zero probability cancels pending season and monitoring");
            var roll = new OpinionRoll();
            var triggers = new OpinionTriggers(roll);
            var sample = new Dictionary<int, Villager> { [v.Id] = v };
            PluginConfig.OpinionThreshold.Value = 10;
            triggers.Update(sample);
            void Season(double chance)
            {
                roll.Value = chance;
                seasons.Change();
                Time.frameCount++;
                triggers.Update(sample);
            }
            Season(0.025);
            Check(news.Count == before + 2 && roll.Rolls == 1, "season rejects a roll at 2.5 percent");
            Season(0.0249);
            Check(news.Count == before + 3 && news.Last() == "Alice sad", "fractional season probability is not rounded down");
            v.Impact = 0;
            Season(0.05);
            Check(news.Count == before + 4 && news.Last() == "Alice happy" && roll.Rolls == 3,
                "combined season and sharp rise use one full-rate roll");
            triggers.Reset();
            PluginConfig.OpinionThreshold.Value = 100;
            plugin.Update();
            Check(news.Count == before + 4 && seasons.Subscribers == 1, "re-enable starts with fresh baseline");
        }
        finally
        {
            Eremite.Controller.GameController.IsGameActive = true;
            roster.Remove(95);
            roster.Remove(96);
            v.Impact = 0;
            File.WriteAllBytes(path, original);
            OpinionsManager.LoadOpinions(path);
            news.RemoveRange(count, news.Count - count);
        }
    }

    private static void CheckOpinions(FulfillNeeds task, List<string> news)
    {
        var path = Path.Combine(Paths.ConfigPath, "opinions.ini");
        var original = File.ReadAllBytes(path);
        var count = news.Count;
        var v = task.villager;
        var resolve = v.raceModel.initialResolve;
        try
        {
            File.WriteAllLines(path, new[] { "[normal]", "[unknown]", "private fixture", "[normal]", "new line", "[sad]", "sad line" });
            OpinionsManager.LoadOpinions(path);
            v.raceModel.initialResolve = 5;
            Invoke("OnBreakStarted", null, task);
            v.raceModel.initialResolve = 0;
            Invoke("OnBreakStarted", null, task);
            v.raceModel.initialResolve = 11;
            Invoke("OnBreakStarted", null, task);
            Check(news.Skip(count).SequenceEqual(new[] { "Alice new line", "Alice sad line" }), "new data reaches actual patch; absent section is silent");
            var log = Plugin.Instance.Logger.Lines;
            Check(log.Count(s => s.StartsWith("Warning:") && s.Contains("ignored")) == 1 && !log.Any(s => s.Contains("private fixture")),
                "one summary warning without file content");
            File.WriteAllLines(path, new[] { "[normal]", "first", "[normal]", "second" });
            OpinionsManager.LoadOpinions(path);
            Check(OpinionsManager.CountFor("[normal]") == 2, "repeated section appends instead of overwriting");
            OpinionsManager.Clear();
            var before = news.Count;
            Invoke("OnBreakStarted", null, task);
            Check(PluginConfig.ShowOpinion.Value && news.Count == before, "empty opinions do not mask enabled setting or publish news");
            var logCount = log.Count;
            File.WriteAllLines(path, new[] { "  # heading", "; note", "[happy]", "  ; skipped", "# skipped", "text; #1" });
            OpinionsManager.LoadOpinions(path);
            Check(log.Count == logCount && OpinionsManager.CountFor("[happy]") == 1, "standalone comments ignored without warnings");
            Invoke("OnBreakStarted", null, task);
            Check(news.Last() == "Alice text; #1", "inline comment markers remain in opinion");
            File.WriteAllLines(path, new[] { "[happy]", "happy", "[normal]", "normal", "[sad]", "sad" });
            OpinionsManager.LoadOpinions(path);
            Serviceable.ResolveService.CurrentThreshold = 12;
            Invoke("OnBreakStarted", null, task);
            Check(news.Last() == "Alice normal", "decadence raises the threshold above personal resolve");
            Serviceable.ResolveService.CurrentThreshold = 11;
            Invoke("OnBreakStarted", null, task);
            Check(news.Last() == "Alice happy", "personal resolve at current threshold is happy");
            Serviceable.ResolveService.CurrentThreshold = 10;
            var leaving = typeof(Plugin).GetMethod("OnVillagerLeaving", Hidden);
            void Loss(VillagerLossType kind) => leaving?.Invoke(null, new object[] { v, kind });
            before = news.Count;
            Loss(VillagerLossType.Death);
            Loss(VillagerLossType.Exile);
            PluginConfig.OpinionThreshold.Value = 0;
            Loss(VillagerLossType.Leave);
            PluginConfig.OpinionThreshold.Value = 100;
            Check(news.Count == before, "death, exile and zero chance do not give a last word");
            Loss(VillagerLossType.Leave);
            Check(news.Count == before + 1 && news.Last() == "Alice happy", "leaving uses individual mood before removal");
            void Preview(string line, string expected, string scenario)
            {
                File.WriteAllLines(path, new[] { "[happy]", line });
                OpinionsManager.LoadOpinions(path);
                Invoke("OnBreakStarted", null, task);
                Check(news.Last() == expected && Serviceable.NewsService.LastDescription == "Alice " + line, scenario);
            }
            var word = new string('я', 49);
            Preview(word, "Alice " + word, "55 characters remain intact");
            Preview(word + "я", "Alice " + word.Substring(0, 48) + "…", "long word fits with ellipsis and full tooltip");
            Preview("говорит о погоде " + word, "Alice говорит о погоде…", "preview ends on word boundary, tooltip is complete");
            var prefix = word.Substring(0, 47);
            Preview(prefix + "🌧дождь", "Alice " + prefix + "…", "preview does not split a surrogate pair");
        }
        finally
        {
            File.WriteAllBytes(path, original);
            OpinionsManager.LoadOpinions(path);
            news.RemoveRange(count, news.Count - count);
            v.raceModel.initialResolve = resolve;
        }
    }
}

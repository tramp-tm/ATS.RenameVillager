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
using UniverseLib.UI;

internal static partial class Stability
{
    // Bind once outside the measured loops. No reflection or console I/O in the samples.
    private static ListHandler<T, TCell> Handler<T, TCell>(UIPanel panel) where TCell : PanelCell =>
        (ListHandler<T, TCell>)panel.GetType().GetFields(Hidden)
            .Single(field => field.FieldType == typeof(ListHandler<T, TCell>)).GetValue(panel);

    private static void CheckMaintenance(Plugin plugin, VillagerUIPanel panel, Dictionary<int, Villager> roster, Villager v)
    {
        var log = plugin.Logger.Lines;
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

        roster[2] = new Villager { Id = 2, Race = "Beaver", externalName = "Tom" };
        roster[3] = new Villager { Id = 3, Race = "Beaver", externalName = "Ann" };
        panel.RefreshPanel();
        var source = Handler<VillagerRenameData,VillagerCell>(panel);
        var cell = new VillagerCell();
        cell.Prepare();
        source.SetCell(cell, 0);
        var input = (UniverseLib.UI.Models.InputFieldRef)typeof(VillagerCell).GetFields(Hidden)
            .Single(field => field.FieldType == typeof(UniverseLib.UI.Models.InputFieldRef)).GetValue(cell);
        Check(input.Text == "Tom", "first resident sorted by race then ID");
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
        Check(source.ItemCount == 1 && cell.Enabled && input.Text == v.externalName, "next refresh rebuilds current order");
    }

    private static void MeasureBuildings(BuildingsUIPanel panel, ProductionBuilding building)
    {
        var service = Serviceable.BuildingsService;
        building.Workers[1] = 0;
        panel.FillPanel();
        var handler = Handler<ProductionBuilding,BuildingCell>(panel);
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
            Invoke("villagerIsHavingBreak", null, task);
            v.raceModel.initialResolve = 0;
            Invoke("villagerIsHavingBreak", null, task);
            v.raceModel.initialResolve = 11;
            Invoke("villagerIsHavingBreak", null, task);
            Check(news.Skip(count).SequenceEqual(new[] { "Alice new line", "Alice sad line" }), "new data reaches actual patch; absent section is silent");
            var log = Plugin.Instance.Logger.Lines;
            Check(log.Count(s => s.StartsWith("Warning:") && s.Contains("ignored")) == 1 && !log.Any(s => s.Contains("private fixture")),
                "one summary warning without file content");
            File.WriteAllLines(path, new[] { "[normal]", "first", "[normal]", "second" });
            OpinionsManager.LoadOpinions(path);
            Check(OpinionsManager.CountFor("[normal]") == 2, "repeated section appends instead of overwriting");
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

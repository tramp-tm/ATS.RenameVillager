using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ATS.RenameVillager;
using BepInEx;
using BepInEx.Configuration;
using Eremite;
using Eremite.Buildings;
using Eremite.Characters.Behaviours;
using Eremite.Characters.Villagers;
using Eremite.Controller;
using Eremite.Services;
using UniverseLib;
using UniverseLib.UI;
using UniverseLib.UI.Widgets.ScrollView;

internal static partial class Stability
{
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
    static int failures;
    static void Check(bool condition, string name)
    {
        if (!condition) failures++;
        Console.WriteLine((condition ? "PASS: " : "FAIL: ") + name);
    }
    static void Invoke(string method, Plugin owner = null, params object[] args) =>
        typeof(Plugin).GetMethod(method, Hidden).Invoke(owner, args);

    static void Resources()
    {
        var ini = Path.Combine(Paths.ConfigPath, "opinions.ini");
        OpinionsManager.LoadOpinions(ini);
        Check(!OpinionsManager.HasAnyOpinions, "optional file absent");
        File.WriteAllText(ini, "[unknown]\nwrong\n[happy]\n  \n");
        OpinionsManager.LoadOpinions(ini);
        Check(!OpinionsManager.HasAnyOpinions, "unknown or empty sections do not activate opinions");
        File.WriteAllBytes(ini, new byte[] { 91,104,97,112,112,121,93,10,255 });
        OpinionsManager.LoadOpinions(ini);
        Check(!OpinionsManager.HasAnyOpinions, "invalid UTF-8 rejected");
        File.WriteAllText(ini, "[happy]\nwelcome\n[broken\nwrong\n[sad]\nbye\n");
        OpinionsManager.LoadOpinions(ini);
        Check(OpinionsManager.CountFor("[happy]") == 1 && OpinionsManager.CountFor("[sad]") == 1, "bad middle section isolated");
        File.WriteAllText(ini, "[happy]\nwelcome\n");
    }

    static void CheckCache(VillagerUIPanel panel, Dictionary<int, Villager> roster, Villager v)
    {
        var field = typeof(VillagerUIPanel).GetField("_villagersData", Hidden);
        var cache = (Dictionary<int,VillagerRenameData>)field.GetValue(panel);
        var replacement = new Villager();
        roster[1] = replacement;
        roster[2] = null;
        roster[3] = new Villager { Id = 3, Dead = true };
        panel.RefreshPanel();
        Check(cache.Count == 1 && ReferenceEquals(cache[1].villager, replacement), "same ID replacement, null and destroyed roster entries");
        replacement.Dead = true;
        panel.RefreshPanel();
        Check(cache.Count == 0, "destroyed cached villager evicted");
        roster[1] = v;
        roster.Remove(2);
        roster.Remove(3);
        panel.RefreshPanel();
    }

    static void Rename()
    {
        var v = new Villager();
        var data = new VillagerRenameData(v);
        data.UpdateName("Bob");
        Check(v.externalName == "Bob" && v.state.name == "Bob", "live rename");
        data.UpdateName(" ");
        Check(v.externalName == null && v.state.name == "initial", "reset original name");
        v.view.Dead = true;
        data.UpdateName("stale");
        Check(v.state.name == "initial", "destroyed dependent view blocks mutation");
        v.externalName = "preserve";
        v.Dead = true;
        data.UpdateName("stale");
        data.pick();
        Check(data.getName() == "" && v.externalName == "preserve" && v.Picks == 0, "Unity fake null");
        data.villager = null;
        Check(data.getName() == "", "ordinary null");
    }

    static void Assignment(Villager v)
    {
        var cell = new BuildingCell();
        var b = new ProductionBuilding { Workers = new[] { 1, 2 } };
        Serviceable.BuildingsService.ProductionBuildings.Add(b);
        Plugin.OpenBuildings(v);
        MeasureBuildings(Plugin.bPanel, b);
        cell.Prepare();
        cell.UpdateCell(b);
        var jobs = GameMB.VillagersService;
        cell.Assign();
        Check(jobs.Releases == 0 && jobs.Slot == -1, "last vacancy taken: preserve previous job");
        b.Workers[1] = 0;
        b.Dead = true;
        cell.Assign();
        Check(jobs.Releases == 0 && jobs.Slot == -1, "destroyed building ignored");
        b.Dead = false;
        b.Profession = null;
        cell.Assign();
        Check(jobs.Releases == 0 && jobs.Slot == -1, "missing profession cannot release a worker");
        b.Profession = "farmer";
        Plugin.OpenBuildings(v);
        cell.Assign();
        Check(jobs.Releases == 1 && jobs.Slot == 1, "assign exactly once to vacant slot");
        Plugin.OpenBuildings(v);
        jobs.RejectJob = true;
        cell.Assign();
        jobs.RejectJob = false;
        Check(jobs.Attempts == 2 && Plugin.bPanel.CurrentVillager == null &&
              Plugin.Instance.Logger.Lines.Count(s => s.Contains("assignment rejected") && s.Contains("SetProfession")) == 1,
              "service exception clears pending assignment, no retry and one stack trace");
    }

    static void Lifecycle()
    {
        var plugin = new Plugin();
        var v = new Villager();
        var roster = GameController.Instance.GameServices.Villagers;
        roster.Add(1, v);
        Invoke("Awake", plugin);
        Invoke("HookEveryGameStart");
        Check(Plugin.vPanel == null, "delay UI until Universe callback");
        Universe.Complete();
        var panel = Plugin.vPanel;
        Invoke("HookEveryGameStart");
        Invoke("Awake", plugin);
        var duplicate = new Plugin();
        Invoke("Awake", duplicate);
        Check(Plugin.Instance == plugin && Harmony.Calls == 1 && Harmony.Owners.Contains(MyPluginInfo.PLUGIN_GUID), "one stable owner");
        Check(panel != null && panel == Plugin.vPanel && UniversalUI.Calls == 1, "one panel per settlement");
        CheckCache(panel, roster, v);
        CheckMaintenance(plugin, panel, roster, v);
        var before = ScrollPool<VillagerCell>.Refreshes;
        Invoke("onAddVillager");
        Invoke("onDelVillager");
        Check(ScrollPool<VillagerCell>.Refreshes == before + 2, "both roster patches refresh");
        var news = Serviceable.NewsService.Messages;
        news.Add("foreign");
        var task = new FulfillNeeds { villager = v };
        void Break() => Invoke("villagerIsHavingBreak", null, task);
        PluginConfig.OpinionThreshold = 100;
        Break();
        PluginConfig.ShowOpinion = true;
        Invoke("villagerIsHavingBreak", null, new object[] { null });
        Invoke("villagerIsHavingBreak", null, new FulfillNeeds { villager = new Villager() });
        v.Dead = true;
        Break();
        v.Dead = false;
        v.raceModel.Dead = true;
        Break();
        v.raceModel.Dead = false;
        v.externalName = null;
        Break();
        v.externalName = "Alice";
        PluginConfig.OpinionThreshold = 0;
        Break();
        Check(news.SequenceEqual(new[] { "foreign" }), "disabled, destroyed, unnamed and zero chance preserve news");
        PluginConfig.OpinionThreshold = 100;
        Serviceable.NewsService.RejectNews = true;
        for (var i = 0; i < 10; i++) Break();
        Serviceable.NewsService.RejectNews = false;
        Check(plugin.Logger.Lines.Count(s => s.StartsWith("Error:") && s.Contains("news unavailable") && s.Contains("PublishNews")) == 1,
            "one stack trace for repeated news failures");
        Break();
        Check(news.SequenceEqual(new[] { "foreign", "Alice welcome" }), "publish one config-relative opinion");
        CheckOpinions(task, news);
        Assignment(v);
        var row = new VillagerCell();
        row.Prepare();
        row.UpdateCell(new VillagerRenameData(v));
        var oldBuildings = Plugin.bPanel;
        ScrollPool<BuildingCell>.FailRefresh = true;
        typeof(VillagerCell).GetMethod("AssignVillagerButtonClicked", Hidden).Invoke(row, null);
        ScrollPool<BuildingCell>.FailRefresh = false;
        Check(Plugin.bPanel == null && oldBuildings.CurrentVillager == null && Plugin.vPanel == panel
              && plugin.Logger.Lines.Count(s => s.Contains("scroll refresh: BuildingCell")) == 1,
              "building refresh failure isolates the failed panel");
        Invoke("OnDestroy", duplicate);
        Invoke("HookEveryGameStop");
        Invoke("HookEveryGameStop");
        before = ScrollPool<VillagerCell>.Refreshes;
        Invoke("onAddVillager");
        Invoke("onDelVillager");
        Check(ScrollPool<VillagerCell>.Refreshes == before, "roster hooks inactive after stop");
        Break();
        Check(news.Count == 2 && Plugin.vPanel == null && Plugin.bPanel == null && oldBuildings.CurrentVillager == null
            && UIPanel.Destroyed == 2 && roster[1] == v, "repeated stop detaches both panels without clearing game data");
        GameController.Instance = new();
        GameController.Instance.GameServices.Villagers[1] = new Villager();
        ScrollPool<VillagerCell>.FailRefresh = true;
        Invoke("HookEveryGameStart");
        ScrollPool<VillagerCell>.FailRefresh = false;
        Check(Plugin.vPanel == null && UIPanel.Destroyed == 3 && plugin.Logger.Lines.Count(s => s.Contains("scroll refresh: VillagerCell")) == 1,
              "partially activated panel released and logged once");
        Invoke("HookEveryGameStart");
        Check(Plugin.vPanel != null && Plugin.vPanel != panel && UniversalUI.Calls == 1, "new session reuses only overlay");
        Check(!Plugin.Owns(v) && Plugin.Owns(GameController.Instance.GameServices.Villagers[1]), "reused ID cannot select prior settlement resident");
        UniversalUI.Root.RootObject.Dead = true;
        before = ScrollPool<VillagerCell>.Refreshes;
        Invoke("onAddVillager");
        Plugin.ShowPanel();
        Check(ScrollPool<VillagerCell>.Refreshes == before, "dead overlay prevents UI callbacks");
        UniversalUI.Root.RootObject.Dead = false;
        Harmony.FailRemoval = true;
        Invoke("OnDestroy", plugin);
        Invoke("HookEveryGameStart");
        Check(!Plugin.InSettlement && Plugin.vPanel == null && Harmony.Owners.Contains("other.mod"), "hooks inert during failed removal");
        Harmony.FailRemoval = false;
        Invoke("OnDestroy", plugin);
        Invoke("OnDestroy", plugin);
        Universe.Complete();
        Check(Plugin.Instance == null && Plugin.vPanel == null && Harmony.Removals == 1 && Harmony.Owners.SetEquals(new[] { "other.mod" }), "idempotent owner-only shutdown");
        foreach (bool patchFailure in new[] { true, false })
        {
            Harmony.Fail = patchFailure;
            Universe.Fail = !patchFailure;
            var broken = new Plugin();
            Invoke("Awake", broken);
            Check(broken.Logger.Lines.Count(s => s.StartsWith("Fatal:") && s.Contains("Exception") && s.Contains("Plugin.Awake")) == 1,
                "critical startup error logged once with stack");
            Check(Plugin.Instance == null && Harmony.Owners.SetEquals(new[] { "other.mod" }) &&
                broken.Logger.Lines.Any(line => line.Contains("Exception")) && !broken.Logger.Lines.Any(line => line.Contains("is loaded!")),
                patchFailure ? "partial patch rollback" : "Universe failure rollback");
        }
        Universe.Fail = false;
        File.WriteAllBytes(Path.Combine(Paths.ConfigPath, "opinions.ini"), new byte[] { 255 });
        var restarted = new Plugin();
        Invoke("Awake", restarted);
        Check(restarted.Logger.Lines.Count(s => s.StartsWith("Warning:") && s.Contains("DecoderFallbackException")) == 1,
            "optional file failure logged at warning level");
        Universe.Complete();
        Invoke("HookEveryGameStart");
        var polls = KeyboardShortcut.Polls;
        restarted.Update();
        Check(Plugin.vPanel != null && !OpinionsManager.HasAnyOpinions && restarted.Logger.Lines.Count(s => s.Contains("DecoderFallbackException")) == 1
            && KeyboardShortcut.Polls == polls + 1, "bad optional file does not disable panels or duplicate shortcuts");
        Invoke("OnDestroy", restarted);
        Check(PluginConfig.ShowPanel == null && !OpinionsManager.HasAnyOpinions, "clear configuration bindings and opinions");
    }

    static int Main()
    {
        var temp = Directory.CreateTempSubdirectory("rename-villager-");
        var cwd = Environment.CurrentDirectory;
        try
        {
            Paths.ConfigPath = temp.CreateSubdirectory("config path").FullName;
            Environment.CurrentDirectory = temp.CreateSubdirectory("other mod").FullName;
            File.WriteAllText("opinions.ini", "[happy]\nwrong");
            Resources();
            Rename();
            Lifecycle();
            return failures == 0 ? 0 : 1;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally { Environment.CurrentDirectory = cwd; temp.Delete(true); }
    }
}

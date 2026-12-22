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
        var cache = (Dictionary<int,VillagerEntry>)field.GetValue(panel);
        var replacement = new Villager();
        roster[1] = replacement;
        roster[2] = null;
        roster[3] = new Villager { Id = 3, Dead = true };
        panel.RefreshPanel();
        Check(ScrollPool<VillagerCell>.Jumped, "first roster refresh starts at the top");
        Check(cache.Count == 1 && ReferenceEquals(cache[1].Villager, replacement), "same ID replacement, null and destroyed roster entries");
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
        var foreign = new Villager { externalName = "Faction" };
        var protectedName = new VillagerEntry(foreign);
        protectedName.UpdateName("Bob");
        protectedName.UpdateName("");
        Check(foreign.externalName == "Faction" && foreign.state.name == "initial" && foreign.state.tasksStringStates.Count == 0,
            "first rename and reset preserve foreign name without writing keys");
        var v = new Villager { externalName = null };
        var data = new VillagerEntry(v);
        data.UpdateName("Bob");
        Check(v.externalName == "Bob" && v.state.name == "Bob", "live rename");
        v.state.tasksStringStates["foreign"] = "keep";
        new VillagerEntry(v).UpdateName("Eve");
        var saved = System.Text.Json.JsonSerializer.Serialize(v.state, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
        var loaded = new Villager { externalName = null, state = System.Text.Json.JsonSerializer.Deserialize<State>(saved,
            new System.Text.Json.JsonSerializerOptions { IncludeFields = true }) };
        var restored = new VillagerEntry(loaded);
        Check(loaded.externalName == null, "constructing a row does not restore an alias");
        VillagerEntry.RestoreAlias(loaded);
        Check(restored.GetName() == "Eve" && loaded.externalName == "Eve", "restore alias from serialized state");
        loaded.externalName = "Faction";
        restored.UpdateName("");
        Check(loaded.externalName == "Faction" && loaded.state.name == "Eve", "reset cannot erase an intervening faction name");
        loaded.externalName = "Eve";
        restored.UpdateName("");
        Check(loaded.state.name == "initial" && loaded.externalName == null && loaded.state.tasksStringStates.Count == 1
            && loaded.state.tasksStringStates["foreign"] == "keep", "reset after rebind and reload preserves foreign keys");
        data.UpdateName(" ");
        Check(v.externalName == null && v.state.name == "initial", "reset original name");
        v.view.Dead = true;
        data.UpdateName("stale");
        Check(v.state.name == "initial", "destroyed dependent view blocks mutation");
        v.externalName = "preserve";
        v.Dead = true;
        data.UpdateName("stale");
        data.Pick();
        Check(data.GetName() == "" && v.externalName == "preserve" && v.Picks == 0, "Unity fake null");
        var missing = new VillagerEntry(null);
        missing.Pick();
        Check(missing.GetName() == "", "ordinary null");
    }

    static string Label(string key) => UIFactory.Labels.TryGetValue(key, out var label) ? label.text : "";

    static void ChooserFocus(Plugin plugin, Villager v, Dictionary<int, Villager> roster)
    {
        var panels = UniversalUI.Root.Panels;
        var attempts = GameMB.VillagersService.Attempts;
        VillagerUI.OpenBuildings(v);
        var first = VillagerUI.Buildings;
        panels.Raise(first.UIRoot);
        plugin.Update();
        Check(first == VillagerUI.Buildings && first.Enabled, "chooser keeps focus when raised");
        panels.ClickOutside();
        plugin.Update();
        Check(VillagerUI.Buildings == null && !first.UIRoot && first.CurrentVillager == null
            && ScrollPool<BuildingCell>.Live == 0 && !panels.HasListeners, "outside click destroys chooser and releases listeners and pool");

        VillagerUI.OpenBuildings(v);
        var second = VillagerUI.Buildings;
        panels.Raise(VillagerUI.Villagers.UIRoot);
        plugin.Update();
        Check(VillagerUI.Buildings == null && !second.UIRoot && VillagerUI.Villagers.Enabled, "return to roster destroys only the chooser");

        VillagerUI.OpenBuildings(v);
        var old = VillagerUI.Buildings;
        var other = roster[99] = new Villager { Id = 99 };
        VillagerUI.OpenBuildings(other);
        var current = VillagerUI.Buildings;
        Check(!old.UIRoot && current.CurrentVillager == other && ScrollPool<BuildingCell>.Live == 1,
            "another resident gets a fresh chooser");
        old.Choose(new ProductionBuilding());
        Check(current.CurrentVillager == other && GameMB.VillagersService.Attempts == attempts,
            "cancelled chooser cannot assign a different resident");
        current.SetActive(false);
        plugin.Update();
        Check(VillagerUI.Buildings == null && !current.UIRoot && !panels.HasListeners, "manual close also disposes chooser");
        roster.Remove(99);
    }

    static void Housing(Plugin plugin, Villager v, Dictionary<int, Villager> roster)
    {
        var homes = Serviceable.BuildingsService.Houses;
        var target = homes[10] = new House { Id = 10 };
        var old = homes[11] = new House { Id = 11 };
        var other = roster[97] = new Villager { Id = 97, externalName = "Bob" };
        var last = roster[98] = new Villager { Id = 98, externalName = "Sam" };
        old.Join(v);
        target.Join(other);
        target.state.lockedPlaces = 1;
        var row = new VillagerCell();
        row.Prepare();
        row.UpdateCell(new VillagerEntry(v));
        void Open() => UIFactory.Buttons["HomeButton"].OnClick();
        Open();
        var cell = new HouseCell();
        cell.Prepare();
        void Bind() => Handler<HouseCell>(VillagerUI.Houses).SetCell(cell, 0);
        Bind();
        Check(Handler<HouseCell>(VillagerUI.Houses).ItemCount == 2 && UIFactory.Buttons["Place0"].ButtonText.text == "Bob"
            && UIFactory.Buttons["Place1"].Component.interactable && !UIFactory.Buttons["Place2"].Component.interactable,
            "all houses with occupied, free and disabled locked slots");
        UIFactory.Buttons["HouseButton"].OnClick();
        Check(Eremite.Buildings.UI.HousePanel.Preview.Current == target && v.state.house == old.Id, "preview without moving");
        Open();
        Bind();
        void Click(int index) => UIFactory.Buttons["Place" + index].OnClick();
        Click(2);
        Check(v.state.house == old.Id && target.state.lockedPlaces == 1, "cannot force locked slot");
        target.Join(last);
        Click(1);
        Check(last.state.house == target.Id && v.state.house == old.Id && VillagerUI.Houses.Enabled,
            "automatic fill before click cancels without eviction");
        Bind();
        Click(0);
        plugin.Update();
        Check(v.state.house == target.Id && other.state.house == 0 && old.state.residents.Count == 0
            && target.state.residents.SequenceEqual(new[] { v.Id, last.Id }) && target.state.lockedPlaces == 1,
            "replace exactly the displayed occupant, not the last one");
        Check(VillagerUI.Houses == null && ScrollPool<HouseCell>.Live == 0, "release housing chooser after move");
        target.Leave(v);
        target.Leave(last);
        old.Join(v);
        target.Join(other);
        bool Move() => HousingAssignment.Move(v, old, target, 0, other);
        target.Compatible = false;
        Check(!Move() && v.state.house == old.Id, "incompatible housing refuses before eviction");
        target.Compatible = true;
        target.state.inHearthRange = false;
        Check(!Move() && other.state.house == target.Id, "outside hearth range");
        target.state.inHearthRange = true;
        target.Finished = false;
        Check(!Move(), "unfinished house rejected");
        target.Finished = true;
        homes[10] = new House { Id = 10 };
        Check(!Move(), "replaced house rejected by identity");
        homes[10] = target;
        target.state.lockedPlaces = 2;
        Check(!HousingAssignment.Move(v, old, target, 1, null), "lock changed after rendering");
        old.AfterLeave = () => { target.Leave(other); target.Join(last); };
        Check(!Move() && v.state.house == old.Id && last.state.house == target.Id && other.state.house == 0,
            "occupant changed during source release: restore mover without evicting replacement");
        old.AfterLeave = null;
        target.Leave(last);
        target.Join(other);
        target.AfterLeave = () => target.Join(last);
        Check(!Move() && v.state.house == old.Id && last.state.house == target.Id && other.state.house == 0,
            "refilled during eviction: do not overbook or undo game assignment");
        target.AfterLeave = null;
        target.Leave(last);
        target.Join(other);
        target.AfterLeave = () => old.Join(v);
        Check(!Move() && v.state.house == old.Id && other.state.house == target.Id,
            "mover automatically rehoused: restore displaced resident without double housing");
        target.AfterLeave = null;
        target.Leave(other);
        target.RejectJoin = true;
        Open();
        Bind();
        Click(0);
        plugin.Update();
        Check(v.state.house == old.Id && old.state.residents.SequenceEqual(new[] { v.Id })
            && VillagerUI.Houses == null && Label("RosterStatus") == PanelText.MoveFailed, "failed join restores source and reports failure");
        target.RejectJoin = false;
        Check(HousingAssignment.Move(v, old, target, 0, null) && v.state.house == target.Id
            && old.state.residents.Count == 0 && target.state.residents.SequenceEqual(new[] { v.Id }), "move into vacancy");
        Check(!HousingAssignment.Move(v, target, target, 0, v), "current home does not evict self");
        target.Leave(v);
        Open();
        Bind();
        UniversalUI.Root.Panels.ClickOutside();
        plugin.Update();
        Click(0);
        Check(v.state.house == 0 && !UniversalUI.Root.Panels.HasListeners, "dismissed chooser ignores stale click");
        target.Capacity = 7;
        var language = MB.ClientPrefsService.Language.Value;
        MB.ClientPrefsService.Language.Value = "ru-RU";
        Open();
        Check(Label("HousingStatus") == PanelText.Resident(v) + " | Бездомный", "Russian homeless status");
        MB.ClientPrefsService.Language.Value = language;
        Handler<HouseCell>(VillagerUI.Houses).SetCell(cell, 1);
        Check(UIFactory.Buttons["Place0"].Component.interactable && !UIFactory.Buttons["Place1"].Component.interactable,
            "additional capacity uses absolute lock boundary on next row");
        Click(0);
        plugin.Update();
        Check(v.state.house == target.Id && target.state.residents.SequenceEqual(new[] { v.Id }), "homeless resident can join from continuation row");
        Open();
        Check(Label("HousingStatus") == PanelText.Resident(v) + " | " + target.DisplayName, "housing status after move");
        Bind();
        Check(UIFactory.Buttons["HouseButton"].ButtonText.text.Contains("Home") && !UIFactory.Buttons["Place0"].Component.interactable,
            "current home marked even among identically named houses");
        VillagerUI.OpenBuildings(v);
        Check(VillagerUI.Houses == null && ScrollPool<HouseCell>.Live == 0 && VillagerUI.Buildings.Enabled,
            "workplace chooser replaces housing chooser");
        UniversalUI.Root.Panels.ClickOutside();
        plugin.Update();
        target.Leave(v);
        homes.Clear();
        roster.Remove(97);
        roster.Remove(98);
    }

    static void Assignment(Villager v)
    {
        var cell = new BuildingCell();
        var b = new ProductionBuilding { Workers = new[] { 3, 2 } };
        var smithy = new ProductionBuilding { Profession = "smith", Workers = new[] { 0, v.Id } };
        v.Work = smithy;
        v.state.workplaceIndex = 1;
        Serviceable.BuildingsService.ProductionBuildings.Add(b);
        Serviceable.BuildingsService.ProductionBuildings.Add(smithy);
        VillagerUI.OpenBuildings(v);
        var chooser = VillagerUI.Buildings;
        Check(!Label("SelectedVillager").Contains("#"), "workplace heading hides internal ID");
        Eremite.MB.ClientPrefsService.Value = "ru-RU";
        chooser.FillPanel(true);
        Check(Label("VacancyStatus").Contains("недоступно") && Label("VacancyStatus").Contains("Нет свободных"),
            "Russian vacancy and refusal use game language");
        Eremite.MB.ClientPrefsService.Value = "en-US";
        chooser.FillPanel();
        Check(chooser.Name == "Assign workplace" && Label("SelectedVillager").Contains("Alice"), "workplace heading identifies resident");
        Check(Handler<BuildingCell>(chooser).ItemCount == 0 && Label("VacancyStatus").Contains("No available"),
            "current workplace excluded even with free slot; empty state visible");
        Serviceable.BuildingsService.ProductionBuildings.Remove(smithy);
        MeasureBuildings(chooser, b);
        cell.Prepare();
        cell.UpdateCell(b, chooser.Choose);
        void OpenAndBind(ProductionBuilding target)
        {
            VillagerUI.OpenBuildings(v);
            chooser = VillagerUI.Buildings;
            cell.UpdateCell(target, chooser.Choose);
        }
        var jobs = GameMB.VillagersService;
        cell.Assign();
        Check(jobs.Releases == 0 && jobs.Slot == -1, "last vacancy taken: preserve previous job");
        Check(chooser.Enabled && Label("VacancyStatus").Contains("unavailable"), "stale vacancy refreshes chooser and explains refusal");
        b.Workers[1] = 0;
        b.Dead = true;
        cell.Assign();
        Check(jobs.Releases == 0 && jobs.Slot == -1, "destroyed building ignored");
        b.Dead = false;
        b.Profession = null;
        cell.Assign();
        Check(jobs.Releases == 0 && jobs.Slot == -1, "missing profession cannot release a worker");
        b.Profession = "farmer";
        Serviceable.BuildingsService.ProductionBuildings.Add(smithy);
        OpenAndBind(b);
        cell.Assign();
        Check(jobs.Releases == 1 && jobs.Slot == 1, "assign exactly once to vacant slot");
        Check(!chooser.UIRoot && VillagerUI.Buildings == null && ScrollPool<BuildingCell>.Live == 0
            && Label("RosterStatus").Contains("Assigned"), "successful assignment disposes chooser and remains visible on roster");
        Check(Label("RosterStatus").StartsWith("Alice:") && !Label("RosterStatus").Contains("#"), "status uses resident name instead of ID");
        Check(!ScrollPool<VillagerCell>.Jumped, "assignment preserves roster position");
        b.Workers[1] = 0;
        v.Work = smithy;
        v.Profession = "smith";
        smithy.Workers[1] = v.Id;
        jobs.Professions.Clear();
        OpenAndBind(b);
        jobs.RejectJob = true;
        cell.Assign();
        Check(v.Work == smithy && smithy.Workers[1] == v.Id && v.Profession == "smith", "rejected transfer restores exact previous slot");
        Check(Label("RosterStatus").Contains("restored"), "player notified of restored workplace");
        Check(jobs.Attempts == 3 && chooser.CurrentVillager == null &&
              Plugin.Instance.Logger.Lines.Count(s => s.Contains("assignment rejected") && s.Contains("SetProfession")) == 1,
              "service exception clears pending assignment, no retry and one stack trace");
        jobs.RejectJob = false;
        jobs.AfterRelease = () => b.Workers[1] = 9;
        OpenAndBind(b);
        cell.Assign();
        Check(v.Work == smithy && b.Workers[1] == 9, "lost vacancy during release restores old slot without displacing worker");
        jobs.AfterRelease = null;
        b.Workers[1] = 0;
        jobs.RejectJob = jobs.Partial = true;
        var attempts = jobs.Attempts;
        OpenAndBind(b);
        cell.Assign();
        Check(jobs.Attempts == attempts + 1 && v.Work == null, "partial service mutation blocks compensation");
        Check(Label("RosterStatus").Contains("failed"), "ambiguous failure visible without replay");
        jobs.RejectJob = jobs.Partial = false;
        jobs.Professions["idle"].Add(v);
        OpenAndBind(b);
        cell.Assign();
        Check(v.Work == b && b.Workers[1] == v.Id, "idle resident assigned without release");
        jobs.AfterRelease = () => throw new InvalidOperationException("release interrupted");
        attempts = jobs.Attempts;
        OpenAndBind(smithy);
        cell.Assign();
        Check(jobs.Attempts == attempts && chooser.CurrentVillager == null, "exception during release never replays assignment");
        Check(Label("RosterStatus").Contains("failed"), "release failure reported to player");
        v.Work = smithy;
        smithy.Workers[1] = v.Id;
        v.Profession = "smith";
        jobs.AfterRelease = () => v.Alive = false;
        OpenAndBind(b);
        cell.Assign();
        Check(!chooser.UIRoot && jobs.Attempts == attempts, "resident lost during transfer closes chooser without retry");
        v.Alive = true;
        jobs.AfterRelease = null;
    }

    static void Lifecycle()
    {
        var plugin = new Plugin();
        var v = new Villager();
        var roster = GameController.Instance.GameServices.Villagers;
        roster.Add(1, v);
        Invoke("Awake", plugin);
        Invoke("OnSettlementStarted");
        Check(VillagerUI.Villagers == null, "delay UI until Universe callback");
        Universe.Complete();
        var panel = VillagerUI.Villagers;
        Check(!typeof(Plugin).GetProperties(Hidden).Any(p => typeof(UIPanel).IsAssignableFrom(p.PropertyType)),
            "plugin does not hold panels");
        Check(typeof(BuildingsUIPanel).GetMethod("FindVacancy", Hidden) == null &&
            typeof(WorkplaceAssignment).GetMethod("FindVacancy", Hidden) != null, "vacancy rule belongs to assignment");
        Check(panel.Activations == 1, "panel construction does not cycle activation");
        Invoke("OnSettlementStarted");
        Invoke("Awake", plugin);
        var duplicate = new Plugin();
        Invoke("Awake", duplicate);
        Check(Plugin.Instance == plugin && Harmony.Calls == 1 && Harmony.Owners.Contains(MyPluginInfo.PLUGIN_GUID), "one stable owner");
        Check(panel != null && panel == VillagerUI.Villagers && UniversalUI.Calls == 1, "one panel per settlement");
        CheckCache(panel, roster, v);
        Check(!ScrollPool<VillagerCell>.Jumped, "roster refresh keeps scroll after shrinking");
        CheckMaintenance(plugin, panel, roster, v);
        if (UniversalUI.Root.Enabled) VillagerUI.Toggle();
        var before = ScrollPool<VillagerCell>.Refreshes;
        roster[4] = new Villager { Id = 4, externalName = null };
        new VillagerEntry(roster[4]).UpdateName("Late");
        roster[4].externalName = null;
        Invoke("OnVillagerSetup", null, roster[4]);
        Check(roster[4].externalName == "Late", "setup restores alias with roster hidden");
        plugin.Update();
        Check(ScrollPool<VillagerCell>.Refreshes == before, "hidden roster defers refresh");
        VillagerUI.Toggle();
        Check(ScrollPool<VillagerCell>.Refreshes == before + 1 && Handler<VillagerCell>(panel).ItemCount == 2,
            "opening synchronizes hidden changes once");
        Check(!ScrollPool<VillagerCell>.Jumped, "reopening does not reset scroll");
        before = ScrollPool<VillagerCell>.Refreshes;
        roster.Remove(4);
        Invoke("OnVillagerDied");
        Invoke("OnVillagerSetup", null, v);
        Invoke("OnVillagerDied");
        plugin.Update();
        plugin.Update();
        Check(ScrollPool<VillagerCell>.Refreshes == before + 1 && Handler<VillagerCell>(panel).ItemCount == 1,
            "visible roster coalesces burst into one refresh");
        var news = Serviceable.NewsService.Messages;
        news.Add("foreign");
        var task = new FulfillNeeds { villager = v };
        void Break() => Invoke("OnBreakStarted", null, task);
        PluginConfig.OpinionThreshold.Value = 100;
        Break();
        PluginConfig.ShowOpinion.Value = true;
        Invoke("OnBreakStarted", null, new object[] { null });
        Invoke("OnBreakStarted", null, new FulfillNeeds { villager = new Villager() });
        v.Dead = true;
        Break();
        v.Dead = false;
        v.raceModel.Dead = true;
        Break();
        v.raceModel.Dead = false;
        v.externalName = null;
        Break();
        v.externalName = "Alice";
        PluginConfig.OpinionThreshold.Value = 0;
        Break();
        Check(news.SequenceEqual(new[] { "foreign" }), "disabled, destroyed, unnamed and zero chance preserve news");
        PluginConfig.OpinionThreshold.Value = 100;
        Serviceable.NewsService.RejectNews = true;
        for (var i = 0; i < 10; i++) Break();
        Serviceable.NewsService.RejectNews = false;
        Check(plugin.Logger.Lines.Count(s => s.StartsWith("Error:") && s.Contains("news unavailable") && s.Contains("PublishNews")) == 1,
            "one stack trace for repeated news failures");
        Break();
        Check(news.SequenceEqual(new[] { "foreign", "Alice welcome" }), "publish one config-relative opinion");
        CheckOpinions(task, news);
        CheckMoodTriggers(plugin, v, roster, news);
        ChooserFocus(plugin, v, roster);
        Housing(plugin, v, roster);
        Assignment(v);
        VillagerUI.OpenBuildings(v);
        before = ScrollPool<VillagerCell>.Refreshes;
        VillagerUI.Toggle();
        Check(VillagerUI.Buildings == null && ScrollPool<BuildingCell>.Live == 0 && ScrollPool<VillagerCell>.Refreshes == before,
            "closing roster cancels building selection without refreshing");
        VillagerUI.Toggle();
        VillagerUI.OpenBuildings(v);
        v.Alive = false;
        Invoke("OnVillagerDied");
        plugin.Update();
        Check(VillagerUI.Buildings == null && ScrollPool<BuildingCell>.Live == 0
            && Handler<VillagerCell>(panel).ItemCount == 0, "dead resident closes building chooser and leaves no blank row");
        v.Alive = true;
        Invoke("OnVillagerSetup", null, v);
        plugin.Update();
        var row = new VillagerCell();
        row.Prepare();
        row.UpdateCell(new VillagerEntry(v));
        VillagerUI.OpenBuildings(v);
        var destroyed = UIPanel.Destroyed;
        var oldBuildings = VillagerUI.Buildings;
        var obsolete = new BuildingCell();
        obsolete.Prepare();
        obsolete.UpdateCell(new ProductionBuilding(), oldBuildings.Choose);
        ScrollPool<BuildingCell>.FailRefresh = true;
        typeof(VillagerCell).GetMethod("AssignVillagerButtonClicked", Hidden).Invoke(row, null);
        ScrollPool<BuildingCell>.FailRefresh = false;
        Check(VillagerUI.Buildings == null && oldBuildings.CurrentVillager == null && VillagerUI.Villagers == panel
              && plugin.Logger.Lines.Count(s => s.Contains("scroll refresh: BuildingCell")) == 1,
              "building refresh failure isolates the failed panel");
        Invoke("OnDestroy", duplicate);
        Invoke("OnSettlementEnding");
        Invoke("OnSettlementEnding");
        Check(Serviceable.CalendarService.OnSeasonChanged.Subscribers == 0, "season listener detached at settlement end");
        before = ScrollPool<VillagerCell>.Refreshes;
        Invoke("OnVillagerSetup", null, v);
        Invoke("OnVillagerDied");
        Check(ScrollPool<VillagerCell>.Refreshes == before, "roster hooks inactive after stop");
        Break();
        Check(news.Count == 2 && VillagerUI.Villagers == null && VillagerUI.Buildings == null && oldBuildings.CurrentVillager == null
            && UIPanel.Destroyed == destroyed + 2 && roster[1] == v, "repeated stop detaches both panels without clearing game data");
        Check(ScrollPool<VillagerCell>.Live == 0 && ScrollPool<BuildingCell>.Live == 0, "both pools unregistered exactly once before next settlement");
        GameController.Instance = new();
        GameController.Instance.GameServices.Villagers[1] = new Villager();
        var resident = GameController.Instance.GameServices.Villagers[1];
        resident.externalName = null;
        new VillagerEntry(resident).UpdateName("Saved");
        resident.externalName = null;
        before = ScrollPool<VillagerCell>.Refreshes;
        Invoke("OnSettlementStarted");
        Check(ScrollPool<VillagerCell>.Refreshes == before, "hidden settlement starts without binding rows");
        Check(resident.externalName == "Saved", "saved names restored before first roster opening");
        ScrollPool<VillagerCell>.FailRefresh = true;
        VillagerUI.Toggle();
        ScrollPool<VillagerCell>.FailRefresh = false;
        Check(VillagerUI.Villagers == null && UIPanel.Destroyed == destroyed + 3 && plugin.Logger.Lines.Count(s => s.Contains("scroll refresh: VillagerCell")) == 1,
            "partially activated panel released and logged once");
        ScrollPool<VillagerCell>.FailInitialize = true;
        KeyboardShortcut.Pressed = true;
        plugin.Update();
        Check(VillagerUI.Villagers == null && ScrollPool<VillagerCell>.Live == 0 && UIPanel.Destroyed == destroyed + 4,
            "failed constructor releases partial panel and pool");
        ScrollPool<VillagerCell>.FailInitialize = false;
        KeyboardShortcut.Pressed = false;
        plugin.Update();
        Check(VillagerUI.Villagers == null, "no automatic retry loop");
        KeyboardShortcut.Pressed = true;
        plugin.Update();
        KeyboardShortcut.Pressed = false;
        Check(VillagerUI.Villagers != null && UniversalUI.Root.Enabled && ScrollPool<VillagerCell>.Live == 1,
            "hotkey recovers and opens roster on first successful retry");
        Check(VillagerUI.Villagers != null && VillagerUI.Villagers != panel && UniversalUI.Calls == 1, "new session reuses only overlay");
        Check(!Plugin.Owns(v) && Plugin.Owns(GameController.Instance.GameServices.Villagers[1]), "reused ID cannot select prior settlement resident");
        VillagerUI.OpenBuildings(resident);
        obsolete.Assign();
        Check(VillagerUI.Buildings.CurrentVillager == resident && VillagerUI.Buildings.Enabled
            && !Label("VacancyStatus").Contains("unavailable"), "detached chooser cannot affect new settlement");
        UniversalUI.Root.RootObject.Dead = true;
        before = ScrollPool<VillagerCell>.Refreshes;
        Invoke("OnVillagerSetup", null, resident);
        VillagerUI.Toggle();
        Check(ScrollPool<VillagerCell>.Refreshes == before, "dead overlay prevents UI callbacks");
        UniversalUI.Root.RootObject.Dead = false;
        Harmony.FailRemoval = true;
        Invoke("OnDestroy", plugin);
        Invoke("OnSettlementStarted");
        Check(!Plugin.InSettlement && VillagerUI.Villagers == null && Harmony.Owners.Contains("other.mod"), "hooks inert during failed removal");
        Harmony.FailRemoval = false;
        Invoke("OnDestroy", plugin);
        Invoke("OnDestroy", plugin);
        Universe.Complete();
        Check(Plugin.Instance == null && VillagerUI.Villagers == null && Harmony.Removals == 1 && Harmony.Owners.SetEquals(new[] { "other.mod" }), "idempotent owner-only shutdown");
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
        Invoke("OnSettlementStarted");
        var polls = KeyboardShortcut.Polls;
        restarted.Update();
        Check(VillagerUI.Villagers != null && !OpinionsManager.HasAnyOpinions && restarted.Logger.Lines.Count(s => s.Contains("DecoderFallbackException")) == 1
            && KeyboardShortcut.Polls == polls + 1, "bad optional file does not disable panels or duplicate shortcuts");
        Invoke("OnDestroy", restarted);
        Check(PluginConfig.PanelHotkey == null && PluginConfig.ShowOpinion == null && PluginConfig.OpinionThreshold == null
            && !OpinionsManager.HasAnyOpinions, "clear configuration bindings and opinions");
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

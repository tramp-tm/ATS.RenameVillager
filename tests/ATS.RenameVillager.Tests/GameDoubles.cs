global using Harmony = Doubles.PatchOwner;
using System;
using System.Collections.Generic;
using Eremite.Buildings;
using Eremite.Characters.Villagers;
using UnityEngine;
using UniverseLib.UI;
using UniverseLib.UI.Models;
using UniverseLib.UI.Widgets.ScrollView;

namespace Doubles
{
    // Harmony attributes are real; only the process-wide detour operations are simulated.
    public class PatchOwner(string id)
    {
        public static HashSet<string> Owners = new() { "other.mod" };
        public static int Calls, Removals;
        public static bool Fail, FailRemoval;
        public void PatchAll(Type type)
        {
            Owners.Add(id);
            Calls++;
            if (Fail) throw new Exception("partial patch");
        }
        public void UnpatchSelf()
        {
            if (FailRemoval) throw new Exception("unpatch");
            Owners.Remove(id);
            Removals++;
        }
    }
}
namespace BepInEx
{
    public class BepInPlugin : Attribute { public BepInPlugin(string id, string name, string version) { } }
    public static class Paths { public static string ConfigPath; }
    public class BaseUnityPlugin : UnityEngine.Object
    {
        public Log Logger = new();
        public Configuration.ConfigFile Config = new();
    }
    public class Log
    {
        public List<string> Lines = new();
        public void LogInfo(object o) => Lines.Add("Info: " + o);
        public void LogWarning(object o) => Lines.Add("Warning: " + o);
        public void LogError(object o) => Lines.Add("Error: " + o);
        public void LogFatal(object o) => Lines.Add("Fatal: " + o);
    }
}
namespace BepInEx.Configuration
{
    public class ConfigDefinition { public ConfigDefinition(string section, string name) { } }
    public class ConfigDescription { public ConfigDescription(string text, object range, object[] tags) { } }
    public class ConfigEntry<T> { public T Value; }
    public class ConfigFile
    {
        public void Save() { }
        public ConfigEntry<T> Bind<T>(ConfigDefinition d, T value, ConfigDescription desc) => new() { Value = value };
    }
    public class KeyboardShortcut
    {
        public KeyboardShortcut(KeyCode key, KeyCode[] more) { }
        public static bool Pressed;
        public static int Polls;
        public bool IsDown() { Polls++; return Pressed; }
    }
}
namespace UnityEngine
{
    public class Object
    {
        public bool Dead;
        public static implicit operator bool(Object obj) => obj is { Dead: false };
        public static bool operator ==(Object a, Object b) => ReferenceEquals(a,b) || (!a && !b);
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object obj) => ReferenceEquals(this, obj);
        public override int GetHashCode() => base.GetHashCode();
    }
    public enum KeyCode { F9 }
    public enum LogType { Log, Warning, Error, Exception, Assert }
    public enum TextAnchor { MiddleLeft }
    public struct Vector2 { public Vector2(float x, float y) { } }
    public struct Color { public Color(float r, float g, float b) { } public static Color gray, black; }
    public class GameObject : Object
    {
        public GameObject transform => this;
        public GameObject gameObject => this;
        public GameObject Find(string name) => new();
        public void Destroy() => Dead = true;
        public T GetComponent<T>() where T:new() => new();
        public static int Searches, Created;
        public GameObject() { Created++; }
        public T GetComponentInChildren<T>() where T:new() { Searches++; return new(); }
        public void SetSiblingIndex(int index) { }
        public int GetSiblingIndex() => 0;
        public void SetActive(bool active) { }
    }
}
public static class Extensions { public static int RoundToInt(this float v) => (int)Math.Round(v); }
namespace UnityEngine.UI
{
    public class Image { public Color color; }
    public class Text { public string text; public TextAnchor alignment; }
    public class Selectable : GameObject
    {
        public Selectable GetOnEndEdit() => this;
        public void AddListener(Action<string> listener) { }
    }
}
namespace Eremite
{
    public static class Strings { public static bool IsNullOrWhiteSpace(this string s) => string.IsNullOrWhiteSpace(s); }
    public class MB
    {
        public static Services.Hooks Settings = new(), RichTextService = new(), InputService = new();
    }
    public class GameMB { public static Services.Hooks VillagersService = new(); }
}
namespace Eremite.Services
{
    public class Hooks
    {
        public Dictionary<int,Villager> Villagers = new();
        public int BuildingReads;
        private readonly List<ProductionBuilding> buildings = new();
        public List<ProductionBuilding> ProductionBuildings { get { BuildingReads++; return buildings; } }
        public Hooks VillagersService => this;
        public Hooks DefaultProfession => this;
        public string Name => "idle";
        public bool IsLocked() => false;
        public string GetColoredCounter(int value, bool forceNoPlus) => value.ToString();
        public int GetReputationTreshold(Model.RaceModel model) => 10;
        public List<string> Messages = new();
        public bool RejectNews;
        public void PublishNews(string text, string detail)
        {
            if (RejectNews) throw new InvalidOperationException("news unavailable");
            Messages.Add(text);
        }
        public int Releases, Slot = -1;
        public void ReleaseFromProfession(Villager v) => Releases++;
        public bool RejectJob;
        public int Attempts;
        public void SetProfession(Villager v, string name, ProductionBuilding b, int slot)
        {
            Attempts++;
            if (RejectJob) throw new InvalidOperationException("assignment rejected");
            Slot = slot;
        }
    }
    public class Serviceable { public static Hooks NewsService = new(), EffectsService = new(), BuildingsService = new(); }
}
namespace Eremite.Controller
{
    public class GameController : UnityEngine.Object
    {
        public static GameController Instance = new();
        public static bool IsGameActive = true;
        public Services.Hooks GameServices = new();
        public void StartGame() { }
        public void OnDestroy() { }
    }
}
namespace Eremite.Buildings
{
    public class Relic : ProductionBuilding { }
    public class ProductionBuilding : UnityEngine.Object
    {
        public bool AreWorkplacesActive = true;
        public string DisplayName = "farm", Profession = "farmer";
        public int[] Workers = { 1, 0 }, Workplaces = { 1, 2 };
        public bool IsNot<T>() => this is not T;
        public int CountWorkers() => Array.FindAll(Workers, w => w != 0).Length;
    }
}
namespace Eremite.Model.Sound { public class SoundModel { } }
namespace Eremite.Model
{
    public class RaceModel : UnityEngine.Object
    {
        public float initialResolve = 12;
        public RaceModel displayName => this;
        public string Text => "race";
    }
}
namespace Eremite.Characters.Villagers
{
    public enum VillagerLossType { Death }
    public class State { public string name = "initial"; public bool isMale; }
    public class View : UnityEngine.Object { public void ShowName(string s) { } public void HideName() { } }
    public class Villager : UnityEngine.Object
    {
        public int Id = 1, Picks;
        public static int RaceReads;
        private string race = "Human";
        public string Race { get { RaceReads++; return race; } set => race = value; }
        public Model.RaceModel raceModel = new(), professionModel = new();
        public State state = new();
        public View view = new();
        public string externalName = "Alice", Profession = "smith";
        public bool Alive = true;
        public bool IsAlive() => Alive;
        public int GetResolveImpact() => 0;
        public void SetUp() { }
        public void Pick() => Picks++;
        public void Die(VillagerLossType loss, string reason, bool show, float duration, Model.Sound.SoundModel sound) { }
    }
}
namespace Eremite.Characters.Behaviours { public class FulfillNeeds { public Villager villager; public void OnStart() { } } }
namespace UniverseLib.Config { }
namespace UniverseLib.Input { }
namespace UniverseLib.Utility { }
namespace TMPro { }
namespace UniverseLib
{
    public static class Universe
    {
        public static Action Complete;
        public static bool Fail;
        public static void Init(Action onInitialized, Action<string,LogType> logHandler)
        {
            Complete = onInitialized;
            if (Fail) throw new Exception("universe init");
        }
    }
    public static class RuntimeHelper { public static void SetColorBlock(object obj, Color a, Color b, Color c) { } }
}
namespace UniverseLib.UI.Models
{
    public class ButtonRef
    {
        public UnityEngine.UI.Selectable Component = new();
        public GameObject GameObject => Component;
        public UnityEngine.UI.Text ButtonText = new();
        public Action OnClick;
    }
    public class InputFieldRef : ButtonRef { public string Text; }
}
namespace UniverseLib.UI.Widgets.ScrollView
{
    public interface ICellPoolDataSource<T> { }
    public class ScrollPool<T>
    {
        public static int Refreshes;
        public void Initialize(ICellPoolDataSource<T> source) { }
        public static bool FailRefresh;
        public void Refresh(bool a, bool b)
        {
            if (FailRefresh) throw new Exception("scroll refresh: " + typeof(T).Name);
            Refreshes++;
        }
    }
}
namespace UniverseLib.UI
{
    public class UIBase { public GameObject RootObject = new(); public bool Enabled; }
    public static class UniversalUI
    {
        public static UIBase Root;
        public static int Calls;
        public static T RegisterUI<T>(string id, Action action) where T:UIBase,new()
        {
            Calls++;
            Root = new T();
            return (T)Root;
        }
        public static void SetUIActive(string id, bool enabled) => Root.Enabled = enabled;
    }
    public static class UIFactory
    {
        public static GameObject CreateHorizontalGroup(GameObject go, string name, bool a, bool b, bool c, bool d, int n, int padding, Color color) => new();
        public static ButtonRef CreateButton(GameObject parent, string name, string text) => new();
        public static GameObject CreateUIObject(string name, GameObject parent) => new();
        public static InputFieldRef CreateInputField(GameObject parent, string name, string text) => new();
        public static void SetLayoutElement(GameObject go, int minWidth=0, int minHeight=0, int flexibleWidth=0, int preferredWidth=0, int flexibleHeight=0) { }
        public static ScrollPool<T> CreateScrollPool<T>(GameObject parent, string name, out GameObject obj, out GameObject content, Color color)
        { obj = new(); content = new(); return new(); }
    }
}
namespace ATS.RenameVillager
{
    public static class MyPluginInfo { public const string PLUGIN_GUID = "ATS.RenameVillager", PLUGIN_NAME = PLUGIN_GUID, PLUGIN_VERSION = "1.1.0"; }
    public abstract class PanelCell
    {
        public GameObject UIRoot = new();
        public const int MinHeight = 25;
        public bool Enabled;
        public void Disable() => Enabled = false;
        public void Enable() => Enabled = true;
        public void Prepare() => CreateRow();
        protected abstract void CreateRow();
    }
    public abstract class UIPanel
    {
        public static int Destroyed;
        public static Color darkColor, ligthColor;
        public GameObject uiRoot = new(), TitleBar = new(), ContentRoot = new();
        public GameObject UIRoot => uiRoot;
        public abstract string Name { get; }
        public abstract bool CanDragAndResize { get; }
        public abstract int MinWidth { get; }
        public abstract int MinHeight { get; }
        public abstract Vector2 DefaultAnchorMin { get; }
        public abstract Vector2 DefaultAnchorMax { get; }
        protected UIPanel(UIBase owner) { ConstructUI(); }
        public virtual void ConstructUI() => ConstructPanelContent();
        protected abstract void ConstructPanelContent();
        public void SetActive(bool active) { }
        public void Destroy() { Destroyed++; uiRoot.Destroy(); }
    }
}

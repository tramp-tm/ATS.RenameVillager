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
    public abstract class AcceptableValueBase { public abstract object Clamp(object value); }
    public class AcceptableValueRange<T>(T min, T max) : AcceptableValueBase where T : IComparable<T>
    {
        public override object Clamp(object value) => min.CompareTo((T)value) > 0 ? min : max.CompareTo((T)value) < 0 ? max : value;
    }
    public class ConfigDescription(string text, AcceptableValueBase range, params object[] tags)
    {
        public string Description = text;
        public object[] Tags = tags;
        public AcceptableValueBase AcceptableValues = range;
    }
    public class ConfigEntry<T>(ConfigDescription description)
    {
        public event EventHandler SettingChanged;
        private T _value;
        public T Value
        {
            get => _value;
            set
            {
                _value = description.AcceptableValues == null ? value : (T)description.AcceptableValues.Clamp(value);
                SettingChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }
    public class ConfigFile
    {
        public void Save() { }
        public ConfigEntry<T> Bind<T>(ConfigDefinition d, T value, ConfigDescription desc) => new(desc) { Value = value };
    }
    public class KeyboardShortcut
    {
        public KeyboardShortcut(KeyCode key, params KeyCode[] more) { MainKey = key; }
        public KeyCode MainKey { get; }
        public static KeyCode PressedKey = KeyCode.F9;
        public static bool Pressed;
        public static int Polls;
        public bool IsDown() { Polls++; return Pressed && PressedKey == MainKey; }
    }
}
namespace UnityEngine
{
    public static class Time { public static int frameCount; }
    public class Object
    {
        public bool Dead;
        public static implicit operator bool(Object obj) => obj is { Dead: false };
        public static bool operator ==(Object a, Object b) => ReferenceEquals(a,b) || (!a && !b);
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object obj) => ReferenceEquals(this, obj);
        public override int GetHashCode() => base.GetHashCode();
    }
    public enum KeyCode { None, A, F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12, F13 }
    public enum LogType { Log, Warning, Error, Exception, Assert }
    public enum TextAnchor { MiddleLeft }
    public record struct Vector2(float x, float y);
    public static class Screen { public const int width = 1600, height = 1000; }
    public class RectTransform
    {
        public Vector2 anchorMin = new(0.25f, 0.25f), anchorMax = new(0.75f, 0.75f);
        public (float width, float height) rect => ((anchorMax.x - anchorMin.x) * Screen.width, (anchorMax.y - anchorMin.y) * Screen.height);
    }
    public record struct Vector4(float x, float y, float z, float w);
    public record struct Color(float r, float g, float b) { public static Color gray = new(0.5f, 0.5f, 0.5f), black; }
    public class MonoBehaviour : Object { public bool enabled = true; }
    public class GameObject : Object
    {
        public int MinWidth, PreferredWidth, FlexibleWidth;
        public int layoutPriority = 1;
        public Vector4 Padding;
        public GameObject Parent;
        public MonoBehaviour Attached;
        public T AddComponent<T>() where T : MonoBehaviour, new()
        {
            var component = new T();
            Attached = component;
            return component;
        }
        public GameObject transform => this;
        public GameObject gameObject => this;
        public GameObject Find(string name) => new();
        public void Destroy() => Dead = true;
        public T GetComponent<T>() where T:new() => new();
        public static int Searches, Created;
        public GameObject() { Created++; }
        public T GetComponentInChildren<T>() where T:new() { Searches++; return new(); }
        public void SetSiblingIndex(int index) { }
        private static int lastSibling;
        private int sibling;
        public void SetAsLastSibling() => sibling = ++lastSibling;
        public int GetSiblingIndex() => sibling;
        public void SetActive(bool active) { }
    }
}
public static class Extensions { public static int RoundToInt(this float v) => (int)Math.Round(v); }
namespace UnityEngine.EventSystems
{
    public class BaseEventData { }
    public class PointerEventData : BaseEventData
    {
        public enum InputButton { Left, Right }
        public InputButton button;
    }
    public interface ISelectHandler { void OnSelect(BaseEventData data); }
    public interface IDeselectHandler { void OnDeselect(BaseEventData data); }
    public interface IPointerClickHandler { void OnPointerClick(PointerEventData data); }
}
namespace UnityEngine.UI
{
    public class Image { public Color color; }
    public class Text : GameObject
    {
        public bool supportRichText;
        public string text;
        public TextAnchor alignment;
    }
    public struct ColorBlock { public Color normalColor, selectedColor, highlightedColor, pressedColor; }
    public class Selectable : GameObject
    {
        public ColorBlock colors;
        public Selectable GetOnEndEdit() => this;
        // InputField reports text width at priority 1. Unity takes the maximum on ties.
        public int EffectiveWidth(int textWidth) => layoutPriority > 1 ? PreferredWidth : Math.Max(PreferredWidth, textWidth);
        public readonly UnityEvent onValueChanged = new();
        public bool isFocused;
        public bool interactable = true;
        public string text;
        public void SetTextWithoutNotify(string input) => text = input;
        public void DeactivateInputField() => isFocused = false;
        public Action<string> EndEdit;
        public void AddListener(Action<string> listener) => EndEdit += listener;
        public class UnityEvent
        {
            public Action<string> Invoke;
            public void AddListener(Action<string> listener) => Invoke += listener;
        }
    }
}
namespace Eremite
{
    public static class Strings { public static bool IsNullOrWhiteSpace(this string s) => string.IsNullOrWhiteSpace(s); }
    public class MB
    {
        public static Services.Hooks Settings = new(), RichTextService = new(), InputService = new(), ClientPrefsService = new();
    }
    public class GameMB { public static Services.Hooks VillagersService = new(), GameBlackboardService = new(); }
}
namespace Eremite.Services
{
    public interface IInputService
    {
        void LockInput(object owner);
        void ReleaseInput(object owner);
    }
    public class Hooks : IInputService
    {
        public float Time;
        public UniRx.Seasons OnSeasonChanged = new();
        public Hooks Language => this;
        public string Value = "en-US";
        public Hooks OnFocusTransformRequested => this;
        public object Focused;
        public void OnNext(object target) => Focused = target;
        public Dictionary<int,Villager> Villagers = new();
        public Dictionary<int,House> Houses = new();
        public int BuildingReads;
        private readonly List<ProductionBuilding> buildings = new();
        public List<ProductionBuilding> ProductionBuildings { get { BuildingReads++; return buildings; } }
        public Hooks VillagersService => this;
        public Hooks DefaultProfession => this;
        public string Name => "idle";
        public readonly HashSet<object> Locks = new();
        public bool IsLocked() => Locks.Count != 0;
        public void LockInput(object owner) => Locks.Add(owner);
        public void ReleaseInput(object owner) => Locks.Remove(owner);
        public bool HarvestMode;
        public void HarvestShortcut() { if (!IsLocked()) HarvestMode = !HarvestMode; }
        public string GetColoredCounter(int value, bool forceNoPlus) => value.ToString();
        public int GetReputationTreshold(Model.RaceModel model) => 10;
        public int CurrentThreshold = 10;
        public int GetMinResolveForReputation(string race) => CurrentThreshold;
        public List<string> Messages = new();
        public string LastDescription;
        public bool RejectNews;
        public void PublishNews(string text, string detail)
        {
            if (RejectNews) throw new InvalidOperationException("news unavailable");
            Messages.Add(text);
            LastDescription = detail;
        }
        public int Releases, Slot = -1;
        public Dictionary<string, List<Villager>> Professions = new();
        public bool CanBeAssignedProfession(int id) => Professions.TryGetValue(Name, out var idle) && idle.Exists(v => v.Id == id);
        public Action AfterRelease;
        public bool Partial;
        public void ReleaseFromProfession(Villager v)
        {
            Releases++;
            if (v.Work != null) v.Work.Workers[v.state.workplaceIndex] = 0;
            v.Work = null;
            Professions[v.Profession] = new();
            v.Profession = Name;
            Professions[Name] = new() { v };
            AfterRelease?.Invoke();
        }
        public bool RejectJob;
        public int Attempts;
        public void SetProfession(Villager v, string name, ProductionBuilding b, int slot)
        {
            Attempts++;
            if (RejectJob && name == "farmer")
            {
                if (Partial) Professions[Name].Remove(v);
                throw new InvalidOperationException("assignment rejected");
            }
            Professions[Name].Remove(v);
            Professions[name] = new() { v };
            v.Profession = name;
            v.Work = b;
            v.state.workplaceIndex = slot;
            b.Workers[slot] = v.Id;
            Slot = slot;
        }
    }
    public class Serviceable
    {
        public static Hooks NewsService = new(), EffectsService = new(), BuildingsService = new(), ResolveService = new();
        public static Hooks GameTimeService = new(), CalendarService = new();
    }
}
namespace UniRx
{
    public class Seasons
    {
        private Action<Eremite.Model.Season> changed;
        public int Subscribers => changed?.GetInvocationList().Length ?? 0;
        public void Change() => changed?.Invoke(Eremite.Model.Season.Storm);
        public IDisposable Subscribe(Action<Eremite.Model.Season> listener)
        {
            changed += listener;
            return new Subscription(() => changed -= listener);
        }
        private sealed class Subscription(Action remove) : IDisposable { public void Dispose() => remove(); }
    }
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
    public class House : UnityEngine.Object
    {
        public int Id, Capacity = 3;
        public string DisplayName = "Shelter";
        public bool Finished = true, Compatible = true;
        public HouseState state = new();
        public Action AfterLeave;
        public bool RejectJoin;
        public bool IsFinished() => Finished;
        public bool CanHouse(Model.RaceModel race) => Compatible;
        public int GetMaxHousingPlaces() => Capacity;
        public int GetHousingPlaces() => Math.Max(0, Capacity - state.lockedPlaces);
        public void Join(Villager v)
        {
            if (RejectJoin || v.state.house != 0 || state.residents.Count >= GetHousingPlaces()) throw new InvalidOperationException("invalid join");
            state.residents.Add(v.Id);
            v.state.house = Id;
        }
        public void Leave(Villager v)
        {
            if (v.state.house != Id || !state.residents.Remove(v.Id)) throw new InvalidOperationException("invalid leave");
            v.state.house = 0;
            AfterLeave?.Invoke();
        }
    }
    public class HouseState
    {
        public int lockedPlaces;
        public bool inHearthRange = true;
        public List<int> residents = new();
    }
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
namespace Eremite.Buildings.UI
{
    public class HousePanel : UnityEngine.Object
    {
        public static HousePanel Preview = new();
        public House Current;
        public void Show(House house) => Current = house;
    }
}
namespace Eremite.Model.Sound { public class SoundModel { } }
namespace Eremite.Model
{
    public enum Season { Drizzle, Clearance, Storm }
    public class RaceModel : UnityEngine.Object
    {
        public float initialResolve = 12;
        public RaceModel displayName => this;
        public string Text;
    }
}
namespace Eremite.Characters.Villagers
{
    public enum VillagerLossType { None, Death, Leave, Exile }
    public class State
    {
        public string name = "initial";
        public bool isMale;
        public Dictionary<string, string> tasksStringStates = new();
        public int workplaceIndex;
        public int house;
    }
    public class View : UnityEngine.Object { public void ShowName(string s) { } public void HideName() { } }
    public class Villager : UnityEngine.Object
    {
        public readonly object transform = new();
        public int Id = 1, Picks;
        public static int RaceReads;
        private string race = "Human";
        public string Race { get { RaceReads++; return race; } set => race = value; }
        public Model.RaceModel raceModel = new(), professionModel = new();
        public State state = new();
        public View view = new();
        public string externalName = "Alice", Profession = "smith";
        public bool Alive = true;
        public Buildings.ProductionBuilding Work;
        public bool HasWorkplace() => Work != null;
        public Buildings.ProductionBuilding GetWorkplace() => Work;
        public bool IsAlive() => Alive;
        public int Impact, ImpactReads;
        public int GetResolveImpact() { ImpactReads++; return Impact; }
        public void SetUp() { }
        public void Pick() { if (!MB.InputService.HarvestMode) Picks++; }
        public void Die(VillagerLossType loss, string reason, bool show, float duration, Model.Sound.SoundModel sound) { }
    }
}
namespace Eremite.Characters.Behaviours { public class FulfillNeeds { public Villager villager; public void OnStart() { } } }
namespace UniverseLib.Config { }
namespace UniverseLib.Input { public static class InputManager { public static Vector2 MousePosition; } }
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
}
namespace UniverseLib.UI.Models
{
    public abstract class UIBehaviourModel { public abstract void Destroy(); }
    public class ButtonRef
    {
        public UnityEngine.UI.Selectable Component = new();
        public GameObject GameObject => Component;
        public UnityEngine.UI.Text ButtonText = new();
        public Action OnClick;
    }
    public class InputFieldRef : ButtonRef { public string Text { get => Component.text; set => Component.text = value; } }
}
namespace UniverseLib.UI.Widgets.ScrollView
{
    public interface ICellPoolDataSource<T> { }
    public class ScrollPool<T> : UIBehaviourModel
    {
        public static int Live;
        public ScrollPool() => Live++;
        public override void Destroy() => Live--;
        public static int Refreshes;
        public static bool FailInitialize;
        public void Initialize(ICellPoolDataSource<T> source)
        {
            if (FailInitialize) throw new Exception("pool initialization");
        }
        public static bool FailRefresh;
        public static bool Jumped;
        public void Refresh(bool setCellData, bool jumpToTop)
        {
            Jumped = jumpToTop;
            if (FailRefresh) throw new Exception("scroll refresh: " + typeof(T).Name);
            Refreshes++;
        }
    }
}
namespace UniverseLib.UI
{
    public class UIBase { public GameObject RootObject = new(); public bool Enabled; public Panels.PanelManager Panels = new(); }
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
        public static readonly Dictionary<string, UnityEngine.UI.Text> Labels = new();
        public static UnityEngine.UI.Text CreateLabel(GameObject parent, string name, string text, TextAnchor alignment, bool supportRichText = true)
            => Labels[name] = new() { text = text, alignment = alignment };
        public static GameObject CreateHorizontalGroup(GameObject go, string name, bool a, bool b, bool c, bool d, int n, Vector4 padding, Color color)
            => Objects[name] = new() { Padding = padding, Parent = go };
        public static readonly Dictionary<string, ButtonRef> Buttons = new();
        public static ButtonRef CreateButton(GameObject parent, string name, string text)
            => Buttons[name] = new() { ButtonText = { text = text }, Component = { Parent = parent } };
        public static readonly Dictionary<string, GameObject> Objects = new();
        public static GameObject CreateUIObject(string name, GameObject parent) => Objects[name] = new();
        public static InputFieldRef CreateInputField(GameObject parent, string name, string text) => new();
        public static GameObject SetLayoutElement(GameObject go, int minWidth=0, int minHeight=0, int flexibleWidth=0, int preferredWidth=0, int flexibleHeight=0)
        {
            (go.MinWidth, go.PreferredWidth, go.FlexibleWidth) = (minWidth, preferredWidth, flexibleWidth);
            return go;
        }
        public static ScrollPool<T> CreateScrollPool<T>(GameObject parent, string name, out GameObject obj, out GameObject content, Color color)
        { obj = new(); content = new(); return new(); }
    }
}
namespace ATS.RenameVillager
{
    public static class MyPluginInfo { public const string PLUGIN_GUID = "ATS.RenameVillager", PLUGIN_NAME = PLUGIN_GUID, PLUGIN_VERSION = "1.1.0"; }
    internal abstract class PanelCell
    {
        public GameObject UIRoot = new();
        public const int MinHeight = 25;
        public bool Enabled;
        public void Disable() => Enabled = false;
        public void Enable() => Enabled = true;
        public void Prepare() => CreateRow();
        protected abstract void CreateRow();
    }
}
namespace UniverseLib.UI.Panels
{
    public class PanelManager
    {
        public event Action OnPanelsReordered, OnClickedOutsidePanels;
        public bool HasListeners => OnPanelsReordered != null || OnClickedOutsidePanels != null;
        public void ClickOutside() => OnClickedOutsidePanels?.Invoke();
        public void Raise(GameObject root)
        {
            root.SetAsLastSibling();
            OnPanelsReordered?.Invoke();
        }
    }

    public class PanelDragger(PanelBase panel)
    {
        [Flags] public enum ResizeTypes { Top = 1, Left = 2, Right = 4, Bottom = 8, TopLeft = Top | Left, BottomRight = Bottom | Right }
        public PanelBase UIPanel => panel;
        public RectTransform Rect => panel.Rect;
        public bool WasDragging;
        public bool WasResizing;
        public virtual void OnBeginResize(ResizeTypes edge) => WasResizing = true;
        public virtual void OnResize() { }
        public void OnEndResize() => WasResizing = false;
    }
    public abstract class PanelBase
    {
        public static int Destroyed;
        public int Activations;
        public bool Enabled;
        public RectTransform Rect = new();
        public PanelDragger Dragger;
        protected virtual PanelDragger CreatePanelDragger() => new(this);
        public GameObject uiRoot = new(), TitleBar = new(), ContentRoot = new();
        public GameObject UIRoot => uiRoot;
        public abstract string Name { get; }
        public abstract bool CanDragAndResize { get; }
        public abstract int MinWidth { get; }
        public abstract int MinHeight { get; }
        public abstract Vector2 DefaultAnchorMin { get; }
        public abstract Vector2 DefaultAnchorMax { get; }
        public UIBase Owner { get; }
        protected PanelBase(UIBase owner) { Owner = owner; ConstructUI(); }
        protected virtual void LateConstructUI() { }
        public virtual void ConstructUI() { ConstructPanelContent(); Dragger = CreatePanelDragger(); }
        protected abstract void ConstructPanelContent();
        public virtual void SetActive(bool active)
        {
            Enabled = active;
            Activations++;
            if (active) Owner.Panels.Raise(UIRoot);
        }
        public void Destroy() { Destroyed++; uiRoot.Destroy(); }
    }
}

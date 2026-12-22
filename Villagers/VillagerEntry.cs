using Eremite.Characters.Villagers;

namespace ATS.RenameVillager;

internal sealed class VillagerEntry(Villager villager)
{
    private const string _originalKey = MyPluginInfo.PLUGIN_GUID + ".originalName";
    private const string _aliasKey = MyPluginInfo.PLUGIN_GUID + ".alias";
    internal Villager Villager { get; } = villager;
    internal string SortKey { get; set; }

    internal static int Resolve(Villager resident) =>
        resident.raceModel.initialResolve.RoundToInt() + resident.GetResolveImpact();

    internal static void RestoreAlias(Villager villager)
    {
        // Only restore our own alias. The game also uses externalName for factions.
        if (!villager || villager.state == null || !villager.view || !villager.IsAlive() ||
            !string.IsNullOrEmpty(villager.externalName) || !HasAlias(villager)) return;
        villager.externalName = villager.state.name;
        villager.view.ShowName(villager.externalName);
    }

    private static bool HasAlias(Villager villager)
    {
        var state = villager.state;
        return state.tasksStringStates != null && state.tasksStringStates.ContainsKey(_originalKey)
            && state.tasksStringStates.TryGetValue(_aliasKey, out var alias)
            && !string.IsNullOrWhiteSpace(alias) && alias == state.name;
    }

    internal bool IsManagedExternally => Villager && Villager.state != null
        && !string.IsNullOrEmpty(Villager.externalName)
        && (!HasAlias(Villager) || Villager.externalName != Villager.state.name);

    public void UpdateName(string input)
    {
        var villager = Villager;
        if (!villager || villager.state == null || !villager.view || !villager.IsAlive())
        {
            return;
        }
        var names = villager.state.tasksStringStates;
        if (names == null || IsManagedExternally) return;
        var hasAlias = HasAlias(villager);
        if (string.IsNullOrWhiteSpace(input))
        {
            if (!hasAlias) return;
            villager.state.name = names[_originalKey];
            names.Remove(_originalKey);
            names.Remove(_aliasKey);
            villager.externalName = null;
            villager.view.HideName();
        }
        else
        {
            if (!hasAlias) names[_originalKey] = villager.state.name;
            names[_aliasKey] = input;
            villager.state.name = input;
            villager.externalName = input;
            villager.view.ShowName(input);
        }
    }

    internal string GetName() => Villager ? Villager.externalName ?? "" : "";

    internal void Pick()
    {
        if (Villager && Villager.IsAlive()) Villager.Pick();
    }
}

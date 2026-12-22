using System;
using Eremite.Buildings;
using Eremite.Characters.Villagers;
using Eremite.Services;

namespace ATS.RenameVillager;

internal static class HousingAssignment
{
    internal static bool Registered(House house) => Plugin.InSettlement && house && house.state != null
        && Serviceable.BuildingsService.Houses.TryGetValue(house.Id, out var current) && ReferenceEquals(current, house);

    private static bool Suitable(House house, Villager v) => Plugin.Owns(v) && v.state != null && v.raceModel
        && Registered(house) && house.IsFinished() && house.state.inHearthRange && house.CanHouse(v.raceModel);

    internal static bool Accepts(House house, Villager v) => Suitable(house, v) && v.state.house != house.Id
        && !house.state.residents.Contains(v.Id) && house.state.residents.Count <= house.GetHousingPlaces();

    private static bool LivesIn(Villager v, House house) => Plugin.Owns(v) && v.state != null && Registered(house)
        && v.state.house == house.Id && house.state.residents.Contains(v.Id);

    private static bool Matches(House house, int slot, Villager occupant)
    {
        if (slot < 0 || slot >= house.GetHousingPlaces()) return false;
        var residents = house.state.residents;
        return slot >= residents.Count ? ReferenceEquals(occupant, null)
            : LivesIn(occupant, house) && residents[slot] == occupant.Id;
    }

    internal static bool Move(Villager v, House source, House target, int slot, Villager occupant)
    {
        if (!Accepts(target, v) || !Matches(target, slot, occupant)) return false;
        if (v.state.house == 0 ? !ReferenceEquals(source, null) : !LivesIn(v, source)) return false;

        // Stay on the game thread. Leave and Join refresh needs and perks and
        // may call other mods synchronously, so re-check after each mutation.
        var evicting = false;
        var moved = false;
        try
        {
            if (source) source.Leave(v);
            if (!Unhoused(v) || !Accepts(target, v) || !Matches(target, slot, occupant)) return false;
            var residents = target.state.residents;
            var count = residents.Count;
            if (occupant)
            {
                evicting = true;
                target.Leave(occupant);
                if (!Registered(target) || !ReferenceEquals(residents, target.state.residents)
                    || residents.Count != count - 1 || residents.Contains(occupant.Id)) return false;
            }
            if (!Unhoused(v) || !Accepts(target, v) || slot >= target.GetHousingPlaces()
                || residents.Count >= target.GetHousingPlaces()) return false;
            target.Join(v);
            moved = LivesIn(v, target) && target.state.residents.Count <= target.GetHousingPlaces();
            // HousePanel displays a compact list. Join appends; preserve the
            // positions of other residents only if the expected append occurred.
            if (moved && evicting && ReferenceEquals(residents, target.state.residents)
                && residents.Count == count && residents[count - 1] == v.Id && slot < count - 1)
            {
                residents.RemoveAt(count - 1);
                residents.Insert(slot, v.Id);
            }
            return moved;
        }
        finally
        {
            if (!moved)
            {
                if (evicting) Restore(occupant, target);
                if (source) Restore(v, source);
            }
        }
    }

    private static bool Unhoused(Villager v)
    {
        if (!Plugin.Owns(v) || v.state?.house != 0) return false;
        // A failed Join may already have appended the ID before setting state.house.
        foreach (var house in Serviceable.BuildingsService.Houses.Values)
            if (house && house.state != null && house.state.residents.Contains(v.Id)) return false;
        return true;
    }

    private static void Restore(Villager v, House house)
    {
        try
        {
            if (Unhoused(v) && Suitable(house, v) && house.state.residents.Count < house.GetHousingPlaces())
                house.Join(v);
        }
        catch (Exception error) { Plugin.LogError(error); }
    }
}

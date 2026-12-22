using System;
using Eremite;
using Eremite.Buildings;
using Eremite.Characters.Villagers;
using Eremite.Services;

namespace ATS.RenameVillager;

internal enum AssignmentResult { Success, Unavailable, Restored, Failed }

internal static class WorkplaceAssignment
{
    internal static int FindVacancy(ProductionBuilding building)
    {
        if (!building || !building.AreWorkplacesActive || !building.IsNot<Relic>()
            || building.Workplaces == null || building.Workers == null
            || string.IsNullOrWhiteSpace(building.Profession) || building.Profession == MB.Settings.DefaultProfession.Name
            || building.CountWorkers() >= building.Workplaces.Length) return -1;
        var slot = Array.IndexOf(building.Workers, 0);
        return slot < building.Workplaces.Length ? slot : -1;
    }

    internal static ProductionBuilding Current(Villager villager) =>
        villager.HasWorkplace() ? villager.GetWorkplace() as ProductionBuilding : null;

    private static bool Available(ProductionBuilding building, int slot, string profession) =>
        FindVacancy(building) >= 0 && building.Profession == profession
        && slot >= 0 && slot < building.Workplaces.Length && slot < building.Workers.Length
        && building.Workers[slot] == 0 && Serviceable.BuildingsService.ProductionBuildings.Contains(building);

    internal static AssignmentResult Transfer(Villager villager, ProductionBuilding target)
    {
        try { return TryTransfer(villager, target); }
        catch (Exception error)
        {
            // A release or recovery can fail after modifying the game. Never replay it.
            Plugin.LogError(error);
            return AssignmentResult.Failed;
        }
    }

    private static AssignmentResult TryTransfer(Villager villager, ProductionBuilding target)
    {
        if (!Plugin.Owns(villager) || villager.state == null || !villager.view) return AssignmentResult.Failed;
        var service = GameMB.VillagersService;
        if (service == null) return AssignmentResult.Failed;
        var slot = FindVacancy(target);
        if (slot < 0 || !Serviceable.BuildingsService.ProductionBuildings.Contains(target)) return AssignmentResult.Unavailable;
        var profession = target.Profession;
        var idle = MB.Settings.DefaultProfession.Name;
        var previous = villager.Profession;
        var oldSlot = villager.state.workplaceIndex;
        var old = Current(villager);
        if (old == target) return AssignmentResult.Unavailable;
        if (previous != idle && (!old || old.Profession != previous || old.Workers == null || oldSlot < 0
            || oldSlot >= old.Workers.Length || old.Workers[oldSlot] != villager.Id)) return AssignmentResult.Failed;

        // SetProfession updates the service lists before changing the actor. Never
        // compensate an ambiguous partial write, even if the actor still looks idle.
        bool IsIdle() => Plugin.Owns(villager) && villager.view && ReferenceEquals(service, GameMB.VillagersService)
            && villager.Profession == idle && !villager.HasWorkplace() && service.CanBeAssignedProfession(villager.Id)
            && service.Professions.TryGetValue(idle, out var workers) && workers.Contains(villager);

        if (previous != idle) service.ReleaseFromProfession(villager);
        try
        {
            if (IsIdle() && Available(target, slot, profession))
            {
                service.SetProfession(villager, profession, target, slot);
                return AssignmentResult.Success;
            }
        }
        catch (Exception error) { Plugin.LogError(error); }

        if (previous == idle) return AssignmentResult.Failed;
        if (IsIdle() && Available(old, oldSlot, previous))
        {
            service.SetProfession(villager, previous, old, oldSlot);
            return AssignmentResult.Restored;
        }
        Plugin.LogWarning("Transfer interrupted; previous workplace cannot be restored safely.");
        return AssignmentResult.Failed;
    }
}

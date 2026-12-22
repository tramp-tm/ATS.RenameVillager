using System;
using Eremite;
using Eremite.Characters.Villagers;

namespace ATS.RenameVillager;

internal static class PanelText
{
    private static bool Russian => MB.ClientPrefsService?.Language?.Value?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true;

    internal static string Roster => Russian ? "Жители" : "Villagers List";
    internal static string Workplace => Russian ? "Назначить на работу" : "Assign workplace";
    internal static string Refresh => Russian ? "Обновить" : "Refresh";
    internal static string Race => Russian ? "Раса" : "Race";
    internal static string Alias => Russian ? "Назначенное имя" : "Assigned name";
    internal static string Assign => Russian ? "Назначить" : "Assign";
    internal static string Home => Russian ? "Дом" : "Home";
    internal static string Homeless => Russian ? "Бездомный" : "Homeless";
    internal static string Housing => Russian ? "Выбрать жильё" : "Choose housing";
    internal static string NoHousing => Russian ? "Нет домов." : "No houses.";
    internal static string Locked => Russian ? "Закрыто" : "Locked";
    internal static string Free => Russian ? "Свободно" : "Vacant";
    internal static string Changed => Russian ? "Жильё изменилось. Проверьте места." : "Housing changed. Check the slots.";
    internal static string MoveFailed => Russian ? "Не удалось переселить. Проверьте жильё." : "Move failed. Check housing.";
    internal static string Show => Russian ? "Показать" : "Focus";
    internal static string Managed => Russian ? "[игра] " : "[game] ";
    internal static string Unavailable => Russian ? "Место недоступно." : "Workplace unavailable.";
    internal static string Empty => Russian ? "Нет свободных мест." : "No available workplaces.";
    internal static string Assigned => Russian ? "Новое место работы: " : "Assigned to ";
    internal static string Restored => Russian ? "Перевод отменён. Прежнее место восстановлено." : "Transfer cancelled. Previous workplace restored.";
    internal static string Failed => Russian ? "Не удалось назначить. Проверьте место работы." : "Transfer failed. Check the current workplace.";

    internal static string Resident(Villager villager)
    {
        if (!string.IsNullOrWhiteSpace(villager.externalName)) return villager.externalName;
        if (!string.IsNullOrWhiteSpace(villager.state?.name)) return villager.state.name;
        return villager.raceModel ? villager.raceModel.displayName.Text : Roster;
    }
}

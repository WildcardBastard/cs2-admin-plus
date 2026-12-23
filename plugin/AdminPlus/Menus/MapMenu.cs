using AdminPlus.Logic;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Menu;

namespace AdminPlus;

public partial class AdminPlus
{
    internal void OpenMaps(CCSPlayerController admin)
    {
        var menu = NewMenu("Map und Modus");

        if (Can(admin, MenuAction.ChangeMap))
        {
            // One pack without a rotation: its maps are listed right here.
            if (Config.MapPacks.Count == 1 && string.IsNullOrEmpty(Config.MapPacks[0].Cycle))
            {
                AddMapOptions(menu, Config.MapPacks[0]);
            }
            else
            {
                // Ab 1.6.0: jede Karte einzeln. "Alle Karten" nach Anfangsbuchstaben, dazu je Paket "Paket laden" (mit Rotation)
                // und die Kartenliste des Pakets.
                var all = MapIndex.All(Config.MapPacks);
                menu.AddMenuOption($"Alle Karten A-Z ({all.Count})", (p, _) => OpenAllMaps(p));
                foreach (var pack in Config.MapPacks)
                {
                    var entry = pack;
                    if (!string.IsNullOrEmpty(entry.Cycle))
                        menu.AddMenuOption($"Paket laden: {entry.Label}", (p, _) =>
                            Execute(p, MenuAction.ChangeMap, entry.Cycle, "Paket laden", () => AdminActions.LoadPack(entry)));
                    menu.AddMenuOption($"Karten: {entry.Label} ({entry.Maps.Count})", (p, _) => OpenPack(p, entry));
                }
            }
        }

        if (Can(admin, MenuAction.ChangeMode))
        {
            foreach (var mode in Config.Modes)
            {
                var entry = mode;
                menu.AddMenuOption($"Modus: {entry.Label}", (p, _) =>
                    Execute(p, MenuAction.ChangeMode, entry.Name, "", () => AdminActions.ChangeMode(entry)));
            }
        }

        menu.AddMenuOption("Zurück", (p, _) => OpenMain(p));
        Show(menu, admin);
    }

    private void OpenAllMaps(CCSPlayerController admin)
    {
        var menu = NewMenu("Alle Karten");
        var all = MapIndex.All(Config.MapPacks);
        foreach (var (group, count) in MapIndex.Groups(all))
        {
            var g = group;
            menu.AddMenuOption($"{g} ({count})", (p, _) => OpenMapGroup(p, g));
        }
        menu.AddMenuOption("Zurück", (p, _) => OpenMaps(p));
        Show(menu, admin);
    }

    private void OpenMapGroup(CCSPlayerController admin, string group)
    {
        var menu = NewMenu($"Karten {group}");
        if (Can(admin, MenuAction.ChangeMap))
        {
            foreach (var item in MapIndex.All(Config.MapPacks).Where(i => MapIndex.Group(i.Map) == group))
            {
                var entry = item;
                menu.AddMenuOption(entry.Map.Label, (p, _) =>
                    Execute(p, MenuAction.ChangeMap, entry.Map.Name ?? entry.Map.WorkshopId, "Alle Karten", () => AdminActions.PlayMap(entry)));
            }
        }
        menu.AddMenuOption("Zurück", (p, _) => OpenAllMaps(p));
        Show(menu, admin);
    }

    internal void OpenPack(CCSPlayerController admin, MapPack pack)
    {
        var menu = NewMenu(pack.Label);

        if (Can(admin, MenuAction.ChangeMap))
            AddMapOptions(menu, pack);

        menu.AddMenuOption("Zurück", (p, _) => OpenMaps(p));
        Show(menu, admin);
    }

    /// <summary>Maps of a pack. With a rotation the pack is loaded and starts with the chosen map (mode of the pack).</summary>
    private void AddMapOptions(IMenu menu, MapPack pack)
    {
        foreach (var map in pack.Maps)
        {
            var entry = map;
            if (!string.IsNullOrEmpty(pack.Cycle))
                menu.AddMenuOption(entry.Label, (p, _) =>
                    Execute(p, MenuAction.ChangeMap, entry.Name, pack.Name, () => AdminActions.LoadPack(pack, entry)));
            else
                menu.AddMenuOption(entry.Label, (p, _) =>
                    Execute(p, MenuAction.ChangeMap, string.IsNullOrEmpty(entry.WorkshopId) ? entry.Name : entry.WorkshopId, pack.Name,
                        () => AdminActions.ChangeMap(entry)));
        }
    }
}

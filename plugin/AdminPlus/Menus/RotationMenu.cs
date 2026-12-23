using AdminPlus.Logic;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace AdminPlus;

public partial class AdminPlus
{
    /// <summary>Ab 1.6.0: Rotation (HstxMapRotation) steuern.</summary>
    internal void OpenRotation(CCSPlayerController admin)
    {
        var menu = NewMenu("Rotation");
        menu.AddMenuOption($"Paket: {ActivePackLabel() ?? "unbekannt"}, Karte: {Server.MapName}", (_, _) => { }, true);

        if (Can(admin, MenuAction.RotationNext))
        {
            menu.AddMenuOption("Nächste Karte jetzt", (p, _) =>
                Execute(p, MenuAction.RotationNext, "", "", AdminActions.RotationNext));
            menu.AddMenuOption("Karte neu starten", (p, _) =>
                Execute(p, MenuAction.RotationNext, Server.MapName, "Neustart", AdminActions.RestartMap));
        }

        if (Can(admin, MenuAction.RotationExtend))
        {
            foreach (var minutes in RotationCommands.ExtendSteps)
            {
                var m = minutes;
                menu.AddMenuOption($"Verlängern: +{m} Min", (p, _) =>
                    Execute(p, MenuAction.RotationExtend, Server.MapName, $"+{m}", () => AdminActions.Extend(m)));
            }
        }

        menu.AddMenuOption("Zurück", (p, _) => OpenMain(p));
        Show(menu, admin);
    }
}

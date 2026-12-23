using AdminPlus.Logic;
using CounterStrikeSharp.API.Core;

namespace AdminPlus;

public partial class AdminPlus
{
    /// <summary>Ab 1.7.0: Neustart, Sperren, Plugins an/aus (nur @css/root, nur mit ServerControl.Enabled).</summary>
    internal void OpenServer(CCSPlayerController admin)
    {
        var menu = NewMenu("Server");
        var last = LastHostResult();
        if (last != null) menu.AddMenuOption(last, (_, _) => { }, true);

        if (Can(admin, MenuAction.ServerRestart))
            menu.AddMenuOption("Server neu starten ...", (p, _) => OpenServerConfirm(p, HostRequest.Restart, null));

        if (CanLock && Can(admin, MenuAction.ServerLock))
        {
            var locked = IsLocked();
            menu.AddMenuOption(locked ? "Server entsperren" : "Server sperren (Passwort)", (p, _) =>
            {
                Execute(p, MenuAction.ServerLock, "sv_password", locked ? "aus" : "an", () => LockServer(!locked));
                OpenServer(p);
            });
        }

        if (Can(admin, MenuAction.PluginToggle))
        {
            foreach (var name in ServerCtl.TogglePlugins)
            {
                var plugin = name;
                var state = PluginState(plugin);
                if (state == null) continue;
                var action = state.Value ? HostRequest.PluginOff : HostRequest.PluginOn;
                menu.AddMenuOption($"{plugin}: {(state.Value ? "an" : "aus")}", (p, _) => OpenServerConfirm(p, action, plugin));
            }
        }

        menu.AddMenuOption("Zurück", (p, _) => OpenMain(p));
        Show(menu, admin);
    }

    private void OpenServerConfirm(CCSPlayerController admin, string action, string? plugin)
    {
        var what = HostRequest.Describe(action, plugin);
        var menu = NewMenu($"{what}?");
        var menuAction = plugin == null ? MenuAction.ServerRestart : MenuAction.PluginToggle;
        menu.AddMenuOption($"Ja, in {HostRequest.CountdownSeconds} Sekunden", (p, _) =>
        {
            Execute(p, menuAction, plugin ?? "server", action, () => SubmitHostRequest(p, action, plugin));
            CloseMenu(p);
        });
        menu.AddMenuOption("Abbrechen", (p, _) => OpenServer(p));
        Show(menu, admin);
    }
}

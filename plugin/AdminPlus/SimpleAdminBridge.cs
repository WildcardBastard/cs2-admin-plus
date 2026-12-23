using AdminPlus.Logic;
using CS2_SimpleAdminApi;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Capabilities;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Microsoft.Extensions.Logging;

namespace AdminPlus;

/// <summary>
/// When CS2-SimpleAdmin is loaded, AdminPlus adds its map, settings and match entries to SimpleAdmin's admin menu
/// and !admin opens that single menu. Without SimpleAdmin (or when the bridge fails) the chat menu stays as it was.
/// Every action still runs through Execute, so permissions are checked again and the AUDIT line is written.
/// </summary>
public partial class AdminPlus
{
    private static readonly PluginCapability<ICS2_SimpleAdminApi> SimpleAdminCapability = new("simpleadmin:api");

    private ICS2_SimpleAdminApi? _simpleAdmin;
    private bool _bridgeReady;
    private bool _bridgeAttempted;

    /// <summary>True while SimpleAdmin's menu carries the AdminPlus entries, so !admin must not open a second menu.</summary>
    private bool BridgeActive => _bridgeReady;

    public override void OnAllPluginsLoaded(bool hotReload)
    {
        if (!Config.UseSimpleAdminMenu) return;

        // Servers without CS2-SimpleAdmin have no shared CS2-SimpleAdminApi.dll; code that names its types must not run there.
        if (!SimpleAdminApiPresent())
        {
            Logger.LogInformation("AdminPlus: CS2-SimpleAdmin nicht installiert, eigenes Chat-Menü bleibt aktiv");
            return;
        }

        try { ConnectSimpleAdmin(); }
        catch (Exception ex)
        {
            _bridgeReady = false;
            Logger.LogWarning(ex, "AdminPlus: Anbindung an CS2-SimpleAdmin fehlgeschlagen, eigenes Chat-Menü bleibt aktiv");
        }
    }

    private bool SimpleAdminApiPresent()
    {
        try
        {
            var context = AssemblyLoadContext.GetLoadContext(typeof(AdminPlus).Assembly) ?? AssemblyLoadContext.Default;
            return context.LoadFromAssemblyName(new AssemblyName("CS2-SimpleAdminApi")) != null;
        }
        catch (Exception)
        {
            return false;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ConnectSimpleAdmin()
    {
        if (_simpleAdmin != null) return;

        try
        {
            var api = SimpleAdminCapability.Get();
            if (api == null)
            {
                Logger.LogInformation("AdminPlus: CS2-SimpleAdmin nicht geladen, eigenes Chat-Menü bleibt aktiv");
                return;
            }

            _simpleAdmin = api;
            _bridgeAttempted = true;
            api.OnSimpleAdminReady += RegisterBridgeMenus;
            RegisterBridgeMenus();
        }
        catch (Exception ex)
        {
            _simpleAdmin = null;
            _bridgeReady = false;
            Logger.LogWarning(ex, "AdminPlus: Anbindung an CS2-SimpleAdmin fehlgeschlagen, eigenes Chat-Menü bleibt aktiv");
        }
    }

    private void RegisterBridgeMenus()
    {
        var api = _simpleAdmin;
        if (api == null || _bridgeReady) return;

        try
        {
            api.RegisterMenuCategory(BridgeMenus.CategoryId, BridgeMenus.CategoryName, BridgeMenus.CategoryPermission);
            var entries = BridgeMenus.All.Where(e => e.Id != "adminplus_server" || Config.ServerControl.Enabled).ToList();
            foreach (var entry in entries)
            {
                var id = entry.Id;
                api.RegisterMenu(BridgeMenus.CategoryId, id, entry.Title,
                    (player, context) => BuildBridgeMenu(api, id, context, player), entry.Permission, null);
            }

            _bridgeReady = true;
            Logger.LogInformation("AdminPlus: Einträge im Menü von CS2-SimpleAdmin registriert ({Count})", entries.Count);
        }
        catch (Exception ex)
        {
            _bridgeReady = false;
            Logger.LogWarning(ex, "AdminPlus: Menü-Einträge in CS2-SimpleAdmin konnten nicht registriert werden");
        }
    }

    public override void Unload(bool hotReload)
    {
        if (!_bridgeAttempted) return;

        try { DisconnectSimpleAdmin(); }
        catch (Exception ex) { Logger.LogWarning(ex, "AdminPlus: Abmeldung von CS2-SimpleAdmin fehlgeschlagen"); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void DisconnectSimpleAdmin()
    {
        var api = _simpleAdmin;
        if (api == null) return;

        try
        {
            api.OnSimpleAdminReady -= RegisterBridgeMenus;
            foreach (var entry in BridgeMenus.All)
                api.UnregisterMenu(BridgeMenus.CategoryId, entry.Id);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "AdminPlus: Menü-Einträge in CS2-SimpleAdmin konnten nicht entfernt werden");
        }

        _bridgeReady = false;
        _simpleAdmin = null;
    }

    private object BuildBridgeMenu(ICS2_SimpleAdminApi api, string id, MenuContext context, CCSPlayerController admin) => id switch
    {
        "adminplus_maps" => BuildMapsMenu(api, context, admin),
        "adminplus_rotation" => BuildRotationMenu(api, context, admin),
        "adminplus_server" => BuildServerMenu(api, context, admin),
        "adminplus_settings" => BuildSettingsMenu(api, context, admin),
        _ => BuildMatchMenu(api, context, admin),
    };

    private object BuildMapsMenu(ICS2_SimpleAdminApi api, MenuContext context, CCSPlayerController admin)
    {
        var menu = api.CreateMenuWithBack(context, admin);

        if (Can(admin, MenuAction.ChangeMap))
        {
            // Ab 1.6.0: jede Karte einzeln ("Alle Karten" nach Anfangsbuchstaben), dazu je Paket "Paket laden" (mit Rotation)
            // und die Kartenliste des Pakets. Eine Karte eines Pakets mit Rotation laedt das Paket und startet mit ihr.
            var all = MapIndex.All(Config.MapPacks);
            api.AddSubMenu(menu, $"Alle Karten A-Z ({all.Count})", p => BuildAllMapsMenu(api, p), false, null);
            foreach (var pack in Config.MapPacks)
            {
                var entry = pack;
                if (!string.IsNullOrEmpty(entry.Cycle))
                    api.AddMenuOption(menu, $"Paket laden: {entry.Label}", p =>
                        Execute(p, MenuAction.ChangeMap, entry.Cycle, "Paket laden", () => AdminActions.LoadPack(entry)), false, null);
                api.AddSubMenu(menu, $"Karten: {entry.Label} ({entry.Maps.Count})",
                    p => BuildPackMenu(api, entry, p), false, null);
            }
        }

        if (Can(admin, MenuAction.ChangeMode))
        {
            foreach (var mode in Config.Modes)
            {
                var entry = mode;
                api.AddMenuOption(menu, $"Modus: {entry.Label}", p =>
                    Execute(p, MenuAction.ChangeMode, entry.Name, "", () => AdminActions.ChangeMode(entry)), false, null);
            }
        }

        return menu;
    }

    private object BuildAllMapsMenu(ICS2_SimpleAdminApi api, CCSPlayerController admin)
    {
        var menu = api.CreateMenuWithBack("Alle Karten", BridgeMenus.CategoryId, admin);
        foreach (var (group, count) in MapIndex.Groups(MapIndex.All(Config.MapPacks)))
        {
            var g = group;
            api.AddSubMenu(menu, $"{g} ({count})", p => BuildMapGroupMenu(api, g, p), false, null);
        }
        return menu;
    }

    private object BuildMapGroupMenu(ICS2_SimpleAdminApi api, string group, CCSPlayerController admin)
    {
        var menu = api.CreateMenuWithBack($"Karten {group}", BridgeMenus.CategoryId, admin);
        foreach (var item in MapIndex.All(Config.MapPacks).Where(i => MapIndex.Group(i.Map) == group))
        {
            var entry = item;
            api.AddMenuOption(menu, entry.Map.Label, p =>
                Execute(p, MenuAction.ChangeMap, entry.Map.Name ?? entry.Map.WorkshopId, "Alle Karten", () => AdminActions.PlayMap(entry)), false, null);
        }
        return menu;
    }

    private object BuildPackMenu(ICS2_SimpleAdminApi api, MapPack pack, CCSPlayerController admin)
    {
        var menu = api.CreateMenuWithBack(pack.Label, BridgeMenus.CategoryId, admin);

        foreach (var map in pack.Maps)
        {
            var entry = map;
            if (!string.IsNullOrEmpty(pack.Cycle))
                api.AddMenuOption(menu, entry.Label, p =>
                    Execute(p, MenuAction.ChangeMap, entry.Name, pack.Name, () => AdminActions.LoadPack(pack, entry)), false, null);
            else
                api.AddMenuOption(menu, entry.Label, p =>
                    Execute(p, MenuAction.ChangeMap, string.IsNullOrEmpty(entry.WorkshopId) ? entry.Name : entry.WorkshopId, pack.Name,
                        () => AdminActions.ChangeMap(entry)), false, null);
        }

        return menu;
    }

    private object BuildRotationMenu(ICS2_SimpleAdminApi api, MenuContext context, CCSPlayerController admin)
    {
        var menu = api.CreateMenuWithBack(context, admin);
        api.AddMenuOption(menu, $"Paket: {ActivePackLabel() ?? "unbekannt"}, Karte: {CounterStrikeSharp.API.Server.MapName}", _ => { }, true, null);

        if (!HasRotation)
        {
            api.AddMenuOption(menu, "Keine Rotation auf diesem Server", _ => { }, true, null);
            return menu;
        }

        if (Can(admin, MenuAction.RotationNext))
        {
            api.AddMenuOption(menu, "Nächste Karte jetzt", p =>
                Execute(p, MenuAction.RotationNext, "", "", AdminActions.RotationNext), false, null);
            api.AddMenuOption(menu, "Karte neu starten", p =>
                Execute(p, MenuAction.RotationNext, CounterStrikeSharp.API.Server.MapName, "Neustart", AdminActions.RestartMap), false, null);
        }

        if (Can(admin, MenuAction.RotationExtend))
        {
            foreach (var minutes in RotationCommands.ExtendSteps)
            {
                var m = minutes;
                api.AddMenuOption(menu, $"Verlängern: +{m} Min", p =>
                    Execute(p, MenuAction.RotationExtend, CounterStrikeSharp.API.Server.MapName, $"+{m}", () => AdminActions.Extend(m)), false, null);
            }
        }

        return menu;
    }

    private object BuildServerMenu(ICS2_SimpleAdminApi api, MenuContext context, CCSPlayerController admin)
    {
        var menu = api.CreateMenuWithBack(context, admin);
        var last = LastHostResult();
        if (last != null) api.AddMenuOption(menu, last, _ => { }, true, null);
        if (!Config.ServerControl.Enabled)
        {
            api.AddMenuOption(menu, "Server-Steuerung ist aus", _ => { }, true, null);
            return menu;
        }

        if (Can(admin, MenuAction.ServerRestart))
            api.AddSubMenu(menu, "Server neu starten ...", p => BuildServerConfirm(api, p, HostRequest.Restart, null), false, null);

        if (CanLock && Can(admin, MenuAction.ServerLock))
        {
            var locked = IsLocked();
            api.AddMenuOption(menu, locked ? "Server entsperren" : "Server sperren (Passwort)", p =>
                Execute(p, MenuAction.ServerLock, "sv_password", locked ? "aus" : "an", () => LockServer(!locked)), false, null);
        }

        if (Can(admin, MenuAction.PluginToggle))
        {
            foreach (var name in Config.ServerControl.TogglePlugins)
            {
                var plugin = name;
                var state = PluginState(plugin);
                if (state == null) continue;
                var action = state.Value ? HostRequest.PluginOff : HostRequest.PluginOn;
                api.AddSubMenu(menu, $"{plugin}: {(state.Value ? "an" : "aus")}", p => BuildServerConfirm(api, p, action, plugin), false, null);
            }
        }

        return menu;
    }

    private object BuildServerConfirm(ICS2_SimpleAdminApi api, CCSPlayerController admin, string action, string? plugin)
    {
        var what = HostRequest.Describe(action, plugin);
        var menu = api.CreateMenuWithBack($"{what}?", BridgeMenus.CategoryId, admin);
        var menuAction = plugin == null ? MenuAction.ServerRestart : MenuAction.PluginToggle;
        api.AddMenuOption(menu, $"Ja, in {HostRequest.CountdownSeconds} Sekunden", p =>
            Execute(p, menuAction, plugin ?? "server", action, () => SubmitHostRequest(p, action, plugin)), false, null);
        return menu;
    }

    private object BuildSettingsMenu(ICS2_SimpleAdminApi api, MenuContext context, CCSPlayerController admin)
    {
        var menu = api.CreateMenuWithBack(context, admin);

        if (Can(admin, MenuAction.ChangeCvar))
        {
            foreach (var category in Config.Cvars.Select(c => c.Category).Distinct())
            {
                var name = category;
                api.AddSubMenu(menu, name, p => BuildCategoryMenu(api, name, p), false, null);
            }
        }

        if (Can(admin, MenuAction.SetBots))
            api.AddSubMenu(menu, $"Bots: {BotsLabel()}", p => BuildBotsMenu(api, p), false, null);

        if (Can(admin, MenuAction.LoadConfig))
            api.AddSubMenu(menu, "Config laden ...", p => BuildConfigsMenu(api, p), false, null);

        return menu;
    }

    private object BuildCategoryMenu(ICS2_SimpleAdminApi api, string category, CCSPlayerController admin)
    {
        var menu = api.CreateMenuWithBack(category, BridgeMenus.CategoryId, admin);

        foreach (var cvar in Config.Cvars.Where(c => c.Category == category))
        {
            var def = cvar;
            api.AddSubMenu(menu, def.Label, p => BuildCvarMenu(api, def, p), false, null);
        }

        return menu;
    }

    private object BuildCvarMenu(ICS2_SimpleAdminApi api, CvarDefinition def, CCSPlayerController admin)
    {
        var menu = api.CreateMenuWithBack(def.Label, BridgeMenus.CategoryId, admin);

        foreach (var value in CvarWhitelist.OptionsFor(def))
        {
            var chosen = value;
            api.AddMenuOption(menu, chosen, p =>
                Execute(p, MenuAction.ChangeCvar, def.Name, chosen,
                    () => AdminActions.SetCvar(Config.Cvars, def.Name, chosen, _configState)), false, null);
        }

        return menu;
    }

    private object BuildBotsMenu(ICS2_SimpleAdminApi api, CCSPlayerController admin)
    {
        var menu = api.CreateMenuWithBack($"Bots (bis Kartenwechsel), jetzt: {BotsLabel()}", BridgeMenus.CategoryId, admin);
        foreach (var choice in BotOverride.Choices)
        {
            var c = choice;
            api.AddMenuOption(menu, BotOverride.Label(c), p =>
                Execute(p, MenuAction.SetBots, "bots", BotOverride.Label(c), () => AdminActions.SetBots(c)), false, null);
        }
        return menu;
    }

    private object BuildConfigsMenu(ICS2_SimpleAdminApi api, CCSPlayerController admin)
    {
        var menu = api.CreateMenuWithBack("Config laden", BridgeMenus.CategoryId, admin);

        foreach (var name in ConfigCatalog.List(ConfigFolderPath))
        {
            var config = name;
            api.AddMenuOption(menu, config, p =>
                Execute(p, MenuAction.LoadConfig, config, "",
                    () => AdminActions.LoadConfig(ConfigFolderPath, Config.ConfigDirectory, config, _configState)), false, null);
        }

        return menu;
    }

    private object BuildMatchMenu(ICS2_SimpleAdminApi api, MenuContext context, CCSPlayerController admin)
    {
        var menu = api.CreateMenuWithBack(context, admin);

        void Add(string label, MenuAction action)
        {
            if (!Can(admin, action)) return;
            api.AddMenuOption(menu, label, p => Execute(p, action, "", "", () => AdminActions.Match(action, label)), false, null);
        }

        Add("Pause", MenuAction.MatchPause);
        Add("Fortsetzen", MenuAction.MatchResume);
        Add("Warmup beenden", MenuAction.WarmupEnd);
        Add("Teams tauschen", MenuAction.SwapTeams);

        if (Can(admin, MenuAction.MatchRestart))
            api.AddSubMenu(menu, "Neustart ...", p => BuildRestartConfirm(api, p), false, null);

        return menu;
    }

    private object BuildRestartConfirm(ICS2_SimpleAdminApi api, CCSPlayerController admin)
    {
        var menu = api.CreateMenuWithBack("Match wirklich neu starten?", BridgeMenus.CategoryId, admin);
        api.AddMenuOption(menu, "Ja, neu starten", p =>
            Execute(p, MenuAction.MatchRestart, "", "", () => AdminActions.Match(MenuAction.MatchRestart, "Match neu gestartet")), false, null);
        return menu;
    }
}

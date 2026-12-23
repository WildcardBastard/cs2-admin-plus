using System.Text.Json;
using AdminPlus.Logic;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Utils;
using Microsoft.Extensions.Logging;

namespace AdminPlus;

/// <summary>Ab 1.7.0: Server sperren (sv_password) und Auftraege an den Host-Dienst hstx-cs2-hostctl.</summary>
public partial class AdminPlus
{
    private bool _hostRequestPending;

    private ServerControlConfig ServerCtl => Config.ServerControl;
    private bool CanLock => ServerCtl.Enabled && ServerCtl.LockPassword.Length > 0;

    /// <summary>counterstrikesharp/plugins</summary>
    private string PluginsDir => Path.GetFullPath(Path.Combine(ModuleDirectory, ".."));

    /// <summary>counterstrikesharp/data/hstx-hostctl: hier liest der Host-Dienst den Auftrag.</summary>
    private string HostCtlDir => Path.GetFullPath(Path.Combine(ModuleDirectory, "..", "..", "data", "hstx-hostctl"));

    /// <summary>true = an, false = aus (in plugins/disabled), null = nicht vorhanden.</summary>
    private bool? PluginState(string name)
    {
        if (Directory.Exists(Path.Combine(PluginsDir, name))) return true;
        if (Directory.Exists(Path.Combine(PluginsDir, "disabled", name))) return false;
        return null;
    }

    private static bool IsLocked() => !string.IsNullOrEmpty(ConVar.Find("sv_password")?.StringValue);

    private ActionResult LockServer(bool locked)
    {
        if (locked)
        {
            if (!CanLock || !ServerControlRules.IsValidPassword(ServerCtl.LockPassword))
                return ActionResult.Invalid("Kein Sperr-Passwort in der Config.");
            Server.ExecuteCommand($"sv_password \"{ServerCtl.LockPassword}\"");
            return ActionResult.Ok("Server gesperrt (Passwort aus der Config). Wer drin ist, bleibt drin.");
        }
        Server.ExecuteCommand("sv_password \"\"");
        return ActionResult.Ok("Server entsperrt.");
    }

    /// <summary>Kuendigt im Chat an und schreibt den Auftrag nach CountdownSeconds.</summary>
    private ActionResult SubmitHostRequest(CCSPlayerController admin, string action, string? plugin)
    {
        if (!ServerCtl.Enabled) return ActionResult.Invalid("Server-Steuerung ist aus.");
        if (_hostRequestPending) return ActionResult.Invalid("Ein Auftrag läuft schon.");
        if (plugin != null && !ServerCtl.TogglePlugins.Contains(plugin, StringComparer.OrdinalIgnoreCase))
            return ActionResult.Invalid("Dieses Plugin ist nicht freigegeben.");
        if (!HostRequest.TryBuild(action, plugin, admin.SteamID, DateTimeOffset.UtcNow, out var json))
            return ActionResult.Invalid("Ungültiger Auftrag.");

        _hostRequestPending = true;
        var what = HostRequest.Describe(action, plugin);
        Server.PrintToChatAll($" {ChatColors.Red}[HSTX]{ChatColors.Default} {what} in {HostRequest.CountdownSeconds} Sekunden.");
        AddTimer(HostRequest.CountdownSeconds, () =>
        {
            try
            {
                Directory.CreateDirectory(HostCtlDir);
                var tmp = Path.Combine(HostCtlDir, HostRequest.FileName + ".tmp");
                File.WriteAllText(tmp, json);
                File.Move(tmp, Path.Combine(HostCtlDir, HostRequest.FileName), true);
                Server.PrintToChatAll($" {ChatColors.Red}[HSTX]{ChatColors.Default} {what} jetzt.");
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "AdminPlus: Auftrag an den Host konnte nicht geschrieben werden");
                Server.PrintToChatAll($" {ChatColors.Red}[HSTX]{ChatColors.Default} {what} fehlgeschlagen.");
            }
            finally { _hostRequestPending = false; }
        });
        return ActionResult.Ok($"{what} angekündigt.");
    }

    /// <summary>Letzte Rueckmeldung des Host-Dienstes (result.json), fuer die Menue-Ueberschrift.</summary>
    private string? LastHostResult()
    {
        try
        {
            var file = Path.Combine(HostCtlDir, HostRequest.ResultName);
            var info = new FileInfo(file);
            if (!info.Exists || info.Length > 4096) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            var root = doc.RootElement;
            var ok = root.TryGetProperty("ok", out var o) && o.ValueKind == JsonValueKind.True;
            var msg = root.TryGetProperty("message", out var m) ? m.GetString() ?? "" : "";
            return MenuText.Label((ok ? "Zuletzt: " : "Zuletzt abgelehnt: ") + msg, CenterMenus);
        }
        catch (Exception) { return null; }
    }
}

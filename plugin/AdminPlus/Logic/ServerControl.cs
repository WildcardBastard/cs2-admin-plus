using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AdminPlus.Logic;

/// <summary>
/// Ab 1.7.0: Server-Steuerung im Admin-Menue (nur @css/root). Sperren setzt sv_password im Spiel; Neustart und Plugins
/// an/aus schreibt AdminPlus als Auftrag in eine Datei, die ein Dienst auf dem Host ausfuehrt (hstx-cs2-hostctl). Der Dienst
/// prueft Aktion und Plugin-Namen selbst gegen seine eigene Liste; die Liste hier steuert nur, was das Menue anzeigt.
/// </summary>
public sealed class ServerControlConfig
{
    [JsonPropertyName("Enabled")]
    public bool Enabled { get; set; }

    /// <summary>Passwort fuer "Server sperren" (4 bis 32 Zeichen A-Z, a-z, 0-9, _ und -). Leer = kein Sperren im Menue.</summary>
    [JsonPropertyName("LockPassword")]
    [JsonConverter(typeof(TolerantStringConverter))]
    public string LockPassword { get; set; } = "";

    /// <summary>Plugin-Ordner (unter plugins/ bzw. plugins/disabled/), die sich im Menue umschalten lassen.</summary>
    [JsonPropertyName("TogglePlugins")]
    public List<string> TogglePlugins { get; set; } = new();
}

public static class ServerControlRules
{
    private static readonly Regex PasswordRx = new("^[A-Za-z0-9_-]{4,32}$", RegexOptions.CultureInvariant);
    private static readonly Regex PluginRx = new("^[A-Za-z0-9][A-Za-z0-9_.-]{0,47}$", RegexOptions.CultureInvariant);

    /// <summary>Ohne diese laesst sich der Server nicht mehr verwalten: nie umschaltbar.</summary>
    public static readonly IReadOnlySet<string> Protected = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "AdminPlus", "CS2-SimpleAdmin", "MenuManager", "MenuManagerCore", "PlayerSettings", "disabled",
    };

    public static bool IsValidPassword(string? pw) => pw != null && PasswordRx.IsMatch(pw);

    public static bool IsTogglable(string? name) =>
        name != null && PluginRx.IsMatch(name) && !name.Contains("..") && !Protected.Contains(name);

    public static ServerControlConfig Sanitize(ServerControlConfig? config, List<string> problems)
    {
        config ??= new ServerControlConfig();
        if (config.LockPassword.Length > 0 && !IsValidPassword(config.LockPassword))
        {
            problems.Add("ServerControl.LockPassword ungültig (4 bis 32 Zeichen A-Z, a-z, 0-9, _ -), Sperren ist aus");
            config.LockPassword = "";
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var plugins = new List<string>();
        foreach (var name in config.TogglePlugins ?? new List<string>())
        {
            if (!IsTogglable(name)) { problems.Add($"ServerControl.TogglePlugins: '{name}' nicht erlaubt, übersprungen"); continue; }
            if (seen.Add(name)) plugins.Add(name);
        }
        config.TogglePlugins = plugins;
        return config;
    }
}

/// <summary>Auftrag an den Host-Dienst. Nur diese drei Aktionen; der Dienst lehnt alles andere ab.</summary>
public static class HostRequest
{
    public const string Restart = "restart";
    public const string PluginOn = "plugin_on";
    public const string PluginOff = "plugin_off";
    public const string FileName = "request.json";
    public const string ResultName = "result.json";

    /// <summary>Sekunden zwischen Ankuendigung im Chat und Auftrag.</summary>
    public const int CountdownSeconds = 15;

    public static bool TryBuild(string action, string? plugin, ulong steamId, DateTimeOffset now, out string json)
    {
        json = "";
        var needsPlugin = action is PluginOn or PluginOff;
        if (action is not (Restart or PluginOn or PluginOff)) return false;
        if (needsPlugin && !ServerControlRules.IsTogglable(plugin)) return false;

        var payload = new Dictionary<string, object>
        {
            ["action"] = action,
            ["steamid"] = steamId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["at"] = now.ToUnixTimeSeconds(),
        };
        if (needsPlugin) payload["plugin"] = plugin!;
        json = JsonSerializer.Serialize(payload);
        return true;
    }

    /// <summary>Kurztext fuer Chat und Menue.</summary>
    public static string Describe(string action, string? plugin) => action switch
    {
        Restart => "Server-Neustart",
        PluginOn => $"{plugin} einschalten (mit Neustart)",
        PluginOff => $"{plugin} ausschalten (mit Neustart)",
        _ => action,
    };
}

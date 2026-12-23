using System.Globalization;

namespace AdminPlus.Logic;

/// <summary>Befehle an das Plugin HstxMapRotation (ab 1.12.0), die das Admin-Menue absetzt.</summary>
public static class RotationCommands
{
    public const string Next = "css_party next";

    public static readonly IReadOnlyList<int> ExtendSteps = new[] { 5, 10, 15 };

    /// <summary>Spielt eine Karte jetzt; HstxMapRotation waehlt Paket und Modus.</summary>
    public static bool TryBuildPlay(string? map, out string command)
    {
        command = "";
        if (!MapCommands.IsValidMapName(map)) return false;
        command = $"css_party play {map}";
        return true;
    }

    /// <summary>Verlaengert die laufende Karte um 1 bis 30 Minuten.</summary>
    public static bool TryBuildExtend(int minutes, out string command)
    {
        command = "";
        if (minutes is < 1 or > 30) return false;
        command = $"css_party extend {minutes.ToString(CultureInfo.InvariantCulture)}";
        return true;
    }
}

/// <summary>Feste Bot-Zahl fuer HstxBots (ab 1.5.0): AppDomain-Wert "hstx.bots.override", gilt bis zum Kartenwechsel.</summary>
public static class BotOverride
{
    public const string Key = "hstx.bots.override";

    /// <summary>Auswahl im Menue; null = Automatik.</summary>
    public static readonly IReadOnlyList<int?> Choices = new int?[] { null, 0, 2, 4, 6, 8, 10, 12 };

    public static bool IsAllowed(int? value) => Choices.Contains(value);

    public static string Label(int? value) => value == null ? "Automatik" : $"{value.Value.ToString(CultureInfo.InvariantCulture)} Bots";
}

/// <summary>Alle Karten aller Pakete, einmal je Karte, fuer "Alle Karten A-Z".</summary>
public static class MapIndex
{
    public sealed record Item(MapEntry Map, MapPack Pack);

    /// <summary>
    /// Je Kartenname ein Eintrag, alphabetisch nach Anzeigename. Liegt eine Karte in mehreren Paketen, gewinnt ein Paket mit
    /// Rotation (dann startet HstxMapRotation sie im richtigen Modus), sonst das erste Paket.
    /// </summary>
    public static List<Item> All(IEnumerable<MapPack> packs)
    {
        var byName = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);
        foreach (var pack in packs)
        {
            foreach (var map in pack.Maps)
            {
                // Workshop-Eintraege duerfen ohne Namen in der Config stehen: dann zaehlt die Workshop-ID als Schluessel.
                var key = !string.IsNullOrEmpty(map.Name) ? map.Name
                    : !string.IsNullOrEmpty(map.WorkshopId) ? "workshop:" + map.WorkshopId : null;
                if (key == null) continue;
                if (!byName.TryGetValue(key, out var have))
                    byName[key] = new Item(map, pack);
                else if (string.IsNullOrEmpty(have.Pack.Cycle) && !string.IsNullOrEmpty(pack.Cycle))
                    byName[key] = new Item(map, pack);
            }
        }
        return byName.Values
            .OrderBy(i => i.Map.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Map.Name ?? "", StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Gruppe im Menue: Anfangsbuchstabe A-Z, alles andere unter "0-9".</summary>
    public static string Group(MapEntry map)
    {
        var c = string.IsNullOrEmpty(map.Label) ? '#' : char.ToUpperInvariant(map.Label[0]);
        return c is >= 'A' and <= 'Z' ? c.ToString() : "0-9";
    }

    /// <summary>Gruppen in Menue-Reihenfolge ("0-9" zuerst), jeweils mit Anzahl.</summary>
    public static List<(string Group, int Count)> Groups(IEnumerable<Item> items) =>
        items.GroupBy(i => Group(i.Map))
            .OrderBy(g => g.Key == "0-9" ? "" : g.Key, StringComparer.Ordinal)
            .Select(g => (g.Key, g.Count()))
            .ToList();
}

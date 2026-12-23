using AdminPlus.Logic;
using Xunit;

namespace AdminPlus.Tests;

public class RotationMenuTests
{
    private static MapEntry M(string name, string label, string id = "") => new() { Name = name, Label = label, WorkshopId = id };

    [Fact]
    public void Play_and_extend_build_only_safe_commands()
    {
        Assert.True(RotationCommands.TryBuildPlay("aim_map", out var play));
        Assert.Equal("css_party play aim_map", play);
        Assert.False(RotationCommands.TryBuildPlay("aim_map; quit", out _));
        Assert.False(RotationCommands.TryBuildPlay(null, out _));

        Assert.True(RotationCommands.TryBuildExtend(10, out var ext));
        Assert.Equal("css_party extend 10", ext);
        Assert.False(RotationCommands.TryBuildExtend(0, out _));
        Assert.False(RotationCommands.TryBuildExtend(31, out _));
        Assert.All(RotationCommands.ExtendSteps, m => Assert.True(RotationCommands.TryBuildExtend(m, out _)));
    }

    [Fact]
    public void Bot_choices_are_automatic_or_small_even_numbers()
    {
        Assert.Contains(null, BotOverride.Choices);
        Assert.True(BotOverride.IsAllowed(null));
        Assert.True(BotOverride.IsAllowed(4));
        Assert.False(BotOverride.IsAllowed(5));
        Assert.False(BotOverride.IsAllowed(-1));
        Assert.Equal("Automatik", BotOverride.Label(null));
        Assert.Equal("4 Bots", BotOverride.Label(4));
    }

    [Fact]
    public void All_maps_once_each_sorted_and_prefer_packs_with_rotation()
    {
        var uebung = new MapPack { Name = "hstx_uebung", Label = "Übung", Maps = { M("aim_rush", "Aim Rush", "3105821815") } };
        var party = new MapPack { Name = "hstx_party", Label = "Party", Cycle = "party",
            Maps = { M("ar_wild", "AR Wild", "3661865345"), M("aim_rush", "Aim Rush", "3105821815"), M("4_player_ffa", "4 Player FFA", "3072739628") } };
        var classic = new MapPack { Name = "classic_maps", Label = "Classic", Cycle = "classic_maps", Maps = { M("de_dust2", "Dust 2") } };

        var all = MapIndex.All(new[] { uebung, party, classic });

        Assert.Equal(new[] { "4_player_ffa", "aim_rush", "ar_wild", "de_dust2" }, all.Select(i => i.Map.Name));
        Assert.Equal("party", all.Single(i => i.Map.Name == "aim_rush").Pack.Cycle);   // Paket mit Rotation gewinnt
        Assert.Equal("0-9", MapIndex.Group(all[0].Map));
        Assert.Equal("D", MapIndex.Group(all[3].Map));
        Assert.Equal(new[] { ("0-9", 1), ("A", 2), ("D", 1) }, MapIndex.Groups(all));
    }

    [Fact]
    public void Workshop_entries_without_name_are_indexed_by_workshop_id()
    {
        var pack = new MapPack { Name = "p", Label = "P", Cycle = "party",
            Maps = { new MapEntry { Name = null!, Label = "Nur ID", WorkshopId = "3105821815" }, M("aim_map", "Aim Map", "1") ,
                     new MapEntry { Name = null!, Label = "Leer", WorkshopId = "" } } };
        var all = MapIndex.All(new[] { pack });
        Assert.Equal(new[] { "Aim Map", "Nur ID" }, all.Select(i => i.Map.Label));
    }

    [Fact]
    public void A_map_only_in_a_pack_without_rotation_keeps_that_pack()
    {
        var uebung = new MapPack { Name = "hstx_uebung", Label = "Übung", Maps = { M("sandbag", "Sandbag", "3648561586") } };
        var item = Assert.Single(MapIndex.All(new[] { uebung }));
        Assert.Equal("", item.Pack.Cycle);
    }
}

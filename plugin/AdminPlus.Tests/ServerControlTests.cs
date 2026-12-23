using System.Text.Json;
using AdminPlus.Logic;
using Xunit;

namespace AdminPlus.Tests;

public class ServerControlTests
{
    [Theory]
    [InlineData("HstxDrop", true)]
    [InlineData("CS2-QuakeSounds", true)]
    [InlineData("AdminPlus", false)]
    [InlineData("cs2-simpleadmin", false)]
    [InlineData("disabled", false)]
    [InlineData("../etc", false)]
    [InlineData("a/b", false)]
    [InlineData("..x", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_plain_unprotected_plugin_names_are_togglable(string? name, bool ok) =>
        Assert.Equal(ok, ServerControlRules.IsTogglable(name));

    [Theory]
    [InlineData("geheim42", true)]
    [InlineData("abc", false)]
    [InlineData("mit leer", false)]
    [InlineData("quote\"x", false)]
    [InlineData("semi;colon", false)]
    public void Lock_password_is_restricted_to_safe_characters(string pw, bool ok) =>
        Assert.Equal(ok, ServerControlRules.IsValidPassword(pw));

    [Fact]
    public void Sanitize_drops_bad_entries_and_bad_password()
    {
        var problems = new List<string>();
        var cfg = ServerControlRules.Sanitize(new ServerControlConfig
        {
            Enabled = true, LockPassword = "x y",
            TogglePlugins = { "HstxDrop", "AdminPlus", "hstxdrop", "../x" },
        }, problems);
        Assert.Equal("", cfg.LockPassword);
        Assert.Equal(new[] { "HstxDrop" }, cfg.TogglePlugins);
        Assert.Equal(3, problems.Count);
        Assert.False(ServerControlRules.Sanitize(null, problems).Enabled);
    }

    [Fact]
    public void Requests_carry_only_action_plugin_steamid_and_time()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        Assert.True(HostRequest.TryBuild(HostRequest.Restart, null, 76561198000000001, now, out var restart));
        using (var doc = JsonDocument.Parse(restart))
        {
            Assert.Equal("restart", doc.RootElement.GetProperty("action").GetString());
            Assert.False(doc.RootElement.TryGetProperty("plugin", out _));
            Assert.Equal(1_800_000_000, doc.RootElement.GetProperty("at").GetInt64());
        }

        Assert.True(HostRequest.TryBuild(HostRequest.PluginOff, "HstxDrop", 1, now, out var off));
        Assert.Contains("\"plugin\":\"HstxDrop\"", off);
        Assert.False(HostRequest.TryBuild(HostRequest.PluginOn, "AdminPlus", 1, now, out _));
        Assert.False(HostRequest.TryBuild(HostRequest.PluginOn, null, 1, now, out _));
        Assert.False(HostRequest.TryBuild("rm", null, 1, now, out _));
    }

    [Fact]
    public void Server_actions_need_root()
    {
        foreach (var a in new[] { MenuAction.ServerRestart, MenuAction.ServerLock, MenuAction.PluginToggle })
            Assert.Equal(Permissions.Root, Permissions.RequiredFlag(a));
        Assert.Equal("@css/root", BridgeMenus.All.Single(e => e.Id == "adminplus_server").Permission);
    }
}

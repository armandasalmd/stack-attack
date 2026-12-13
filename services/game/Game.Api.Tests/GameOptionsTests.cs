using Microsoft.Extensions.Configuration;

namespace Game.Api.Tests;

public class GameOptionsTests
{
    private static GameOptions Load(params (string Key, string? Value)[] settings) =>
        GameOptions.From(new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => KeyValuePair.Create(s.Key, s.Value)))
            .Build());

    [Fact]
    public void Defaults_when_nothing_is_set()
    {
        var options = Load();

        Assert.Equal(":8080", options.Addr);
        Assert.Equal("*", options.AllowedOrigin);
    }

    [Fact]
    public void Empty_values_fall_back_to_defaults()
    {
        var options = Load(("GAME_ADDR", ""), ("GAME_ALLOWED_ORIGIN", ""));

        Assert.Equal(":8080", options.Addr);
        Assert.Equal("*", options.AllowedOrigin);
    }

    [Fact]
    public void Overrides_come_from_game_variables()
    {
        var options = Load(("GAME_ADDR", ":9999"), ("GAME_ALLOWED_ORIGIN", "https://play.example"));

        Assert.Equal(":9999", options.Addr);
        Assert.Equal("https://play.example", options.AllowedOrigin);
    }

    [Theory]
    [InlineData(":8080", "http://+:8080")]
    [InlineData("127.0.0.1:9000", "http://127.0.0.1:9000")]
    public void ListenUrl_converts_go_style_addresses(string addr, string expected) =>
        Assert.Equal(expected, new GameOptions { Addr = addr }.ListenUrl());
}

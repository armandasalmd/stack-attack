using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using StackAttack.Core.Configuration;
using StackAttack.Game.Api;

namespace StackAttack.Game.Api.Tests.Integration;

public class GameOptionsTests
{
    private static GameOptions Load(params (string Key, string? Value)[] settings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => KeyValuePair.Create(s.Key, s.Value)))
            .Build()
            .LoadServiceOptions<GameOptions>();

    [Fact]
    public void Defaults_when_nothing_is_set()
    {
        var options = Load();

        Assert.Equal(":8080", options.Addr);
        Assert.Equal("*", options.AllowedOrigin);
        Assert.Equal(TimeSpan.FromSeconds(10), options.IdentifyTimeout);
        Assert.Equal(TimeSpan.FromSeconds(30), options.SeatHoldTime);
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

    [Fact]
    public void Variables_without_the_prefix_are_ignored()
    {
        var options = Load(("ADDR", ":1234"), ("ACCOUNTS_ADDR", ":4321"));

        Assert.Equal(":8080", options.Addr);
    }

    [Theory]
    [InlineData("8080")]
    [InlineData("localhost")]
    [InlineData(":port")]
    public void Invalid_addr_fails_validation(string addr)
    {
        var error = Assert.Throws<OptionsValidationException>(() => Load(("GAME_ADDR", addr)));

        Assert.Contains("GAME_ADDR", error.Message);
    }

    [Fact]
    public void Identify_timeout_comes_from_its_variable()
    {
        var options = Load(("GAME_IDENTIFY_TIMEOUT", "00:00:03"));

        Assert.Equal(TimeSpan.FromSeconds(3), options.IdentifyTimeout);
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("01:00:00")]
    public void Identify_timeout_out_of_range_fails_validation(string timeout)
    {
        var error = Assert.Throws<OptionsValidationException>(() => Load(("GAME_IDENTIFY_TIMEOUT", timeout)));

        Assert.Contains("GAME_IDENTIFY_TIMEOUT", error.Message);
    }

    [Fact]
    public void Seat_hold_time_comes_from_its_variable()
    {
        var options = Load(("GAME_SEAT_HOLD_TIME", "00:01:00"));

        Assert.Equal(TimeSpan.FromMinutes(1), options.SeatHoldTime);
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("01:00:00")]
    public void Seat_hold_time_out_of_range_fails_validation(string time)
    {
        var error = Assert.Throws<OptionsValidationException>(() => Load(("GAME_SEAT_HOLD_TIME", time)));

        Assert.Contains("GAME_SEAT_HOLD_TIME", error.Message);
    }

    [Theory]
    [InlineData(":8080", "http://+:8080")]
    [InlineData("127.0.0.1:9000", "http://127.0.0.1:9000")]
    public void ListenUrl_converts_go_style_addresses(string addr, string expected) =>
        Assert.Equal(expected, new GameOptions { Addr = addr }.ListenUrl());
}

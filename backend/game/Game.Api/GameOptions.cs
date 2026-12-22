using System.ComponentModel.DataAnnotations;
using StackAttack.Core.Configuration;

namespace StackAttack.Game.Api;

/// <summary>Service settings, read from <c>GAME_*</c> environment variables.</summary>
/// <remarks>
/// Loaded by <see cref="ServiceOptionsExtensions.AddServiceOptions{T}"/>: a missing or empty variable keeps the
/// default below, and a value that breaks a rule stops the service at startup.
/// </remarks>
public sealed class GameOptions : ServiceOptions
{
    public const string DefaultAddr = ":8080";
    public const string DefaultAllowedOrigin = "*";
    public static readonly TimeSpan DefaultIdentifyTimeout = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan DefaultSeatHoldTime = TimeSpan.FromSeconds(30);

    public override string EnvironmentPrefix => "GAME_";

    /// <summary>TCP address to listen on, e.g. <c>:8080</c> or <c>127.0.0.1:9000</c> (<c>GAME_ADDR</c>).</summary>
    [ConfigurationKeyName("ADDR")]
    [RegularExpression(@"^[^:\s]*:\d{1,5}$", ErrorMessage = "Use host:port or :port, e.g. :8080.")]
    public string Addr { get; set; } = DefaultAddr;

    /// <summary>Browser origin allowed to call the API (CORS), or <c>*</c> (<c>GAME_ALLOWED_ORIGIN</c>).</summary>
    [ConfigurationKeyName("ALLOWED_ORIGIN")]
    [Required]
    public string AllowedOrigin { get; set; } = DefaultAllowedOrigin;

    /// <summary>
    /// How long a new WebSocket has to send its <c>identify</c> message before it is closed with 1008, as
    /// <c>hh:mm:ss</c> (<c>GAME_IDENTIFY_TIMEOUT</c>).
    /// </summary>
    [ConfigurationKeyName("IDENTIFY_TIMEOUT")]
    [Range(typeof(TimeSpan), "00:00:00.010", "00:05:00", ErrorMessage = "Use hh:mm:ss between 00:00:00.010 and 00:05:00.")]
    public TimeSpan IdentifyTimeout { get; set; } = DefaultIdentifyTimeout;

    /// <summary>
    /// How long a player whose connection dropped before the match keeps their seat, as <c>hh:mm:ss</c>
    /// (<c>GAME_SEAT_HOLD_TIME</c>). During a match the seat is always kept.
    /// </summary>
    [ConfigurationKeyName("SEAT_HOLD_TIME")]
    [Range(typeof(TimeSpan), "00:00:01", "00:10:00", ErrorMessage = "Use hh:mm:ss between 00:00:01 and 00:10:00.")]
    public TimeSpan SeatHoldTime { get; set; } = DefaultSeatHoldTime;

    /// <summary>Turns <see cref="Addr"/> into a Kestrel URL: <c>:8080</c> becomes <c>http://+:8080</c>.</summary>
    public string ListenUrl() => Addr.StartsWith(':') ? $"http://+{Addr}" : $"http://{Addr}";
}

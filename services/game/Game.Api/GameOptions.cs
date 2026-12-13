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

    public override string EnvironmentPrefix => "GAME_";

    /// <summary>TCP address to listen on, e.g. <c>:8080</c> or <c>127.0.0.1:9000</c> (<c>GAME_ADDR</c>).</summary>
    [ConfigurationKeyName("ADDR")]
    [RegularExpression(@"^[^:\s]*:\d{1,5}$", ErrorMessage = "Use host:port or :port, e.g. :8080.")]
    public string Addr { get; set; } = DefaultAddr;

    /// <summary>Browser origin allowed to call the API (CORS), or <c>*</c> (<c>GAME_ALLOWED_ORIGIN</c>).</summary>
    [ConfigurationKeyName("ALLOWED_ORIGIN")]
    [Required]
    public string AllowedOrigin { get; set; } = DefaultAllowedOrigin;

    /// <summary>Turns <see cref="Addr"/> into a Kestrel URL: <c>:8080</c> becomes <c>http://+:8080</c>.</summary>
    public string ListenUrl() => Addr.StartsWith(':') ? $"http://+{Addr}" : $"http://{Addr}";
}

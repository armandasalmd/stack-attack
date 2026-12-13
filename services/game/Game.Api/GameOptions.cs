namespace Game.Api;

/// <summary>Service settings, read from <c>GAME_*</c> environment variables.</summary>
public sealed class GameOptions
{
    public const string DefaultAddr = ":8080";
    public const string DefaultAllowedOrigin = "*";

    /// <summary>TCP address to listen on, e.g. <c>:8080</c> or <c>127.0.0.1:9000</c>.</summary>
    public string Addr { get; set; } = DefaultAddr;

    /// <summary>Browser origin allowed to call the API (CORS).</summary>
    public string AllowedOrigin { get; set; } = DefaultAllowedOrigin;

    /// <summary>
    /// Reads <c>GAME_ADDR</c> and <c>GAME_ALLOWED_ORIGIN</c>. A missing or empty value
    /// falls back to the local default.
    /// </summary>
    public static GameOptions From(IConfiguration configuration) => new()
    {
        Addr = NonEmpty(configuration["GAME_ADDR"]) ?? DefaultAddr,
        AllowedOrigin = NonEmpty(configuration["GAME_ALLOWED_ORIGIN"]) ?? DefaultAllowedOrigin,
    };

    /// <summary>Turns <see cref="Addr"/> into a Kestrel URL: <c>:8080</c> becomes <c>http://+:8080</c>.</summary>
    public string ListenUrl() => Addr.StartsWith(':') ? $"http://+{Addr}" : $"http://{Addr}";

    private static string? NonEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;
}

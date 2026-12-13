namespace StackAttack.Core.Configuration;

/// <summary>
/// Base class for a service's settings. Each service reads its settings from environment
/// variables that share one prefix (e.g. <c>GAME_ADDR</c>, <c>GAME_ALLOWED_ORIGIN</c>).
/// </summary>
/// <remarks>
/// Derived classes set defaults in property initialisers, map each property to its variable
/// name (without the prefix) with <see cref="Microsoft.Extensions.Configuration.ConfigurationKeyNameAttribute"/>,
/// and declare rules with DataAnnotations (<c>[Required]</c>, <c>[RegularExpression]</c>, ...).
/// Load them with <see cref="ServiceOptionsExtensions.AddServiceOptions{T}"/>, which fails at
/// startup if a rule is broken.
/// </remarks>
public abstract class ServiceOptions
{
    /// <summary>Prefix shared by this service's environment variables, e.g. <c>GAME_</c>.</summary>
    public abstract string EnvironmentPrefix { get; }
}

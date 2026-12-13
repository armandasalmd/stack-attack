using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace StackAttack.Core.Configuration;

public static class ServiceOptionsExtensions
{
    /// <summary>
    /// Reads <typeparamref name="T"/> from the configuration keys that start with its
    /// <see cref="ServiceOptions.EnvironmentPrefix"/>, validates it and returns it.
    /// </summary>
    /// <remarks>
    /// An empty value counts as unset, so the property keeps its default. This lets compose files
    /// and <c>.env</c> files leave a variable blank.
    /// </remarks>
    /// <exception cref="OptionsValidationException">A DataAnnotations rule on <typeparamref name="T"/> failed.</exception>
    public static T LoadServiceOptions<T>(this IConfiguration configuration)
        where T : ServiceOptions, new()
    {
        var options = new T();
        var prefix = options.EnvironmentPrefix;

        // Copy GAME_ADDR=":8080" into a small configuration as ADDR=":8080", then let the standard
        // binder fill the properties (matched through [ConfigurationKeyName]).
        var values = configuration.AsEnumerable()
            .Where(kv => kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(kv.Value))
            .Select(kv => KeyValuePair.Create(kv.Key[prefix.Length..], kv.Value));
        new ConfigurationBuilder().AddInMemoryCollection(values).Build().Bind(options);

        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(options, new ValidationContext(options), errors, validateAllProperties: true))
        {
            throw new OptionsValidationException(
                typeof(T).Name,
                typeof(T),
                errors.Select(e => $"{string.Join(", ", e.MemberNames.Select(m => VariableName<T>(prefix, m)))}: {e.ErrorMessage}"));
        }

        return options;
    }

    // Error messages name the environment variable (GAME_ADDR), not the C# property (Addr).
    private static string VariableName<T>(string prefix, string propertyName)
    {
        var key = typeof(T).GetProperty(propertyName)?
            .GetCustomAttributes(typeof(ConfigurationKeyNameAttribute), inherit: true)
            .OfType<ConfigurationKeyNameAttribute>()
            .FirstOrDefault()?.Name;
        return prefix + (key ?? propertyName);
    }

    /// <summary>
    /// Loads and validates <typeparamref name="T"/> (see <see cref="LoadServiceOptions{T}"/>), registers it as
    /// <see cref="IOptions{TOptions}"/> and returns it, for settings needed while the host is still being built.
    /// </summary>
    public static T AddServiceOptions<T>(this IServiceCollection services, IConfiguration configuration)
        where T : ServiceOptions, new()
    {
        var options = configuration.LoadServiceOptions<T>();
        services.AddSingleton(Options.Create(options));
        return options;
    }
}

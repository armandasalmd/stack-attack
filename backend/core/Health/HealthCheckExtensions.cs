using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace StackAttack.Core.Health;

/// <summary>
/// <c>/healthz</c> for every service, built on ASP.NET Core's health checks. Health is operations,
/// not a contract: the endpoint answers plain text (<c>200 Healthy</c> or <c>503 Unhealthy</c>) and
/// stays out of the OpenAPI documents.
/// </summary>
public static class HealthCheckExtensions
{
    public const string Path = "/healthz";

    /// <summary>
    /// Registers the health check service. Chain checks onto the returned builder as a service gains
    /// dependencies, e.g. <c>.AddRedis(...)</c> (Stage 2) or <c>.AddNpgSql(...)</c> (Stage 3).
    /// With no checks registered, the service reports Healthy whenever it can answer.
    /// </summary>
    public static IHealthChecksBuilder AddServiceHealthChecks(this IServiceCollection services) =>
        services.AddHealthChecks();

    /// <summary>Maps <c>GET /healthz</c>, used by compose health checks and the web app's status line.</summary>
    public static IEndpointConventionBuilder MapServiceHealthChecks(this IEndpointRouteBuilder endpoints) =>
        // Health check endpoints carry no API metadata, but say it explicitly so the endpoint can never
        // appear in the generated OpenAPI documents.
        endpoints.MapHealthChecks(Path).ExcludeFromDescription();
}

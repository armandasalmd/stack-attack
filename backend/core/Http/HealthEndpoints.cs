using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace StackAttack.Core.Http;

public static class HealthEndpoints
{
    /// <summary>
    /// Maps <c>GET /healthz</c>, answering <c>{"status":"ok","service":"&lt;name&gt;"}</c>.
    /// Used by compose health checks and the web app's status line.
    /// </summary>
    public static RouteHandlerBuilder MapHealthz(this IEndpointRouteBuilder endpoints, string serviceName) =>
        endpoints.MapGet("/healthz", () => Results.Ok(new { status = "ok", service = serviceName }));
}

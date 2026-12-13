using Microsoft.AspNetCore.Builder;

namespace StackAttack.Core.Http;

public static class CorsExtensions
{
    /// <summary>
    /// Adds <c>Access-Control-Allow-Origin: &lt;origin&gt;</c> to every response, so a web app on
    /// another origin can call the service from the browser.
    /// </summary>
    /// <remarks>
    /// Deliberately simpler than ASP.NET Core's CORS middleware: one allowed origin (or <c>*</c>),
    /// sent on every response. Switch to <c>AddCors</c>/<c>UseCors</c> once a service needs
    /// credentials, several origins or preflight handling.
    /// </remarks>
    public static IApplicationBuilder UseAllowedOrigin(this IApplicationBuilder app, string origin) =>
        app.Use(async (context, next) =>
        {
            context.Response.Headers.AccessControlAllowOrigin = origin;
            await next();
        });
}

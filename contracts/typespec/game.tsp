import "@typespec/http";
import "@typespec/openapi";
import "@typespec/openapi3";
import "./common.tsp";

using TypeSpec.Http;
using TypeSpec.OpenAPI;

/** HTTP API of the Go game service. WebSocket messages live in realtime.tsp. */
@service(#{ title: "Stack Attack Game API" })
@info(#{ version: "0.1.0" })
@server("http://localhost:8080", "Local")
namespace Game;

@route("/healthz")
interface Health {
  /** Liveness probe. */
  @get @operationId("getGameHealth") check(): Common.Health;
}

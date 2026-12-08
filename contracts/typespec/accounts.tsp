import "@typespec/http";
import "@typespec/openapi";
import "@typespec/openapi3";
import "./common.tsp";

using TypeSpec.Http;
using TypeSpec.OpenAPI;

/** HTTP API of the .NET accounts service (profiles and friends come in Stage 3). */
@service(#{ title: "Stack Attack Accounts API" })
@info(#{ version: "0.1.0" })
@server("http://localhost:8081", "Local")
namespace Accounts;

@route("/healthz")
interface Health {
  /** Liveness probe. */
  @get @operationId("getAccountsHealth") check(): Common.Health;
}

// Package docs serves the TypeSpec-generated OpenAPI file and a Scalar page for it.
package docs

import (
	_ "embed"
	"net/http"
)

// openapi.yaml is copied here from contracts/openapi by `task gen` (the Docker build
// context is this folder, so it cannot embed a file from outside the module).
//
//go:embed openapi.yaml
var spec []byte

// Scalar's standalone script is loaded from a CDN, so the service needs no extra Go dependency.
const page = `<!doctype html>
<html>
  <head>
    <meta charset="utf-8" />
    <title>Stack Attack Game API</title>
    <meta name="viewport" content="width=device-width, initial-scale=1" />
  </head>
  <body>
    <script id="api-reference" data-url="/openapi.yaml"></script>
    <script src="https://cdn.jsdelivr.net/npm/@scalar/api-reference"></script>
  </body>
</html>
`

// Register adds GET /docs (Scalar UI) and GET /openapi.yaml (the raw spec) to mux.
func Register(mux *http.ServeMux) {
	mux.HandleFunc("GET /openapi.yaml", func(w http.ResponseWriter, _ *http.Request) {
		w.Header().Set("Content-Type", "application/yaml")
		_, _ = w.Write(spec)
	})
	mux.HandleFunc("GET /docs", func(w http.ResponseWriter, _ *http.Request) {
		w.Header().Set("Content-Type", "text/html; charset=utf-8")
		_, _ = w.Write([]byte(page))
	})
}

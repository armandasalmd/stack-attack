// Package server wires the HTTP routes of the game service.
package server

import (
	"encoding/json"
	"net/http"

	"github.com/armandasalmd/stack-attack/services/game/internal/api"
	"github.com/armandasalmd/stack-attack/services/game/internal/docs"
)

// handler implements the generated api.ServerInterface, so adding an operation to
// the TypeSpec contract fails to compile here until it is implemented.
type handler struct{}

var _ api.ServerInterface = handler{}

// New returns the HTTP handler for the game service.
// allowedOrigin is sent as the CORS header so the web app can call /healthz.
func New(allowedOrigin string) http.Handler {
	mux := http.NewServeMux()
	api.HandlerFromMux(handler{}, mux) // registers "GET /healthz"
	docs.Register(mux)
	return cors(allowedOrigin, mux)
}

func (handler) GetGameHealth(w http.ResponseWriter, _ *http.Request) {
	w.Header().Set("Content-Type", "application/json")
	_ = json.NewEncoder(w).Encode(api.Health{Status: api.Ok, Service: "game"})
}

func cors(origin string, next http.Handler) http.Handler {
	return http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		w.Header().Set("Access-Control-Allow-Origin", origin)
		next.ServeHTTP(w, r)
	})
}

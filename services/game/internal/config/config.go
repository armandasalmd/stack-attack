// Package config reads service settings from environment variables.
package config

import "os"

// Config holds everything the game service needs at startup.
type Config struct {
	// Addr is the TCP address the HTTP server listens on, e.g. ":8080".
	Addr string
	// AllowedOrigin is the browser origin allowed to call the API (CORS).
	AllowedOrigin string
}

// Load builds a Config from the environment, falling back to local defaults.
func Load() Config {
	return Config{
		Addr:          getenv("GAME_ADDR", ":8080"),
		AllowedOrigin: getenv("GAME_ALLOWED_ORIGIN", "*"),
	}
}

func getenv(key, fallback string) string {
	if v := os.Getenv(key); v != "" {
		return v
	}
	return fallback
}

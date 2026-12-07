package config

import "testing"

func TestLoadDefaults(t *testing.T) {
	t.Setenv("GAME_ADDR", "")
	if got := Load().Addr; got != ":8080" {
		t.Fatalf("default addr = %q, want :8080", got)
	}
}

func TestLoadFromEnv(t *testing.T) {
	t.Setenv("GAME_ADDR", ":9999")
	if got := Load().Addr; got != ":9999" {
		t.Fatalf("addr = %q, want :9999", got)
	}
}

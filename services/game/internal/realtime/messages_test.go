package realtime

import (
	"encoding/json"
	"testing"
)

// Proves the generated structs decode the wire format and enforce the `type` discriminator.
func TestServerHelloRoundTrip(t *testing.T) {
	var m ServerHello
	if err := json.Unmarshal([]byte(`{"type":"hello","protocolVersion":1}`), &m); err != nil {
		t.Fatal(err)
	}
	if m.ProtocolVersion != 1 {
		t.Fatalf("protocolVersion = %d, want 1", m.ProtocolVersion)
	}
	if err := json.Unmarshal([]byte(`{"type":"ping","protocolVersion":1}`), &m); err == nil {
		t.Fatal("wrong type discriminator should fail to decode")
	}
}

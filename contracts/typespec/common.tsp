namespace Common;

/** Response of `GET /healthz` on every service. */
@friendlyName("Health")
model Health {
  /** Always `ok` while the service is up. */
  status: "ok";

  /** Name of the service that answered, e.g. `game`. */
  service: string;
}

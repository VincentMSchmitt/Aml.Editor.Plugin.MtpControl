# 4. Register the session watch while armed

## Status

Accepted (2026-12-14)

## Context

MTP 2.0 has an optional data assembly `OPCUASessionMonitoring` (Part 5-1 §8.9.1). Through it a client asks the PEA to watch an OPC UA session with a timeout; when a watched session times out or disconnects, the PEA reacts as its vendor decided (the spec's example is Hold on every running service). It lists every session behind one shared selector, `IndexExt`, and `MonEn` switches watching on or off for the whole server. MTP 1.1 has nothing like it, and no real PEA reachable today has it.

MTP Control is an operator and commissioning tool for one PEA. It only commands the PEA while armed; otherwise it is in the Monitor posture. Arming drops on disconnect and on connection loss, but the PEA never learns of that: an armed plugin that crashes leaves running services running with no one watching. Published practice puts a watchdog with the station that controls the process (OPC 40083 §14.7), and a maintenance interface must not be able to disturb the process (IEC 61511-1 §11.7).

Options weighed and rejected:

- **Leave the object alone or only read it.** Never disturbs a POL, but an armed plugin that crashes goes unnoticed by the PEA.
- **Read every session for display.** Means stepping the shared selector under a POL that may be stepping it too, for no gain to the operator.
- **Register whenever connected.** A monitoring laptop that drops Wi-Fi would make the PEA react, for example Hold the plant.

## Decision

We will register the plugin's own session with the PEA's session watch while, and only while, the plugin is armed:

- Arming on a PEA with the object is one confirmation like a Configuration write that names the timeout and the PEA's possible reaction. It writes `MonEn` on if it is off, selects the plugin's own session, writes `SessionTimeout` and `SessionMonOn`, and is complete only when the PEA shows the session watched (Confirmed). If that fails, arming fails.
- Disarming, a deliberate disconnect, loading another PEA and closing the editor write `SessionMonOff` and wait for it before closing the session, so leaving on purpose never looks like a crash.
- The plugin never writes `MonEn` off.
- The plugin finds its own session by an OPC UA session name made unique per connect.
- The watch mechanics (selecting the session, pulses, confirmation, watching `MonErr`) live in the base `Engineerium.Mtp`; when to register lives in MTP Control's `SafetyPosture`.

## Consequences

- An armed plugin that crashes or loses its network now makes the PEA react; that is the intended safety net, and on a vendor's PEA it may mean Hold.
- In the Monitor posture the plugin is invisible to the session watch; only arming has this effect.
- Arming gets a confirmation dialog on PEAs with the object, and can fail when the PEA does not confirm the watch.
- The OPC UA session name changes from a fixed name to a unique one per connect.
- PEAs without the object (all MTP 1.1 PEAs) arm as before.
- The behaviour can be tested only against the simulated PEA, which must act out the object.
- MTP POL can reuse the base's session watch with its own rule for when to register.

# 13. OPC UA stack 2.0 with ManagedSession, pinned exactly, and every project on net10.0

## Status

Accepted (2026-12-15)

## Context

MTP Control 1.1.0 uses OPC Foundation UA-.NETStandard 1.5.377.21 and targets `net8.0`, for no recorded reason. NuGet marks every 1.5 version before 1.5.378.182 as "Legacy" (deprecated 2026-10-07); the 1.x line (1.5.378.196) still gets security and critical fixes, and 2.0 is the maintained major line (2.0.4, 2026-12-14). 1.5.378 already deprecates the synchronous client API, and 2.0 removes it. The server's `CustomNodeManager2` is obsolete since 2.0.3, and 2.1 removes it.

The OPC UA adapter in `Engineerium.Mtp.OpcUa` and the simulated PEA are new code. Today's reconnect is `SessionReconnectHandler`, wired by hand: no backoff, subscriptions recreated, never transferred, and the old session left undisposed. OPC UA Part 4 §6.7 sets the order a client recovers in: reactivate the session, republish, and only if that fails a new session with transferred subscriptions; new subscriptions only as the last resort.

2.0's `ManagedSession` follows that order with a connection state machine and a reconnect policy (by default 1 s, doubling to 30 s, jitter, no retry limit), and its V2 subscription engine splits monitored items over server-side subscriptions by the server's limits. 2.0 targets `net10.0`, `net11.0` and `net48` only (since 2.0.3), and brings about 15 `Microsoft.Extensions` 11.x packages. The AML Editor 6.4.3.8 runs on .NET 10, loads each plugin into its own load context where the plugin's own copy wins, and ships only `Microsoft.Extensions.Configuration*` 10.0.3 itself. Patch releases have broken things: 2.0.3 broke sessions with some PLCs, and 2.0.4 fixed it.

Options weighed and rejected:

- **Staying on 1.5.x (1.5.378.196).** Least change now, but the reconnect and the splitting are built by hand, the simulated PEA is written on an API that 2.1 removes, and the migration comes later anyway, with twice the code.
- **2.0 with a version range, taking patches as they come.** A patch has broken PLC connections before.
- **Recreating subscriptions only, never transferring.** It is the stack's default, but it skips a step of the spec's order and loses what the server queued.

## Decision

We will build the base's adapter, the simulated PEA and MTP Control on UA-.NETStandard 2.0.x, pinned to one exact version (2.0.4 when decided), using `ManagedSession` and the V2 subscription API, with every project on `net10.0` (`net10.0-windows` for the plugin), because 2.0 is the maintained line, its session follows the spec's reconnect order, and the new code is then written once.

Reconnect follows OPC UA Part 4 §6.7: reactivate the session, then a new session with transferred subscriptions (`TransferSubscriptionsOnRecreate` on, falling back by itself where the server cannot), then recreated subscriptions, always-live items first. The reconnect policy keeps the stack's defaults; its values sit in the adapter's connection options and run on real time.

## Consequences

- The adapter loses its hand-written reconnect, retry and splitting code; the port's connection states map from `ManagedSession`'s.
- The plugin package carries the `Microsoft.Extensions` 11.x assemblies in its own load context. The first build step proves that the plugin loads and connects in the real editor (the Windows Sandbox UI test), before anything else is built on it.
- A stack update is a deliberate change: bump the pin, then run the tests against the simulated PEA and the `live-check` against the TIA and MTPPy2 PEAs.
- The installed plugin's folder becomes `lib\net10.0-windows7.0\`; the UI test install step and the Release package check follow.
- 2.0 needs an `ITelemetryContext`; classified log values need `EnableOpcUaRedaction()` to show.
- The simulated PEA uses 2.0's async node-manager API, not `CustomNodeManager2`.

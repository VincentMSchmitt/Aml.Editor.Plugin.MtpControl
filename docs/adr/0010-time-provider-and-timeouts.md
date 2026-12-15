# 10. The cores take a TimeProvider, the timeouts are one options record

## Status

Accepted (2026-12-15)

## Context

Today nothing in MTP Control's Core waits for the PEA, and there is no clock abstraction: certificate validity and the temp-folder sweep call `DateTime.Now` and `DateTime.UtcNow`, and the retry delays sit in the OPC UA class. 2.0.0 adds rules that depend on time: a write is Not confirmed after the confirmation timeout (10 s by default), the session watch times out after 15 s, retries back off, alarm times fall back to the local clock, and every log line carries a time.

The base's core is tested against a fake port, its adapter against the simulated PEA. The simulated PEA runs in real time with short timeouts, because the OPC UA keep-alives and publishing run in real time and a fake clock mixed with them would make tests flaky (ADR-0005).

Options weighed and rejected:

- **Real time everywhere, with short timeouts.** Simple, but every timeout test waits, and a busy vDOS can make them flaky.
- **`Microsoft.Extensions.Options` for the timeouts.** It is built around a dependency injection container, which neither the base nor the plugin uses.

## Decision

We will pass .NET's `TimeProvider` into the base's core and into MTP Control's Core, with `TimeProvider.System` as the default, and use it for every timeout, delay and timestamp there.

The timeouts are one plain options record, for example `MtpTimeouts` with `WriteConfirmation`, `SessionWatch` and the retry values, handed in through constructors with their defaults (the way Polly does it).

Tests of the cores against the fake port use `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`). Tests against the simulated PEA keep `TimeProvider.System` with short timeouts.

## Consequences

- "Not confirmed after 10 s" and the session-watch timeout are tested in milliseconds, the same way every run.
- A plain `Task.Delay`, `DateTime.Now` or a timeout without the provider in the cores is a defect: the test would wait for real or the time would not move.
- The settings window's timeouts map onto the options record; the plugin passes it in at the composition root.
- The OPC UA stack's own timers (keep-alive, reconnect handler) stay on real time inside the adapter.

# 5. Test against a simulated PEA that ships beside the base

## Status

Accepted (2026-12-14)

## Context

MTP Control 2.0.0 must support every runtime feature of MTP 1.1 and 2.0 on the operator channel. Several of them (Managed alarms, the session watch, lock views, PID and analog equipment) exist on no PEA the project can reach, and the real PEAs that exist (the Engineerium PEAs, the TIA Bohrmodul, the CODESYS laser) are the author's own working PEAs, not permanent test targets. None of them starts unattended on the Windows build machine.

Today `FakePeaConnection` replaces the whole `IPeaConnection` and acts out nothing, so nothing below that seam (session, subscriptions, node resolution, security, reconnect) has automated tests; the repository calls this its largest single risk. What remains is a 554-line manual checklist, which in practice is not run. The new write gate ("Confirmed" only on the PEA's feedback), Base and Managed alarms and the session watch can only be tested against a PEA that answers.

The shared base `Engineerium.Mtp` and its adapter `Engineerium.Mtp.OpcUa` take the OPC UA connection; the adapter is to be tested against a real OPC UA server. MTP POL will later use the base with the External channel. No plugin may carry an OPC UA server in its runtime files.

Options weighed and rejected:

- **Simulated PEA inside MTP Control's tests.** POL would have to copy it, and the base's own adapter tests would depend on a plugin.
- **Address space generated from an MTP fixture.** Faithful to real files, but each test's PEA would be implicit; the author chose explicit descriptions per test.
- **Plain variables that tests set.** Like today's fake over real OPC UA; the write gate, alarms and the session watch would still be acted out by hand in every test.
- **Reusing the base's service state machine for the PEA side.** A wrong table entry would then be wrong on both sides and pass.
- **Real PEAs as live targets.** They are not permanent, none starts by script, and the build machine has no Docker.
- **A demo PEA delivered inside the plugin.** It would put the OPC UA server package into the plugin's runtime files.
- **NUnit**, for its upstream server fixture: rewriting 351 xUnit tests to save one small fixture.

## Decision

We will test MTP Control and the base against a simulated PEA, because it is the only PEA every runtime feature and every fault can be shown on, on every run.

- A test-only assembly `Engineerium.Mtp.SimulatedPea` beside the base, on `OPCFoundation.NetStandard.Opc.Ua.Server`, shipped the way the base is and never part of a plugin's runtime files.
- Each test describes its PEA once in C#; that description builds both the server's nodes and the data assembly set the plugin connects with. The description chooses node-ID shapes, so vendor quirks are tests of their own.
- The simulated PEA behaves as the spec says by default (state machine, `CommandEn`, mode rules, parameter apply, equipment feedback, alarms, session watch), written from the spec and independent of the base's operator-side logic. Tests inject faults through hooks, connection faults through a TCP relay.
- Tests run in real time with short, configurable durations and timeouts, on xUnit v3, with the server bound to `127.0.0.1`.
- The same simulated PEA runs as a stand-alone program, `Engineerium.Mtp.SimulatedPea.Host`, serving named scenarios and writing their MTP files, steered by line commands, so an agent can prove a change in the real AML Editor.
- "Done" means tested against the simulated PEA and shown against the stand-alone program. Real PEAs are no part of it, and there are no manual tests.

## Consequences

- Everything below `IPeaConnection` gets automated tests: session, subscriptions, node resolution, the security matrix, reconnect and restart.
- Behaviour that only the simulated PEA acts out is checked against the author's reading of the spec alone. A vendor quirk that no description copies goes unnoticed until a real PEA is connected by chance.
- The simulated PEA's own logic (state machine, apply, `AlarmMgmt`, session watch) is a sizeable piece of code to write and maintain, with its own tests.
- A test-only MTP writer is needed for the stand-alone program, and with it a round trip per catalogue class replaces hand-made fixture files.
- The test projects move to xUnit v3 and become executables; `LiveServerFactAttribute` and `docs/manual-test.md` go.
- MTP POL can extend the simulated PEA to the External channel instead of building its own.
- Start time, the Windows Firewall and the certificate for `127.0.0.1` still have to be measured on the build machine, first thing when it is built.

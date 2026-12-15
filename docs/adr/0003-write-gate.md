# 3. One write gate in two layers: spec gate in the base, posture gate in the plugin

## Status

Accepted (2026-12-14)

## Context

MTP Control 2.0.0 issues every write and command the operator channel allows: service commands and modes, parameters with apply, valves, drives, PID controllers, limits, flutter settings, alarm commands, session monitoring, the identity label, `OSLevel`. Each write is protected by four conditions from the spec (access right, channel, `OSLevel`, state and enable bits) and by the plugin's own posture (arming, confirmation).

The PEA does not enforce `OSLevel`: when it is above 0 the PEA does not evaluate which operator level is writing (MTP 2.0 Part 3 §8.3.1, VDI/VDE/NAMUR 2658 Blatt 3 §7.3). Checking it is the client's job. The MTP specs require no confirmations and know no users. ISA-101 / IEC 63303 asks that no command fire from one accidental input and that confirmations stay rare; ISA-18.2 / IEC 62682 and DCS practice treat tuning, alarm settings, shelving and removing alarms from service as needing authorization and a record.

Today the gate is worked out three times: in `PeaController` (`CanIssueCommand`, `CanWriteProcedure`, `CanWriteMode`), in `StateMachineProjection`, and in `ServiceDetailViewModel` for the tooltips, the only place that checks the channel. The set of disruptive commands is defined twice, and the confirmation is a `MessageBox` called from a view model, with Yes as the default button.

The shared base `Engineerium.Mtp` holds the write path and write sessions by channel; arming and the safety posture stay in each plugin (ADR-0002).

Options weighed and rejected:

- **Everything in the plugin.** MTP POL and MTP Verification would copy the spec's gates.
- **Everything in the base, arming included.** Arming and confirmation are a plugin's choice of posture; a POL needs a different one.
- **Ignoring `OSLevel`.** Simple, but it breaks the spec's one hand-over rule and lets the plugin fight a POL or a local panel.
- **Confirming every write.** It trains the operator to click through.

## Decision

We will gate every write in two layers, each defined once, and let the user interface only read the result:

- **Spec gate, in the base's write path.** From the catalogue it checks the access right, the write session's channel, `OSLevel` against the session's own operator station level (data assemblies without `OSLevel` skip this), and the state and enable conditions the spec states, and nothing the spec does not state. It answers with a **write verdict**: allowed, or refused with a reason code.
- **Posture gate, in MTP Control's Core**, as the method `Verdict(request)` of the module `SafetyPosture` (ADR-0008). It checks arming and the write's class: **Operate write** (arming only), **Disruptive command** (arming and a confirmation), **Configuration write** (arming and a confirmation showing old and new value). It asks for confirmation through an interface the WPF layer implements (`IOperatorPrompts`). `SafetyPosture.WriteAsync(request)` is the plugin's only way to write: it checks the posture, asks for the confirmation the class needs, calls the base's write session and writes the outcome to the action log. View models never see the write session.
- **One confirmation rule** for applies and commands: a write is Confirmed only when the PEA's own feedback shows the result (`VOut = VReq`, the service state, the equipment feedback, the alarm state), never when a command bit returns to 0. After one shared timeout it is Not confirmed, as a connection finding with a reason code. The base's write session tracks this, because which feedback counts for which write is MTP knowledge that MTP POL needs as well: it returns an outcome, Confirmed, Not confirmed (with the PEA's value beside the one asked for) or Refused (with a reason code). The timeout is an option (ADR-0010).
- **Every attempted write goes to the action log**, with its outcome.
- **`OSLevel` is written only by an explicit Takeover**, a Configuration write over the whole PEA, never implicitly and never handed back by itself.

## Consequences

- Buttons, tooltips, the state machine projection and faceplates all read one verdict, so they can no longer disagree; the channel check applies everywhere.
- The base's write path returns a verdict before it writes. MTP POL can reuse the spec gate with its own write session and its own posture.
- The plugin needs a setting for its operator station level and one for the confirmation timeout, plus a Takeover action in the panel.
- The confirmation leaves the view models: the WPF layer implements the interface, and the posture gate becomes testable without WPF.
- On Configuration writes, the confirmation and the action log stand in for authorization; the plugin still has no users or roles. If a plant needs real authorization, that is a new decision.
- Shelving has no time limit: the PEA has none and a plugin timer could not keep one. Shelved alarms show the time they were shelved instead.
- The posture gate also reads the base's identity verdict: while a PEA is incompatible or its identity is not checkable, arming is blocked until the operator accepts that PEA for the connection (see **Accepted PEA** in the glossary).
- Arming also registers the plugin's session with the PEA's session watch where the PEA offers one, and leaving switches it off first (ADR-0004).

# 12. Monitor in two tiers at one rate, and switch views by monitoring mode, not by subscription

## Status

Accepted (2026-12-15)

## Context

A PEA can hold hundreds of data assemblies. The TIA Bohrmodul alone has 110 data assemblies and 1,990 OPC UA variables; MTP Control 1.1.0 subscribes to 14 of them, in one subscription at 500 ms publishing, 250 ms sampling and queue size 1, and refreshes the whole panel through a blocking `Dispatcher.Invoke` on every value. 2.0.0 shows every runtime feature, so far more variables are live.

The PEA's server is the scarce side, and it is shared with the POL and every other client. Siemens recommends at most 1,000 to 2,000 monitored items for a whole S7-1511/1516 on firmware 2.9 (4,000 on 3.x) at 1 s intervals, and offers 20 small subscriptions (up to 1,000 items each) for all clients together ("TIA Portal OPC UA system limits", 109755846). MTP 2.0 asks only for the Micro Embedded Device profile: one subscription with two items. No spec recommends intervals. Disabling a monitored item stops sampling; switching a subscription's publishing off only stops sending (OPC UA Part 4 §5.13.1.3, §5.14).

Base alarms need every trigger at all times, the alarm log needs every state change, and the write gate needs `CommandEn`, `ApplyEn`, `OSLevel` and the channels at all times. Values reach the cores only through the value store and the port, which may carry no OPC UA types (ADR-0002).

Options weighed and rejected:

- **Everything always live.** Simplest, but one small PEA is already above Siemens' recommendation.
- **Only the rows on screen.** The least load, but scrolling shows stale values and bubbles and badges are wrong.
- **One subscription per view, as in GUIverse.** It uses up the PLC's shared subscription slots, and switching a subscription off does not stop sampling. Creating and deleting it on open and close costs two round trips per open.
- **Two rate classes (fast and slow).** With two tiers only about 10 always-live variables change rarely; the second class buys nothing.
- **Dropping the connection when the server refuses items.** A half-monitored PEA is still worth looking at, and monitoring is the default posture.
- **Subscriptions visible in the port.** It would put OPC UA concepts into the base's public interface.

## Decision

We will create every linked variable as a monitored item once at connect, in two tiers named per variable group in the class catalogue:

- **Always-live variables** report for the whole connection: what the write gate, the alarms, the identity check and the session watch's object-wide state need, plus the summary of every row in every tab.
- **On-view variables** are created *Disabled* and switched to *Reporting* through **view leases**: a view takes a lease on its data assemblies, the first lease switches them on and the last release off. The write session takes a lease while a write waits for confirmation; the safety posture takes one on the session watch while armed.

All items use one rate: sampling 250 ms, publishing 500 ms, queue 2, discard oldest. Subscriptions are split by size only, at most 1,000 items each or the server's smaller limit, always-live items first; calls are batched by the server's operation limits. A refused item reads not live, with an Error connection finding, and arming is blocked while an always-live item is missing; a queue overflow is a Warning finding.

The value store applies every notification in order and raises one **change report** per server message, listing the changed data assemblies; the view models merge pending reports into one non-blocking post through `IUiThread`.

The port knows no subscriptions: it binds variables with their tier, switches reporting per data assembly, and delivers one change batch per server message. Subscriptions, intervals and limits stay in the adapter.

We chose this because the server's load then follows what is open, not the size of the PEA; the gate, the alarms and every visible summary stay correct whatever is on screen; and the scarce subscription slots stay free for other clients.

## Consequences

- The class catalogue gains a tier per variable group. A new class has to name it.
- Opening a view costs one batched `SetMonitoringMode` call; the server sends the current values at once.
- Reading an on-view variable whose data assembly is closed gives its last value, marked not live. Code that needs a current value takes a lease first.
- Every sampled change reaches the cores; only the UI merges. The OPC UA thread never waits for WPF.
- Nothing is measured yet. The build must pass a load check: a simulated PEA with 500 data assemblies and low operation limits. Its pass numbers are acceptance criteria of the adapter work in issue MTP-CTL-12. If it fails, the rate or the tiers are reopened with the measured numbers.
- The simulated PEA needs a scenario `load`, a churn mode and, if the stack's server cannot cap items per subscription, a fault hook for it.

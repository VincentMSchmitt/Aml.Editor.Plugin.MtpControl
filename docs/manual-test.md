# Manual test checklist

What cannot be automated, run on Windows against CODESYS Control Win V3 with the Bohrmodul
project loaded. Everything else is covered by `dotnet test`; the live-server tests run with
`MTPCONTROL_TEST_ENDPOINT=opc.tcp://127.0.0.1:4840`.

> **Use the literal `127.0.0.1`, not `localhost`.** If Siemens TIA Portal is installed, it also
> installs the OPC Foundation Local Discovery Server (`opcualds.exe`, service `UALDS`), which
> claims port 4840 on both wildcards — IPv4 `0.0.0.0` *and* IPv6 `[::]`. CODESYS Control Win V3
> binds IPv4 addresses only, and Windows resolves `localhost` to `::1` first, so a client asking
> for `localhost` reaches the discovery server instead of the PLC. Since 1.1.1 the plugin recognises
> it: Connect fails on the first attempt, and the message names the discovery server and suggests
> `127.0.0.1`. Before, it failed after three attempts with `BadSecureChannelClosed`.
> The specific bind wins over the wildcard for that address, so `127.0.0.1` reaches the PLC.

## Local Discovery Server on the PEA's port (1.1.1)

Needs the `UALDS` service running next to CODESYS Control Win V3, and `DrillingModule.mtp` open.

1. Connect to `opc.tcp://localhost:4840`. Expect: it fails at once, without retries, and the error
   names the Local Discovery Server by its application URI and suggests `opc.tcp://127.0.0.1:4840`.
2. Settings → Security → **Discover** with the same endpoint. Expect: the same message, and none of
   the discovery server's policies in the list.
3. Set the endpoint to `opc.tcp://127.0.0.1:4840` and connect. Expect: connected to CODESYS.

## An MTP without services explains itself (1.1.2)

1. Copy `StampingModule.aml` and change the `AspectRef` value of its `SERVICESet` element to an ID that no
   hierarchy has. Open the copy. Expect: the empty panel shows the finding, which cites Blatt 1 §8.3 and
   names the ID, and the text wraps inside the panel.
2. Open the unchanged `StampingModule.aml`. Expect: one service and no finding.

## Reconnect (the open question in the connection spec §5)

1. Connect with security mode `None`, subscribe to a service's `StateCur`, confirm values arrive.
2. Stop the soft-PLC. Expect: state goes `Reconnecting`, and the panel/log says keep-alive failed.
3. Restart the soft-PLC. Expect: state returns to `Connected` and values resume.
4. **Record whether the monitored items survived the reconnect** — i.e. whether
   `VerifyMonitoredItemsAsync` found anything broken. This is the CODESYS-specific answer to whether
   `SessionReconnectHandler` transfers subscriptions, which the design could only leave open.
5. Repeat with the network cable pulled (or the adapter disabled) rather than the server stopped,
   which exercises a drop with no clean TCP close.

## Namespace stability across a restart

6. Note the server's namespace table at connect time (the live test prints it). Measured on
   2026-07-30 against this repo's CODESYS Control Win V3 instance: index 4 is
   `CODESYSSPV3/3S/IecVarAccess` — confirming Bohrmodul's baked-in index 4 is in fact the
   variable-access namespace on the server it was exported from.
7. Restart the soft-PLC and reconnect. Compare. If index 4 moved, Bohrmodul's baked-in index is
   demonstrably unsafe and `ResolvedByBakedIndex` has earned its warning.

## Security matrix

8. For each of `None`, `Sign`, `SignAndEncrypt`: connect anonymously, then with username/password.

   **Known limitation, this environment (2026-07-30):** the CODESYS Control Win V3 instance used to
   develop this phase runs the free symbolic OPC UA server (the "Data Sources OPC UA Provider"
   component), which advertises only `None`/`None` — confirmed by inspecting
   `GatewayPLC/AppDataFiles/CODESYSControlWinV3/CODESYSControl.cfg`, whose `[CmpOPCUAServer]`
   section has no `SecurityPolicy`/`SecurityMode` keys at all. The licensed "CODESYS OPC UA Server"
   package (a separate, project-level device object with security-policy configuration) is not
   installed. `It_connects_with_sign_only`, `It_connects_with_sign_and_encrypt` and
   `Rejecting_the_server_certificate_fails_the_connection` detect this via a live endpoint check and
   skip themselves rather than fail against an endpoint that structurally cannot offer what they
   ask for. To actually exercise Sign/SignAndEncrypt, install the licensed OPC UA Server package and
   re-run these three.
9. On first connect with a signing mode, confirm the trust decider is consulted. Exercise all three
   outcomes: reject (connection fails), accept-once (works, prompts again next session), trust
   permanently (works, never prompts again).
10. Confirm a rejected certificate lands in the rejected store under
    `%APPDATA%\Aml.Editor.Plugin.MtpControl\pki\rejected`.

## Phase 4 — read-only panel

Run against the CODESYS Control Win V3 soft-PLC with the Bohrmodul project loaded (same setup as
phase 3's checks).

1. Load `DrillingModule.aml` in the editor. Confirm the panel lists all five services, disconnected,
   dots grey.
2. Press Connect. Confirm the status line shows "Connected" with the endpoint URL, and every
   service's dot turns a real colour once its first `StateCur` arrives.
3. Trigger a state transition on the soft-PLC / vendor HMI for one service. Confirm the panel's dot
   colour and state text track it within about a second, cross-checked against the vendor HMI.
4. Select a service. Confirm the detail panel's procedure `cur`/`req` and its name match the vendor
   HMI; switch procedures on the HMI and confirm the panel follows.
5. Change operation mode (Off/Operator/Automatic) and source mode (Int/Ext) on the HMI. Confirm the
   panel's mode lines update, with the active one in parentheses.
6. **Verify the `StateChannel`/`SrcChannel` mapping** (`ChannelInfo`, provisional 0=Operator,
   1=Automatic — not yet cross-checked against a live PEA, see `ChannelInfo`'s doc comment):
   compare the panel's `channel:`/`src:` lines against who the vendor HMI says currently holds
   write access. If it disagrees, correct `ChannelInfo.From` and its tests, and delete this caveat.
7. Multi-service check: with Bohrmodul's five services live, confirm they update independently —
   triggering one service's transition does not change another's dot.
8. Cable-pull: disconnect the network cable between the editor host and the soft-PLC. Confirm the
   affected services' dots go grey within `PeaController.StalenessWindow` (5 seconds) of the last
   update, and recover once the cable is reconnected.
9. Multi-endpoint case: load an MTP declaring more than one `OPCUAServer` and confirm the endpoint
   combo box appears with both declared servers, Connect stays disabled until one is picked, then
   connects to the one selected. The vendor fixture this used to be checked against
   (`MP_SeparatorType.aml`) was deleted along with the rest of the non-releasable vendor set — see
   `docs/known-gaps.md` — so this step needs a fixture prepared ad hoc until a releasable
   multi-endpoint fixture exists.
10. Point the panel's declared endpoint at a signing-mode-only OPC UA endpoint and confirm
    `CertificateTrustPromptWindow` appears rather than a crash — proving `AsyncRelayCommand`'s
    `onError` correctly catches `CertificateRejectedException` on Reject rather than taking down the
    editor. The prompt's own behavior (subject/issuer/thumbprint display, all three decisions, the
    close-via-X path) is covered in detail by the "Phase 6 — security UI" section below, so this
    item now only re-confirms the crash-safety property — and, like that section, it currently
    cannot be exercised through the shipped panel at all: see that section's "Known limitation"
    caveat, since `PeaController` has no UI path to a signing security mode yet.

## Phase 5 — commands, arming, gating

Run against the CODESYS Control Win V3 soft-PLC with the Bohrmodul project loaded (same setup as
phases 3-4's checks).

1. Select a service, then watch it stay selected while values keep updating live for at least 10
   seconds. This is the one check that would have caught the read-only-panel-era selection bug
   this phase fixed — it's worth doing even briefly before the rest of this list.
2. With a connection live, press Control. Confirm the "⚠ CONTROL ARMED" banner appears and every
   command button's tooltip reason changes accordingly. Press Monitor — banner disappears, buttons
   disable again.
3. Auto-disarm: arm, then Disconnect. Confirm the banner is gone and, on reconnecting, the panel
   starts back in Monitor. Arm again, then pull the network cable — confirm the banner disappears
   as soon as the connection reports Reconnecting/Faulted, not only after the staleness window
   elapses. Arm again, then load a different document (`StampingModule.aml`) — confirm the banner
   is gone immediately.
4. Arm, select a service in Operator mode. Confirm each of the 10 command buttons' enabled/disabled
   state matches what the vendor HMI shows for that command right now (cross-check `CommandEn`).
5. Issue Start (or whichever command `CommandEn` currently permits) and confirm it takes effect on
   the vendor HMI, then confirm the panel's own state text updates once the PEA reports it back —
   no error dialog, no interrupt.
6. Issue Stop, Abort or Hold and confirm the Yes/No confirmation dialog appears, names the service
   and its current state; No does nothing, Yes proceeds. Issue Reset (or any command outside that
   set) and confirm no dialog appears.
7. Switch the service to Automatic mode via the toolkit/HMI. Confirm the command buttons grey out
   with the "PEA is in Automatic mode" tooltip, but the Off/Oper/Auto mode toggles stay enabled —
   this is the check for design spec §2.2's correction: use the panel itself to switch back to
   Operator, confirming a mode write actually succeeds while not already in Operator mode.
8. Procedure dropdown: pick a different procedure than the currently active one; confirm it's
   requested (watch `ProcedureReq` change on the HMI) without a confirmation dialog.
9. Source mode: toggle Int/Ext from the panel and confirm the HMI's active source and
   `SrcChannel` reading track the change.
10. Cable-pull while armed: confirm command/procedure/mode controls disable within
    `PeaController.StalenessWindow` (5 seconds), not just the status dot greying — and confirm the
    banner is gone too (covered by step 3, but worth re-checking here with controls mid-interaction).

## Phase 6 — security UI

Run against the CODESYS Control Win V3 soft-PLC with the Bohrmodul project loaded (same setup as
phases 3-5's checks).

1. Connect to a server whose certificate is not yet in the trusted-peer store. Confirm
   `CertificateTrustPromptWindow` appears, themed to match the editor, showing the correct
   Subject/Issuer/Thumbprint and validity range.
2. Reject: confirm the connection fails and the certificate lands in
   `%APPDATA%\Aml.Editor.Plugin.MtpControl\pki\rejected`.
3. Accept Once: confirm the connection succeeds, but a fresh connection attempt prompts again —
   nothing was written to the trusted store.
4. Trust Permanently: confirm the connection succeeds and a fresh connection attempt does **not**
   prompt again.
5. Close the prompt via the title-bar X (or Alt+F4) instead of a button. Confirm this behaves as
   Reject, not as an unhandled hang or a silent accept.
6. Open Certificate Manager from the new toolbar button. Confirm the Trusted list shows the
   certificate trusted in step 4, and the Rejected list shows the one rejected in step 2.
7. In Certificate Manager, click Delete on the trusted certificate from step 4, then reconnect.
   Confirm the prompt appears again (it is no longer trusted) and the Trusted list is now empty.
8. In Certificate Manager, click Trust on the rejected certificate from step 2, then reconnect.
   Confirm no prompt appears (it is now trusted) and the Rejected list is now empty.
9. With Certificate Manager left open non-modally, retry a connection from the panel and confirm
   the panel's own Connect/Disconnect controls remain usable while the manager window is open.

## Phase 7 — settings window

Run against the CODESYS Control Win V3 soft-PLC with the Bohrmodul project loaded (same setup as
phases 3-6's checks).

1. Load a document, open Settings from the toolbar. Confirm all 7 tabs are present and every field
   shows the current `settings.json` value (or, for Connection, the MTP's declared endpoint).
2. Edit a Behaviour-tab checkbox and Save. Confirm it applies without any reconnect prompt, and
   confirm it persisted by reopening Settings.
3. While disconnected, edit the Security tab's mode/policy and Save. Confirm no prompt appears
   (nothing to reconnect) and the change persisted.
4. Connect, then open Settings and change the Security mode. Save. Confirm the Reconnect now /
   Apply on next connect prompt appears. Choose **Apply on next connect**: confirm the current
   session stays connected unaffected, then Disconnect and Connect again and confirm the new mode
   took effect (cross-check against the vendor HMI or a packet capture if available).
5. Repeat step 4, choosing **Reconnect now**: confirm the panel disconnects and the next manual
   Connect click uses the new settings.
6. Cancel: make an edit on any tab, click Cancel, reopen Settings and confirm the edit did not
   persist.
7. **This phase's centerpiece check:** set Security mode to Sign or SignAndEncrypt with a policy
   URI populated via **Discover**, save, and connect to a signing-capable endpoint. Confirm
   `CertificateTrustPromptWindow` (phase 6) actually appears through the shipped panel — this is
   the gap `known-gaps.md` recorded as the plugin's biggest limitation, closed by this phase.
8. Identity tab: configure Username+Password, Save, restart the plugin (reload the AML Editor or
   the document), reopen Settings, and confirm the username reappears with the password field
   populated (round-tripped through Windows Credential Manager) — inspect Control Panel →
   Credential Manager to confirm the entry is keyed by the endpoint's host, not a fixed name.
9. Certificates tab: confirm full parity with phase 6's retired standalone window — Trusted/Rejected
   lists, Promote, Delete. Confirm the own-application-certificate panel shows the real
   subject/thumbprint/validity; click Regenerate, confirm the panel updates to "no certificate yet,"
   then Connect and confirm a new certificate (different thumbprint) is shown afterward.
10. Subscriptions/Retry & reconnect tabs: change the publishing interval and reconnect period, Save
    with Reconnect now, and confirm the panel's live-update cadence and the vendor HMI's own
    keep-alive behavior both reflect the new values.

## Endpoint write-back and repack-on-save (2026-08-16)

Run against the CODESYS Control Win V3 soft-PLC with the Bohrmodul project loaded. Steps 1-3 and 6
require the **real AML Editor**, not the `PlugInDevelopment_V8` sandbox: the sandbox never implements
`INotifyAMLDocumentSaved` and never wires `IEditorCommanding`, so neither the save nor the repack
offer can fire there.

1. "Open MTP file" → `DrillingModule.mtp`. Open Settings ▸ Connection, edit the endpoint, click
   "Write to MTP". Confirm the editor saves **without** a manual Ctrl+S, exactly one repack prompt
   appears, and accepting it rewrites the `.mtp` and leaves a `.bak` beside it. Reopen the `.mtp`
   fresh and confirm the new endpoint is the declared one.
2. Turn on "Repack the .mtp on every save, without asking" (Settings ▸ Behaviour) and repeat step 1.
   Confirm no prompt appears and the `.mtp` is rewritten regardless.
3. Repeat step 1 but cancel the editor's save when it appears. Confirm no repack happens, the
   document stays dirty with the endpoint written, and the settings window shows "The save was
   cancelled — the endpoint was written to the document but not saved."
4. Open a bare `.aml` and then an `.amlx` through the plugin's own picker. Confirm both open in the
   editor, that **no** new file appears under `%TEMP%\aml.editor.plugin.mtpcontrol\`, and that saving
   either one never offers a repack.
5. With `DrillingModule.mtp` open via the plugin, edit something unrelated in the editor's own tree
   and press Ctrl+S. Confirm the repack prompt appears and publishes that edit — the trigger is the
   save, not the endpoint.
6. **Close the editor with unsaved changes to a container-backed document and choose Save.** Confirm
   the repack prompt appears. If it does not, `DocumentSaved` is not raised from the close-time save
   prompt: record that in `docs/known-gaps.md` as a real limitation rather than working around it.
7. **Double-notice regression — run both halves, they fail differently.** The host loads a single
   document *twice* per open (`PublishAutomationMLFileAndObject` → `ChangeAMLFilePath`, then
   `DocumentLoaded`, then `ChangeAMLFilePath` again) and can interleave other callbacks between
   those two loads. **Count the dialogs; do not just dismiss them.**
   - **7a — with no document open:** Ctrl+O an MTP. The notice must appear **exactly once**.
   - **7b — with a document already open:** Ctrl+O a *different* MTP over it. The notice must appear
     **exactly once**. This half is the one that regressed independently: opening over an existing
     document makes the editor raise `DocumentUnLoaded` for the outgoing file mid-swap, and any
     reset of the shown-for-this-path memory keyed on that event re-arms the notice between the
     incoming document's two loads. 7a passing tells you nothing about 7b.

   Then switch to another document and back, and confirm it appears once per loaded document, not
   once per host callback. Turn off "Warn when an MTP is opened outside the plugin" and confirm it
   stops appearing. Note that closing a document and reopening the *same* path deliberately does not
   re-show the notice — that is accepted behaviour, not a regression.
   - **7c — the notice's own "Don't show this notice again" checkbox.** Dismiss the notice once with
     the box **unticked** (and once via Escape / the title-bar X) and confirm it still appears for
     the next document — an advisory left unanswered must keep showing. Then tick it and press OK:
     confirm the notice stops appearing for subsequent documents, **and** that Settings ▸ Behaviour
     now shows "Warn when an MTP is opened outside the plugin" unchecked. The checkbox writes the
     same setting the tab does, so the two must agree. Re-tick it in Settings to restore the notice.
     Known gap, not a regression: if the Settings window is already open when you tick the box,
     pressing its Save afterwards writes the working copy it captured on open and silently reverts
     the choice.
8. With a document already open, deactivate and reactivate the plugin. Confirm the notice appears
   once.
9. **Stale-endpoint regression.** Open MTP A, override its endpoint in Settings and save, then open
   MTP B. Confirm the panel header shows B's declared endpoint and not A's override, and that
   pressing Connect uses B's.

## Open MTP file — preflight, parse validation, and echo guard (2026-08-06 porting)

Requires the real AML Editor, not the `PlugInDevelopment_V8` sandbox — this checklist exists
specifically because the sandbox's callback ordering for a plugin-triggered open is known to differ
from the real editor's (see the `_awaitingOwnEditorEcho` doc comment in `PluginView.xaml.cs`).

1. **The case this porting work exists for:** with the panel already connected to a PEA from a
   previously opened document, click "Open MTP file…" and pick a different, valid `.mtp`. Confirm
   the new document opens in the editor, the panel populates with the new document's services (not
   left showing the old one), and the previous connection is actually torn down — not left silently
   connected in the background pointing at a document the editor no longer shows.
2. Point "Open MTP file…" at a file renamed to `.mtp` that is not actually a ZIP. Confirm a clean
   "Could not open container: File is not a readable ZIP/MTP container." message, no crash, no
   partial state (Validate/panel stay exactly as they were before the attempt).
3. Point it at a `.mtp` ZIP with no `.aml` entry inside. Confirm "Could not open container: No .aml
   entry found inside the container."
4. Point it at a `.mtp` container whose embedded `.aml` is corrupt/unparseable (valid ZIP, invalid
   AML). Confirm a clean "Could not open container: …" message instead of the corrupt file reaching
   the editor.
5. Open Settings > Behaviour tab: confirm there is no longer an "Open extracted .aml in the editor"
   checkbox — it was removed as part of this porting work.

## Not yet testable

The trusted-*issuer* (CA) store still has no UI — the Settings window's Certificates tab covers
only the trusted-peer and rejected stores, per parent spec §4.2/§5, unchanged from phase 6's own
deferral. `.pfx`-based certificate identity also has no password-entry UI (see `known-gaps.md`), so
that path cannot be exercised end-to-end either. Everything else phase 7 built — the Behaviour,
Connection, Security, Identity, Certificates, Subscriptions and Retry & reconnect tabs, and the
username/password round-trip through Windows Credential Manager — is covered above.

## Panel UI redesign (spec 2026-08-07)

Run against the CODESYS Control Win V3 soft-PLC with the Bohrmodul project loaded (same setup as
phases 3-8's checks) — Bohrmodul's five services comfortably clear the "at least two services"
this section's multi-row and single-expand checks need.

1. Confirm each collapsed row shows its dot, name, state text, both mode badges (operation and
   source) and the current procedure — all without expanding it.
2. Click a service to expand it. Click a second service and confirm the first collapses — only one
   detail body exists at a time (single-expand).
3. Click the open service again and confirm it collapses and the list does **not** scroll.
4. Expand a service that already fits in the visible list: nothing scrolls. Expand one that does
   not fit: confirm its row moves flush to the top of the list.
5. **Leave a service expanded and watch it across several poll ticks — the viewport must not
   move.** This is the failure mode the `ExpandRequested`/`ExpandIntoViewBehavior` seam exists to
   prevent: scrolling only fires on the click itself, never as a side effect of a live-data
   refresh.
6. Disconnect while a service is expanded. Confirm the expansion clears rather than stranding a
   detail view bound to a service snapshot that no longer exists.
7. In Monitor mode, confirm every box in the state machine shows a state name and none of the 16
   boxes are clickable.
8. Switch to Control and confirm the boxes reachable from the current state become command words
   (e.g. Start, Stop) at the same box size as the state-name boxes, while the unreachable ones stay
   plain state names — thinner grey outline, normal (non-bold) weight, and a *muted* grey label
   rather than Monitor's full-strength one — with no box dimming or shrinking. Switch back to
   Monitor and confirm the state names return to full strength: Monitor is not a faded Control.
9. Issue one command and watch the active highlight move through the transient state to its
   resting state (e.g. Start moves through Starting and settles on Execute).
10. **Resting-destination markers.** With a service in Execute and the panel in Control,
    confirm the `HELD`, `PAUSED`, `STOPPED` and `ABORTED` boxes carry a *fine* dotted outline —
    visibly different from the coarser dash the transient states use and from the plain outline on
    the unreachable boxes — each tinted to match the command that leads there, not a fixed colour:
    `HELD` and `PAUSED` amber, `STOPPED` and `ABORTED` red. Then find a command the PEA refuses and
    confirm *its* resting box loses the dotted outline — the marker follows what is actually
    clickable, not what is in scope. Nothing automated can catch its absence: Core computes and
    tests `IsRestingDestination` and `DiagramCategory`, but whether the `DataTrigger` in
    `StateMachineView.xaml` ever reads them is only visible on screen.
11. **Transient-state colour now matches the category it's heading into, everywhere, not only in
    this diagram.** Drive a service through `Stopping`/`Stopped` and confirm both the diagram's
    active-state box *and* the collapsed row's dot read red the whole way through (not green while
    `Stopping`, flipping to red only at `Stopped`). Do the same for `Pausing`→`Paused` and
    `Holding`→`Held`: both should read amber throughout, not green until they land. Contrast with
    `Resuming`/`Unholding`, which stay green throughout — they head back to `Execute`, not into a
    pause/hold/stop.
12. **Command-box colour matches its destination's dot, not a fixed hue.** From Idle, confirm
    `START` and its `EXECUTE` resting marker are both green (Execute's dot colour), not the old
    fixed cyan. From Execute, confirm `PAUSE` and `HOLD` are both amber, and `STOP` and `ABORT` are
    both red — all four used to render as one flat orange regardless of destination.
13. Find a service the PEA currently refuses a command on (cross-check `CommandEn`) and confirm
    that command's box is greyed but its word stays readable, with a tooltip explaining why. Then
    put a service into **Automatic** operation mode while the panel is armed and its `CommandEn`
    still permits something: every in-scope box must render as a refused command — word legible,
    not clickable, no dotted resting markers — and its tooltip must read "The PEA is in Automatic
    mode — switch to Operator." Before this was gated, such a box rendered live and clickable, and
    confirming the disruptive-command dialog produced a `CommandNotPermittedException` banner
    instead of a command.
14. With a service in Idle, confirm the Starting box reads "Start"; move it to Execute and confirm
    the same box now reads "Restart" — Start and Restart share one target state.
15. Arm the panel, then let a service go stale (pull the network). Confirm its state machine
    reverts to the Monitor (names-only, nothing clickable) rendering even though the panel is
    still armed — a stale reading must not offer a command the controller will refuse anyway.
16. At the default dock width, confirm the state names in the machine are readable. **If they are
    not, say so** — 7.5px is the arithmetic ceiling for fitting "COMPLETING" in the 50×20 box at
    that width, and the layout would need revisiting.
17. Widen the dock and confirm the whole machine scales up uniformly (it sits in a `Viewbox`).
18. Switch the editor between light and dark theme with the panel open. Confirm dots, mode
    badges, channel chips, the "CONTROL ARMED" bar and the state machine all follow, with no
    stale light-theme colours left behind.
19. **Muted text and subtle outlines on a light host** (§5.4). On the **light** theme specifically,
    confirm all of the following are comfortably readable rather than nearly-white: the four group
    labels (`PROCEDURE`, `OPERATION MODE`, `SOURCE MODE`, `STATE MACHINE`), each row's state text
    and procedure line, both mode badges, the endpoint URL, the service-count footer, and the
    "Read-only. Switch to Control…" notice. Then confirm the expander caret, the mode-segment
    borders and the state-machine's command-less box outlines are visible without being loud. These
    all previously used MahApps greys chosen for a dark host — `Gray5` measures 1.96 and `Gray7`
    1.42 against white — so the light theme is the only place this can fail, and it fails by the
    text disappearing rather than by looking wrong. Check the dark theme too, but the light one is
    the test.
20. **Two-tone pending procedure text.** Change a service's requested procedure so it differs from
    the current one. Confirm the collapsed row's procedure line reads `Current → Requested` with
    only the arrow and the requested name in the pending colour — the current name stays the
    ordinary grey. This is easy to regress into colouring the whole string as one run instead of
    two, and nothing automated guards the XAML side of it (the text split itself is unit-tested in
    Core, but which half gets the pending brush is a `PluginView.xaml` `DataTemplate` detail).
21. **Certificate manager link — known gap.** Drive the connection to Faulted with an untrusted
    server certificate (reject the trust prompt, or point at a server whose cert triggers
    `BadCertificateUntrusted`). Confirm the "Open the Certificate Manager…" link appears below the
    error text and opens Settings with the Certificates tab already selected. Then, if you can
    reproduce a `BadSecurityChecksFailed` failure instead (e.g. a security-policy mismatch that
    fails the handshake before a certificate is even evaluated), confirm the link does **not**
    appear. `ShowCertificateManagerLink` decides this purely by checking whether the flattened
    error message contains the substring "certificate" — `BadCertificateUntrusted`'s message text
    does, `BadSecurityChecksFailed`'s does not, so a real operator hitting that second fault gets
    no way in even though this section otherwise reads as "certificate failures have a fix."
    Recorded here as an accepted gap, not a bug to file — but worth confirming it's still true.
22. **Blocking — channel mapping.** Verify `0 = Operator, 1 = Automatic` against the vendor HMI;
    `ChannelInfo.cs` still records this mapping as provisional and never verified. This redesign
    raised the stakes on getting it wrong: the channel now decides whether the operation/source
    mode segments are enabled at all (`IsOperationModeWritable`/`IsSourceModeWritable`), not just
    which chip label is shown, so an inverted mapping would lock the operator out of modes they
    actually own. If it disagrees, correct `ChannelInfo.From` and its tests, and delete this
    caveat (and phase 4's item 6 above, which is the same open question).

## Header controls: Settings button and Monitor/Control toggle (2026-08-13)

Run against the CODESYS Control Win V3 soft-PLC with the Bohrmodul project loaded (same setup as
phases 3-8's checks).

1. Load `DrillingModule.aml` in the editor. Confirm a **Settings** button appears in the header to the right of the Connect button, with a visible gap between it and Connect (not flush).
2. Click **Settings** before connecting. Confirm the Settings window opens with all tabs and current values displayed.
3. With no document loaded, click the Settings button. Confirm the "Load a document with a declared endpoint..." message box appears instead of opening the settings window.
4. Before connecting (Extracted/disconnected state), confirm the **Monitor** and **Control** segments both render dimmed (55% opacity) with neutral colors — this is the "genuinely unavailable" look, distinct from either segment being merely the active one once connected.
5. Connect to a PEA. Confirm the **Monitor** and **Control** buttons render as one adjoined segmented bar (shared border, no gap), in the same visual language as the SOURCE MODE toggle in an expanded service row.
6. Confirm the currently-active segment (Monitor while connected-and-not-armed) renders at full opacity in its Accent color — not dimmed, even though it's disabled (clicking the active mode is a no-op).
7. Click **Control** to arm. Confirm the Control segment turns the warning/danger color at full opacity (distinct from the blue Accent color used for OPERATION MODE/SOURCE MODE segments, and not dimmed) and the "⚠ Control armed. Commands will reach the PEA." banner appears.
8. Click **Monitor** to disarm. Confirm the Monitor segment turns Accent-blue at full opacity and the danger color clears from the Control segment.
9. If the loaded MTP declares no OPC UA server (`ShowConnectionButton` false), confirm the Connect button is absent but Settings still renders sensibly at the header's right edge, not orphaned or leaving a visible gap.
10. At the default dock width (300px), confirm neither Settings, Connect, nor the endpoint URL text is clipped or overlapping.
11. Repeat steps 5-8 in light theme. Confirm both segments stay legible and their colors render correctly.
12. Repeat steps 5-8 in dark theme. Confirm both segments stay legible and their colors render correctly (per this project's existing theme-toggle test convention).

## Editor toolbar button: Open MTP file (2026-08-13)

Nothing automated covers `IToolBarIntegration` — the host builds the toolbar itself, and the icon
is a pack-URI lookup that only resolves inside the real editor process.

1. Start the AML Editor with the plugin installed and activate MTP Control. Confirm an **Open MTP
   file** button appears in the editor's toolbar, with the open-folder icon rather than the plain
   text fallback (the text fallback means `LoadIcon` returned null — Assets/Open_MTP.png missing
   from the package or the assembly name in the pack URI drifted).
2. Hover it. Confirm the tooltip reads "Open an MTP container or AML file and load it into the editor".
3. Click it. Confirm the same file picker opens as the PlugIns > MTP Control > Open MTP file menu
   entry, and that picking a valid `.mtp`/`.amlx`/`.aml` loads it and populates the panel — i.e.
   both entry points really are the one command, not two divergent copies.
4. Before the plugin is activated (or after terminating it), confirm the toolbar button is disabled
   — it shares `_openMtpFileCommand`'s `IsActive` gate with the menu entry.
5. Confirm the button survives a theme change (editor Options > theme) without losing its icon.

## Show a service in the AML tree (spec 2026-08-15)

`ISupportsSelection` cannot be exercised by the Core suite, and the open-source sandbox host's
`Select` implementation is not the editor's — these steps need the **real AML Editor**. Run against
the CODESYS Control Win V3 soft-PLC with the Bohrmodul project loaded.

1. Open `DrillingModule.aml` through the editor's own File > Open. Right-click a service row and
   confirm a single **Show in AML tree** menu item appears, enabled.
2. Click it. Confirm the editor's tree scrolls to the matching `Service` element, expands it and
   highlights it — expanded, not merely selected out of view (that would mean `Expand` was lost).
3. Confirm the highlighted element is the one in the **service aspect InstanceHierarchy** (its
   children are the procedures), not the `ServiceControl` under `CommunicationSet/InstanceList`.
4. Collapse the row first, then double-click it. Confirm the tree jumps **and** that the row is
   **expanded and stays expanded** afterwards. Judge the end state, not the number of toggles — a
   collapse-and-reopen inside one frame is not observable, whereas a row that ends up collapsed
   means the second click toggled it again.
5. Open a document through the editor's own **File > Open** (not "Open MTP file"), then right-click
   a service row. The menu item must be **enabled**. If it is disabled with "The editor is not
   showing this document, so its tree cannot be pointed at it.", the host's duplicate
   `ChangeAMLFilePath` call is still downgrading the live document to a private re-parse — the
   feature's main path is broken even though the container path in step 8 works.
6. Open Settings > Behaviour, uncheck **Double-click a service to show it in the AML tree**, Save.
   Double-click a row again: it must only expand/collapse, with no jump. The context-menu item must
   still work — the setting governs the double-click only.
7. Re-check the setting and confirm the double-click jump returns without restarting the editor
   (the setting is read at click time, not cached at startup).
8. Open a container with **Open MTP file** (not File > Open) and repeat step 2. This is the case
   where the source is a container but the document is still the editor's live instance — the menu
   item must be **enabled** and the jump must work.
9. Load a second, different MTP over the first and confirm the rows of the new document jump to
   elements of the *new* document (no stale ids surviving the swap).
10. Expand a service row, then use the context menu on a *different, collapsed* row. Confirm the
    jump happens without changing which row is expanded — the menu is not a click on the row.
11. Connect and arm Control, then use both gestures. Confirm selection still works and that nothing
    is written to the PEA — this is a read-only navigation gesture and must stay one.
12. Repeat step 2 in light and dark theme (this project's theme-toggle convention); the menu item
    must render legibly in both.

## MTP version flair and refusal info box (MTP-CTL-07, plugin 1.1.0)

The flair's label, tone and menu state are covered by `MtpVersionFlairProjectionTests`; what is left
is the WPF surface and the host's load sequence, which need the **real AML Editor** with package
**1.1.0** installed (the version bump is what makes the editor pick the build up). Use the fixtures
under `tests/Aml.Editor.Plugin.MtpControl.Core.Tests/Fixtures/`.

1. **Declared, green.** Open `DrillingModule.mtp` with **Open MTP file**. The footer reads the service
   count on the left and a green **MTP 1.1 ▾** chip on the right. Its tooltip shows
   `Declared: VDI/VDE/NAMUR 2658-1:Manifest 1.1.0`. Repeat with `TiaBohrmodul_Mtp20.mtp`: green
   **MTP 2.0 ▾**, 1 service, and the endpoint `opc.tcp://192.168.0.1:4840` in the header.
2. **Menu.** Click the chip (and separately press Space with it focused, and right-click it). The
   same menu opens above it: **Auto (detected: 2.0)** checked, **Force MTP 1.1**, **Force MTP 2.0**.
   The chip keeps its normal look while the menu is open — it has no pressed state, by choice
   (accepted in the 2026-11-22 run).
3. **Forced, yellow.** Choose **Force MTP 1.1** on the TIA 2.0 file. The chip turns amber and reads
   **File 2.0 · Using 1.1 (forced) ▾**; the service row stays but shows no live variables and the
   header offers no Connect button (the 1.1 profile finds no 2.0 server). Choose **Auto** — back to
   green **MTP 2.0** with the endpoint restored. Confirm the amber is not the orange of the
   **Control** segment.
4. **Inferred, yellow.** Open `Undeclared_Mtp11Structure.aml` with **Open MTP file**: amber
   **MTP 1.1 (inferred) ▾**, tooltip names CommunicationSet.
5. **Refused, red, info box once.** Open `Declared_2_1_0.aml` with **Open MTP file**. Exactly **one**
   information box titled **MTP version not supported** appears, after the editor has finished
   opening the file, with the "This MTP declares ModuleTypePackage:Manifest.Base 2.1.0. Supported: …"
   text. The chip is red, **MTP 2.1 · not supported**, with **no** caret, and clicking it does nothing.
   **The red error strip under the header stays empty**, and the body reads "This MTP's version is
   not supported."
6. **Refused but forceable.** Open `Undeclared_Ambiguous.aml` with **Open MTP file**: one info box;
   red **MTP version unknown ▾** chip *with* a caret; the body asks to choose a version. Force
   MTP 2.0: the chip turns amber **Using 2.0 (forced)** and no second info box appears. Choose Auto:
   red again, still no second box.
7. **No box when merely following the editor.** Open `Declared_2_1_0.aml` through the editor's own
   **File > Open**. The chip is red but **no** info box appears.
8. **Override resets per document.** Force MTP 1.1 on the TIA 2.0 file, open another document, then
   reopen the TIA 2.0 file: the chip is green **MTP 2.0** on Auto again.
9. **Locked while connected.** Connect to a PEA (the CODESYS soft-PLC with `DrillingModule`). The
   caret dims. **Hover first**: move the mouse onto the chip from outside without clicking — the
   tooltip ends with "Disconnect to change the version this file is read as." Then clicking or
   right-clicking the chip opens nothing. Disconnect: the menu works again. (Order matters: WPF hides
   a tooltip on mouse down and won't re-show it until the mouse leaves the chip and comes back, so
   clicking first makes the tooltip look missing.)
10. **Not an MTP.** Open a plain AML file that has no `ModuleTypePackage` (any non-MTP `.aml`). No chip
    appears at all, and the existing "not an MTP" error line is still shown.
11. **Themes.** Repeat steps 1, 3 and 5 in light and dark theme: green, amber and red chips are all
    legible (Caution text measures 6.09 light / 7.15 dark on its fill).

## MTP 1.1 and 2.0 against a live TIA PLC (MTP-CTL-08, plugin 1.1.0)

The release gate for version support. Runs in the **real AML Editor** with package **1.1.0**, against
the TIA Portal Bohrmodul project in a **PLCSIM Advanced** instance (no licence needed in simulation).
The two containers are `TiaBohrmodul_Mtp11.mtp` and `TiaBohrmodul_Mtp20.mtp` from the test
fixtures — one TIA project exported twice — so both run against the **same** PLC program.

Setup traps, from the vault note *Siemens TIA Portal*:

- PLCSIM Advanced must be in **TCP/IP Single Adapter** mode on `<Local>`; the instance then answers at
  `opc.tcp://192.168.0.1:4840` and the PC's virtual adapter needs an address in `192.168.0.0/24`.
- The OPC Foundation **LDS (`UALDS`)** that TIA installs claims port 4840 on both IPv4 and IPv6. If
  Connect reports a Local Discovery Server instead of the PLC, stop the service for the test.
- Server security set to **No security** with anonymous access, matching the plugin's defaults, or
  trust the server certificate through the plugin's prompt.

1. **2.0: load.** Open `TiaBohrmodul_Mtp20.mtp` with **Open MTP file**. Green **MTP 2.0** flair, one
   service (`LCFL_ServiceShell_DB`), header endpoint `opc.tcp://192.168.0.1:4840`, no red error line.
2. **2.0: connect and bind.** Connect. The header turns green; every node binds **by URI**
   (`http://www.siemens.com/simatic-s7-opcua`), none as a baked-in index and none unresolved. A node
   unresolved with "declares no recognised OPC UA node-ID kind" means the 2.0 node-ID types were not
   matched.
3. **2.0: one start/stop cycle.** Arm **Control**, put the service in **Operator** mode, then
   Start → it settles in **Execute**; Stop → **Stopped**; Reset → **Idle**. Each write must be
   accepted — a `CommandNotPermittedException` naming access 0 means `AccessInfo` was not found for
   that variable. Disarm, Disconnect.
   **The tutorial PLC program cannot finish this cycle** (seen 2026-11-22, plugin 1.1.0): the service
   goes to *Starting* / *Stopping* and stays there, because the program never sets the procedure's
   `…Finished` flags — its starting block watches the wrong procedure DB and it has no stopping block
   (`docs/known-gaps.md`). Writes accepted and the state changing (*Idle* → *Starting*, then →
   *Stopping*) is the plugin's part; reaching *Execute*, *Stopped* and *Idle* needs a fixed PLC program, or the `…Finished` flags
   set by hand from a TIA watch table.
4. **1.1: load.** Open `TiaBohrmodul_Mtp11.mtp`. Green **MTP 1.1** flair, one service, three
   procedures in the procedure control, same endpoint.
5. **1.1: connect and bind.** Connect. Every node binds — this export declares no node-ID type on any
   `Identifier`, so before MTP-CTL-03 all 42 service nodes were rejected. The node-kind conformance
   warning (Blatt 5.1 Table 33) is extracted but **not shown anywhere in the panel**: of `PeaModel.Warnings`
   only the reason for an empty panel is shown yet (`docs/known-gaps.md`). Record that rather than looking for it.
6. **1.1: one start/stop cycle.** As step 3, on the 1.1 container.
7. **Force on both files.** Disconnected, force **MTP 1.1** on the 2.0 file and **MTP 2.0** on the 1.1
   file: each turns amber (`File 2.0 · Using 1.1 (forced)` / `File 1.1 · Using 2.0 (forced)`), shows its
   service with no live variables and offers no Connect button. Back to **Auto** on each: green again.
8. **Locked while connected.** Connect on Auto. The caret is dimmed; hovering the flair fresh (no click
   first — see flair step 9) shows a tooltip ending with "Disconnect to change…"; then clicking or
   right-clicking it opens nothing. Disconnect: the menu works again.
9. **Refused 1.2.0.** Open `Declared_1_2_0.aml` with **Open MTP file**: exactly one
   **MTP version not supported** box, red **MTP 1.2 · not supported** flair with no caret, empty red
   error line.
10. **Endpoint write-back on the 2.0 container.** On `TiaBohrmodul_Mtp20.mtp`, set a different endpoint in
    Settings, apply it to the MTP, save: the repack succeeds (before MTP-CTL-05 every 2.0 repack with an
    endpoint failed verification). Reopen the container: the new endpoint is in the header. Restore it.
11. Run the flair checklist above (*MTP version flair and refusal info box*) if it has not been run on
    this build.

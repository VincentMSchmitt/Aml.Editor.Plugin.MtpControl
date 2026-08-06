# Manual test checklist

What cannot be automated, run on Windows against CODESYS Control Win V3 with the Bohrmodul
project loaded. Everything else is covered by `dotnet test`; the live-server tests run with
`MTPCONTROL_TEST_ENDPOINT=opc.tcp://localhost:4840`.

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

1. Load `Bohrmodul_new.aml` in the editor. Confirm the panel lists all five services, disconnected,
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
   1=Automatic — see the implementation plan's "Established facts"): compare the panel's
   `channel:`/`src:` lines against who the vendor HMI says currently holds write access. If it
   disagrees, correct `ChannelInfo.From` and its tests, and delete this caveat.
7. Multi-service check: with Bohrmodul's five services live, confirm they update independently —
   triggering one service's transition does not change another's dot.
8. Cable-pull: disconnect the network cable between the editor host and the soft-PLC. Confirm the
   affected services' dots go grey within `PeaController.StalenessWindow` (5 seconds) of the last
   update, and recover once the cable is reconnected.
9. `MP_SeparatorType.aml` (or `.mtp`): load it, confirm the endpoint combo box appears with both
   declared servers, Connect stays disabled until one is picked, then connects to the one selected.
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
   elapses. Arm again, then load a different document (`Stempelmodul.aml`) — confirm the banner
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
   the gap `KNOWN_GAPS.md` recorded as the plugin's biggest limitation, closed by this phase.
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

## Phase 8 — endpoint write-back and repack

Run against the CODESYS Control Win V3 soft-PLC with the Bohrmodul project loaded (same setup as
phases 3-7's checks).

Steps 6-8 require the real AML Editor, not the `PlugInDevelopment_V8` sandbox — the sandbox host never
implements `INotifyAMLDocumentSaved`, so `DocumentSaved` never fires there and the repack flow cannot be
exercised end-to-end in it.

1. Click "Open MTP file…", pick `Bohrmodul_new.mtp`. Confirm it opens in the editor and the panel
   extracts and shows its 5 services, exactly as opening it via the editor's own File > Open does.
2. Cancel the "Open MTP file…" picker: confirm nothing changes — no document load, no error.
3. Open a bare `.aml` file directly through the editor's own File > Open (not the plugin's button).
   Confirm the panel picks it up as normal — this is the `EditorDocument` path, not `Container`.
4. With `Bohrmodul_new.mtp` opened via the plugin's button, open Settings > Connection. With
   `WriteEndpointToMtp` off (Behaviour tab), confirm "Apply to MTP" stays disabled no matter what the
   endpoint field contains.
5. Turn `WriteEndpointToMtp` back on. Edit the endpoint field and click "Apply to MTP". Confirm no
   confirmation dialog appears, the editor shows the document as dirty (unsaved-changes indicator),
   and "Repack container…" becomes visible.
6. Click "Repack container…" before saving in the editor: confirm it shows "Save the document in the
   editor before repacking" and does nothing else.
7. Save the document in the editor (Ctrl+S), then click "Repack container…": confirm the exact
   confirmation wording ("Repack '<container>' from the currently saved document. This publishes all
   edits made since the container was opened.") appears, and after confirming, "Repack complete."
   shows.
8. Close the document, reopen the just-repacked `.mtp` via "Open MTP file…" fresh, and confirm the
   endpoint field now shows the edited value — the repack round-tripped correctly. Confirm a `.bak`
   file sits beside the `.mtp` with the pre-repack bytes.
9. Repeat steps 4-7 with a bare `.aml` file (not a container): confirm "Apply to MTP" behaves the
   same way, "Repack container…" never appears (there is no container to repack), and the edited
   endpoint is visible immediately as an ordinary editor edit needing no repack step.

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
deferral. `.pfx`-based certificate identity also has no password-entry UI (see `KNOWN_GAPS.md`), so
that path cannot be exercised end-to-end either. Everything else phase 7 built — the Behaviour,
Connection, Security, Identity, Certificates, Subscriptions and Retry & reconnect tabs, and the
username/password round-trip through Windows Credential Manager — is covered above.

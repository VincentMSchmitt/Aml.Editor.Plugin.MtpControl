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

**Known limitation (2026-07-30):** `PeaController.BuildOptions` hardcodes
`SecurityMode: MessageSecurityMode.None, SecurityPolicyUri: SecurityPolicies.None` — there is no UI
today to make the panel request a signing security mode. Since no certificate is exchanged under
`None`/`None`, any item below that depends on the panel itself reaching the trust prompt — connect
to an untrusted certificate, reject, accept-once, trust-permanently, close-via-X, or reconnecting
through the panel to confirm a promote/delete took effect — cannot currently be exercised through
the shipped panel, regardless of what the target server advertises or whether the licensed CODESYS
OPC UA Server package from the "Security matrix" section above is installed. Today that path is
verified only via `tests/Aml.Editor.Plugin.MtpControl.Core.Tests/Connection/LiveConnectionTests.cs`,
which construct a signing-mode connection directly and bypass `PeaController`. This will be resolved
once a later phase adds security-mode/policy selection to the panel (see `docs/KNOWN_GAPS.md`).
Items that only need the Certificate Manager window itself — opening it, viewing the
Trusted/Rejected lists, promoting/deleting against stores seeded by hand or by a direct
`LiveConnectionTests`-style connection — remain independently testable regardless of this
limitation.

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

## Not yet testable

The settings window does not exist yet — `StartInMonitorMode` and `ConfirmDisruptiveCommands` are
honored from `settings.json` but have no in-app UI to change them. The trusted-*issuer* (CA) store,
the "auto-accept untrusted certificates" toggle, and the own application certificate's
display/regenerate action are all Settings-window (phase 7) items; Certificate Manager covers only
the trusted-peer and rejected stores, per parent spec §4.2/§5.

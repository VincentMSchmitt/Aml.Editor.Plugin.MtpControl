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

## Not yet testable

The panel, arming, command gating and the settings window do not exist yet. `MtpControl` is not
loadable by the AML Editor until a plugin class exists, so the plugin load path remains unverified.

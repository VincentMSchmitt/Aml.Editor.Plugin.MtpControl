# Known gaps

Deliberately deferred items, recorded so they are not rediscovered from scratch. Each was raised
by a code review during the 2026-07-29 model-extraction plan and consciously not fixed.

## Latent, worth fixing before the layer above depends on it

- **`PeaModel.Warnings` entries are free text.** Good enough to show a commissioning engineer, but
  the panel cannot branch on them. If the UI ever needs to treat "no `ServiceControl` instance"
  differently from "dangling ID link", add a structured reason code before the strings get parsed.

## Accepted by design

- **No automated coverage of the real OPC UA session, subscription or reconnect path.** The
  consequence of targeting the Festo PA Toolkit alone rather than also building a mock MTP OPC UA
  server (spec §9, §11). `FakePeaConnection` covers the state machine, gating, arming and
  staleness with no server; everything below `IPeaConnection` — certificate handling,
  `SessionReconnectHandler`, real subscriptions — is verified only by `docs/MANUAL_TEST.md` on
  Windows. **This is the largest single risk in the design.** Keep the seam at `IPeaConnection`
  sharp enough that the untested surface stays small.

- **The certificate trust decision is awaited synchronously.** `PeaConnection.OnCertificateValidation`
  calls `GetAwaiter().GetResult()` because the SDK's `CertificateValidation` event is synchronous and
  has no async form. A WPF decider must therefore marshal to its own Dispatcher internally and must
  not block its UI thread while doing so; blocking the SDK's own thread that raised the event is
  expected and accepted — that thread is not the UI thread, and there is no async alternative to
  offer it. (`WpfCertificateTrustDecider`, phase 6, does exactly this via a synchronous
  `Dispatcher.Invoke`, reviewed and confirmed correct.) The alternative — accept now, ask later — is
  not available to a security layer.

## Accepted, matching the proven baseline

- **The packed `deps.json` names nine runtime assemblies not bundled inside the package**
  (`Aml.Engine.Resources.dll`, `System.Text.Json.dll`, `System.IO.Packaging.dll`,
  `System.IO.Pipelines.dll`, `System.Text.Encodings.Web.dll`, plus a `runtimes/browser` asset,
  and the four OPC UA assemblies: `Opc.Ua.Client.dll`, `Opc.Ua.Configuration.dll`,
  `Opc.Ua.Core.dll`, `Opc.Ua.Security.Certificates.dll`).
  This is correct behavior: dependencies are resolved by NuGet when the package is installed,
  not bundled inside the nupkg. The shipping `Aml.Editor.Plugin.MtpVerification` package follows
  the same pattern. On 2026-07-30, `OPCFoundation.NetStandard.Opc.Ua.Client` and
  `OPCFoundation.NetStandard.Opc.Ua.Configuration` v1.5.377.21 were added to the Core project
  without `PrivateAssets` or `ExcludeAssets` attributes — verified on 2026-07-30 that both
  packages now appear in the nupkg's `deps.json` with all transitive dependencies properly listed,
  confirming they will be resolved at package install time.

- **`Core`'s `Aml.Engine` reference is unrestricted** (no `PrivateAssets`/`ExcludeAssets`), which is
  what pulls those transitive assemblies into `bin/Debug`. Identical to the sibling plugin.

- **Infrastructure is duplicated across three repos** — the container reader, settings store,
  theming helper and credential store also exist in `Aml.Editor.PluginKit` and
  `Aml.Editor.Plugin.MtpVerification`. This is the explicit trade recorded in spec §2 after the
  shared-package approach was found broken; see `Aml.Editor.PluginKit/KNOWN_GAPS.md`.

- **`MtpContext.ModuleName` is misleading.** It is the first `InstanceHierarchy`'s name, which is
  the constant `"ModuleTypePackage"` for every MTP. The real module name is `PeaModel.ModuleName`.
  Inherited from the copied reader and currently unused; do not bind a UI to the former.
  Related: `MtpContext.MtpVersion` is always `null`.

## From the commands/arming/gating review (2026-07-30)

Deferred as Minor by task-level or final-review during the phase-5 (commands, arming, gating)
implementation. None block merge; each was independently reviewed and judged non-blocking, not
just deprioritized.

- **`ConnectAsync` doesn't guard against a reentrant double-connect.** If `ConnectAsync` were ever
  called again while a connection is already live, the old connection's `StateChanged` subscription
  would leak rather than being unsubscribed first. Not reachable from the current UI (Connect
  disables itself once `Connecting`/`Connected`), but worth a guard if a second call path is ever
  added. `PeaController.cs`, `ConnectAsync`.
- **`OperationModeTarget.Off` and `SourceModeTarget.Internal` have no direct write-path test
  coverage** — `WriteOperationModeAsync`/`WriteSourceModeAsync` are only exercised with
  `.Automatic`/`.Operator` and `.External` respectively. `PeaControllerWriteTests.cs`.
- **`RequireNode` throws `InvalidOperationException` instead of `CommandNotPermittedException`**
  when `Model` is null — unreachable in practice (`Connected` state implies a loaded model), but
  inconsistent with the rest of the gating surface's exception type. `PeaController.cs`,
  `RequireNode`.
- **`CanWriteProcedure`/`CanWriteMode` don't verify the target node exists on the service** before
  returning `true` — `RequireNode` throws on click instead of the button never being enabled. All
  16 example fixtures declare every relevant variable so this isn't currently exercisable, but
  `ServiceModel`'s own contract promises a service with missing nodes renders
  present-but-uncontrollable, not clickable-then-erroring. `PeaController.cs`.
- **`PeaController.DisposeAsync` doesn't reset `State`/`Armed`** when nulling `_connection`,
  leaving `Armed == Control && State == Connected && _connection == null` reachable in principle.
  Unreachable today since nothing disposes the controller. `PeaController.cs`.
- **`UpdateServiceRows`'s row lookup is O(n·m)** (a `FirstOrDefault` scan per service, per refresh
  tick). Fine at MTP-scale service counts; a `Dictionary<string, ServiceRowViewModel>` would scale
  better if that changes. `PeaPanelViewModel.cs`.
- **`SelectedService` isn't cleared when its underlying service disappears from the model** — only
  `SelectedServiceDetail` is nulled. Pre-dates the phase-5 selection-loss fix; not a regression from
  it. `PeaPanelViewModel.cs`.
- **`AvailableEndpoints` still clears-and-rebuilds every refresh tick** — the same bug class the
  phase-5 selection-loss fix addressed for `Services`/`SelectedServiceDetail`, one binding over. On
  a multi-endpoint MTP, this can null `SelectedEndpoint` once connected. `PeaPanelViewModel.cs`.
- **The procedure dropdown is half-wired.** `SelectedValuePath="ProcedureId"` is set but nothing
  binds `SelectedValue`/`SelectedItem`, so the dropdown never visually reflects the active procedure
  and always renders blank; it also has no `IsEnabled` binding, so it's clickable while disarmed
  (the click silently no-ops via `CanExecute`, but the ComboBox still visually adopts the
  selection). `PluginView.xaml`, the procedure `ComboBox`.
- **`ComboBoxItem.Selected` `EventSetter` triggers the procedure write**, which is a bit fragile
  against WPF virtualization/container-recycling noise compared to a dedicated selection-changed
  binding. Low risk, no `SelectedItem` binding to cause a spurious initial fire. `PluginView.xaml`.
- **`RelayCommand` has no `onError` channel**, unlike `AsyncRelayCommand`. `ArmCommand` wraps
  `PeaController.Arm()`, which throws `InvalidOperationException` if not connected — practically
  unreachable today since `canExecute` already requires `Connected`, but inconsistent with the
  `AsyncRelayCommand.onError` discipline established elsewhere. `Commands/RelayCommand.cs`.
- **`DisarmCommand`'s `canExecute` is `IsArmed`**, not "always enabled" as parent spec §3.2
  describes. Benign since `Disarm()` is already a no-op when already `Monitor` — the greyed button
  just doubles as a current-state indicator. Worth reconciling the code or the spec.
  `PeaPanelViewModel.cs`.
- **`docs/MANUAL_TEST.md`'s phase-5 section doesn't exercise `StartInMonitorMode: false` or
  `ConfirmDisruptiveCommands: false` directly** — no checklist step sets either in `settings.json`
  and confirms the resulting behavior. Both are honored by code (verified by the final review's fix
  wave) but not yet manually exercised end-to-end.
- **`ArmCommand`/`DisarmCommand` use `{ get; private set; } = null!`** where the pre-existing
  `ConnectCommand`/`DisconnectCommand` pattern (`{ get; }`, no null-forgiving operator) would have
  worked identically for the same single-constructor-assignment shape. Cosmetic only.
  `PeaPanelViewModel.cs`.
- **`PluginView.xaml` declares one unused `RowDefinition`** in the service-detail grid (8 declared,
  7 used). Harmless — `Auto` with no content contributes zero height.

## Unverified

- **Nothing has confirmed the AML Editor actually lists and loads this package.** There is no
  plugin class yet, so the sandbox cannot exercise the load path. The packaging is byte-shape
  identical to a plugin known to load, which is inference, not observation. Do not publish `0.1.0`
  anywhere a user could install it.

- **Only the `String` node-ID type has been seen in real data.** Both fixtures use
  `OPCUAStringNodeIDType` exclusively (447/447 and 59/59 items). `NodeIdResolverTests` now covers
  all four `NodeIdKind` encodings (`Numeric`, `Guid`, `Opaque`, `String`) with synthetic `NodeRef`s,
  including their malformed-identifier failure paths — but `Numeric`/`Guid`/`Opaque` remain
  untested against a real MTP or a real server, since no available fixture declares them.

## From the security-ui (phase 6) implementation

Deferred to phase 7 by design spec §1.2 — the Settings window's Certificates tab absorbs these,
not a gap in this phase's own scope:

- **The certificate trust prompt and Certificate Manager are currently unreachable from the shipped
  panel.** Both are fully built, wired, and correct — the gap is that nothing in the panel can drive
  them yet. `PeaController.BuildOptions` (`PeaController.cs:357-358`) hardcodes
  `SecurityMode: MessageSecurityMode.None, SecurityPolicyUri: SecurityPolicies.None` with no UI to
  request a signing mode. Under `None`/`None` no certificate is exchanged, so
  `PeaConnection.OnCertificateValidation` never fires and `WpfCertificateTrustDecider`'s prompt
  cannot appear via the shipped panel at all right now. Today this phase's trust-decision path is
  exercised only by `tests/Aml.Editor.Plugin.MtpControl.Core.Tests/Connection/LiveConnectionTests.cs`,
  which construct `PeaConnectionOptions` directly with a signing mode, bypassing `PeaController`
  entirely. A later phase — security-mode/policy configuration, part of the Settings window work —
  must land before this phase's UI does anything in practice.
- **Trusted-*issuer* (CA) store has no UI.** Certificate Manager covers only the trusted-peer and
  rejected stores, matching parent spec §4.2's "trust-list view... trusted and rejected peers."
- **No "auto-accept untrusted certificates" toggle.** `SecurityConfiguration.AutoAcceptUntrustedCertificates`
  stays hardcoded `false` in `PeaConnection` until phase 7 gives it a UI.
- **No own-application-certificate display or Regenerate action.** Parent spec §5's Certificates
  tab item; unrelated to the trust *decision* this phase covers.
- **Certificate Manager is a standalone window, not a Settings-window tab.** Deliberately designed
  so phase 7's fold-in is closer to moving this view into a tab than rebuilding it (design spec §2.2).

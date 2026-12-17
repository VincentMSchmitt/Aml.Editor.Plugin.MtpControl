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
  `SessionReconnectHandler`, real subscriptions — is verified only by `docs/manual-test.md` on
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
  shared-package approach was found broken; see the known-gaps record in the `Aml.Editor.PluginKit`
  repository (not present in this workspace).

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
  returning `true` — `RequireNode` throws on click instead of the button never being enabled. Both
  remaining fixtures declare every relevant variable so this isn't currently exercisable, but
  `ServiceModel`'s own contract promises a service with missing nodes renders
  present-but-uncontrollable, not clickable-then-erroring. `PeaController.cs`.
- **`PeaController.DisposeAsync` doesn't reset `State`/`Armed`** when nulling `_connection`,
  leaving `Armed == Control && State == Connected && _connection == null` reachable in principle.
  Unreachable today since nothing disposes the controller. `PeaController.cs`.
- **`UpdateServiceRows`'s row lookup is O(n·m)** (a `FirstOrDefault` scan per service, per refresh
  tick). Fine at MTP-scale service counts; a `Dictionary<string, ServiceRowViewModel>` would scale
  better if that changes. `PeaPanelViewModel.cs`.
- **`RelayCommand` has no `onError` channel**, unlike `AsyncRelayCommand`. `ArmCommand` wraps
  `PeaController.Arm()`, which throws `InvalidOperationException` if not connected — practically
  unreachable today since `canExecute` already requires `Connected`, but inconsistent with the
  `AsyncRelayCommand.onError` discipline established elsewhere. `Commands/RelayCommand.cs`.
- **`DisarmCommand`'s `canExecute` is `IsArmed`**, not "always enabled" as parent spec §3.2
  describes. Benign since `Disarm()` is already a no-op when already `Monitor` — the greyed button
  just doubles as a current-state indicator. Worth reconciling the code or the spec.
  `PeaPanelViewModel.cs`.
- **`docs/manual-test.md`'s phase-5 section doesn't exercise `StartInMonitorMode: false` or
  `ConfirmDisruptiveCommands: false` directly** — no checklist step sets either in `settings.json`
  and confirms the resulting behavior. Both are honored by code (verified by the final review's fix
  wave) but not yet manually exercised end-to-end.
- **`ArmCommand`/`DisarmCommand` use `{ get; private set; } = null!`** where the pre-existing
  `ConnectCommand`/`DisconnectCommand` pattern (`{ get; }`, no null-forgiving operator) would have
  worked identically for the same single-constructor-assignment shape. Cosmetic only.
  `PeaPanelViewModel.cs`.
- **The state machine's layer memberships were measured from Blatt 4 figure 3, not read from its
  prose.** `ServiceStateMachine`'s scope table decides which commands the panel offers. The figure
  was extracted and its layer boundaries sampled pixel-wise, which is sound, but a claim like
  "`Complete` is issuable from `RESUMING`" deserves one confirmation pass against the normative
  text. Fail-safe in the meantime: scope and the live `CommandEn` mask must both permit a command,
  so a wrong entry can only hide one the PEA would have accepted.

## Unverified

- **Only the `String` node-ID type has been seen in real data.** Both fixtures use
  `OPCUAStringNodeIDType` exclusively (447/447 and 59/59 items). `NodeIdResolverTests` now covers
  all four `NodeIdKind` encodings (`Numeric`, `Guid`, `Opaque`, `String`) with synthetic `NodeRef`s,
  including their malformed-identifier failure paths — but `Numeric`/`Guid`/`Opaque` remain
  untested against a real MTP or a real server, since no available fixture declares them.
- **The `AttributeDataType` node-kind fallback is measured on one exporter only.** The TIA Portal
  1.1 export (`TiaBohrmodul_Mtp11`, 1,995 untyped `Identifier`s, all `xs:string`) is the only real
  file that needs it. The ABB 1.1 case (base-only `OPCUABaseNodeIDType`) and the non-string mappings
  (`xs:ID`, `xs:base64Binary`, integer types) are covered only by synthetic rewrites of
  `StampingModule` in `NodeKindFallbackTests`, and no fallback-typed node has been bound against a
  live TIA server yet.
- **MTP 2.0 writes are proven only up to the first transition.** `AccessInfo` is passed through as the
  1.1 `Access` bitmask; Part 3 §8.4.4 / Table 35 confirms the encoding (0 none, 1 read, 2 write,
  3 read/write) and the TIA 2.0 export uses only `1` and `3`. On 2026-11-22 (plugin 1.1.0, PLCSIM
  Advanced) the TIA 2.0 export bound every node by namespace URI, and the operation-mode switch to
  Operator, Start and Stop were written and accepted — the service went to *Starting* and *Stopping*.
  It never left those states: the tutorial PLC program (`MTP-Tutorial01.02 - MTP Service only`) does
  not complete its transient states (its starting block watches the wrong procedure DB, and it has no
  stopping block), so *Execute*, *Stopped* and Reset → *Idle* were never reached. A full cycle needs
  a PLC program that sets the procedure's `…Finished` flags. `Mtp20Profile` reads `AccessInfo` from
  the class library only, never from the instance, because §8.4.4 says it "shall be added only in the
  DataAssembly definitions within the SystemUnitClass library"; an exporter that copies it onto
  instances is not consulted.
- **The TIA 1.1 export has not been connected to a live PLC.** Its extraction is covered by
  `ExtractionMatrixTests` (1 service, 3 procedures, 42 nodes), but 1.1.0 shipped before the live 1.1
  checks (`docs/manual-test.md`, *MTP 1.1 and 2.0 against a live TIA PLC*, steps 5–10) were run.
- **2.0 `Namespace` must be a URL, but a baked-in index is not flagged.** Part 5-1 §8.10.2 Table 6
  describes `Namespace` "as namespace URL". `NodeIdResolver` still accepts a bare index as it does for
  1.1 (reporting it as an unverified baked-in index); no 2.0 conformance rule warns about it yet.
- **Forcing 1.1 on a 2.0 file explains little.** The 1.1 rules have no mirror of the 2.0 "1.1 library
  in a 2.0 file" check, so a 2.0 file read as 1.1 shows only "no ServiceControl instance matches
  RefID" per service.

## From the security-ui (phase 6) implementation

Deferred to phase 7 by design spec §1.2 — the Settings window's Certificates tab absorbs these,
not a gap in this phase's own scope:

- **Trusted-*issuer* (CA) store has no UI.** Certificate Manager covers only the trusted-peer and
  rejected stores, matching parent spec §4.2's "trust-list view... trusted and rejected peers."
- **No "auto-accept untrusted certificates" toggle.** `SecurityConfiguration.AutoAcceptUntrustedCertificates`
  stays hardcoded `false` in `PeaConnection`. Phase 7 briefly added a Security-tab checkbox for this,
  but it was never wired to `PeaConnectionOptions` (out of that phase's constraints) and did nothing
  when checked, so the final-review fix wave removed it again; still deferred to a later phase, now
  alongside the actual wiring.
- **No own-application-certificate display or Regenerate action.** Parent spec §5's Certificates
  tab item; unrelated to the trust *decision* this phase covers.
- **Certificate Manager is a standalone window, not a Settings-window tab.** Deliberately designed
  so phase 7's fold-in is closer to moving this view into a tab than rebuilding it (design spec §2.2).

## From the settings-window (phase 7) implementation

- **`.pfx`-based certificate identity has no password-entry UI.** `PluginSettings.IdentityCertificatePfxPath`
  can be set (Identity tab), but `PeaController.BuildCertificateIdentity` only resolves an identity
  from `IdentityCertificateThumbprint` (the Windows certificate store) — a configured `.pfx` path
  with no in-memory password always falls back to Anonymous. The Windows-store path is fully
  functional. Needs a password-prompt dialog wired into the connect flow before `.pfx` identities
  work end-to-end; not attempted this phase since the design deferred it as a rare path relative to
  Anonymous/Username and Windows-store certificates.

## From the service-selection-in-editor review (2026-08-15)

- **`PeaController.IsEditorDocument` means "this was the editor's live instance when it was handed
  to us", not "the editor is showing it right now."** It is set from whether `DocumentLoaded`
  supplied a live `CAEXDocument` for the path being loaded, and nothing revokes it when the user
  switches the editor's active document. With several documents open, the panel can therefore hold
  live document A while the editor displays B: the "Show in AML tree" menu item comes up **enabled**,
  and the jump is then dropped in silence by the host's own document-identity check
  (`e.SelectedElement.CAEXDocument() == ActiveDocument.Document`, spec 2026-08-15 §1). Accepted:
  the panel follows the editor's active document in the normal single-document workflow this plugin
  is built around, and the failure mode is a no-op rather than a wrong element. Fixing it properly
  needs a host callback that reports which document is *active*, which the contract does not offer —
  `ChangeAMLFilePath` fires on an open, not on a tab switch.

- **`DocumentUnLoaded` deliberately does not clear `_pendingLiveDocument`.** The obvious symmetry —
  a document going away should drop the live instance captured for it — is wrong here: the real AML
  Editor fires `DocumentUnLoaded` as a *side effect* of a plugin-triggered `OpenCAEXFile`, before
  the matching `ChangeAMLFilePath` arrives (this is the same host behaviour `_awaitingOwnEditorEcho`
  exists for). Clearing there would destroy the live-document capture on exactly the open path the
  selection feature depends on, downgrading every container open to a private re-parse and disabling
  selection. The residual risk — a `DocumentLoaded` capture surviving an unrelated close and being
  consumed by a later `ChangeAMLFilePath` for a different path — is accepted as low-likelihood, and
  the host's own document-identity check is the backstop: a stale element belongs to a different
  `CAEXDocument` and the jump is dropped rather than pointing somewhere wrong.

## The vendor-dialect regression net is gone (2026-08-17 repo cleanup)

- **`ExtractionMatrixTests` and `ConformanceCheckerTests` lost sixteen vendor and customer export
  fixtures, and the 72 test cases built on them.** The suite used to cover a much wider spread of
  real-world non-conformance than the two fixtures that remain (`DrillingModule`, `StampingModule`,
  both fully conformant): the `SeparatorType` family, the BP/KW/RP dialect-C family, `Compressor`,
  `Electrolyzer`, `Rectifier` and `WaterTreatment`. Those fixtures embedded real plant OPC UA
  endpoints and vendor-specific module structure and could not be released alongside the rest of
  this repository, so they and the tests asserting against them were deleted rather than kept
  private and undocumented.
  **Consequence:** a parser behaviour change that only shows up against a vendor export's specific
  dialect deviations — rather than against the two conformant fixtures that remain — would now
  first be discovered against a live PEA instead of in CI. Do not treat the remaining two-fixture
  suite as equivalent regression coverage; it only proves the extractor still handles the
  conformant case. See `docs/manual-test.md` phase 4 step 9 for the one manual check (multi-endpoint
  selection) that also lost its fixture in the same deletion.

- **`spec §…`/`design spec §…` citations throughout `src/` and `tests/` now point at nothing.** The
  design specs and phase plans those section numbers referred to were deleted in this same cleanup.
  The ~90 citations were deliberately left as-is rather than rewritten — see `CLAUDE.md`'s
  "`spec §…` citations in source comments" section. The specs survived only outside this repo, in the
  pre-rewrite bundles `AMLEditor-Plugins-baseline-2026-08-17`, which could no longer be found on 2026-12-17.

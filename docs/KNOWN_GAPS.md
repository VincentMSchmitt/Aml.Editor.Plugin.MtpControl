# Known gaps

Deliberately deferred items, recorded so they are not rediscovered from scratch. Each was raised
by a code review during the 2026-07-29 model-extraction plan and consciously not fixed.

## Latent, worth fixing before the layer above depends on it

- **`AsyncRelayCommand.Execute` is `async void` with no catch**
  (`src/Aml.Editor.Plugin.MtpControl/Commands/AsyncRelayCommand.cs`). Copied verbatim from the
  reference implementation and currently unused. The next plan binds it to Connect/Disconnect —
  exactly the operations that throw `PeaConnectionException` / `CertificateRejectedException` per
  spec §8. An unhandled exception on the WPF `SynchronizationContext` takes down the **whole AML
  Editor**, not just the panel, along with the user's unsaved document. Consider an optional
  `Action<Exception>? onError` before wiring it to anything that can throw.

- **`PeaModel.Warnings` entries are free text.** Good enough to show a commissioning engineer, but
  the panel cannot branch on them. If the UI ever needs to treat "no `ServiceControl` instance"
  differently from "dangling ID link", add a structured reason code before the strings get parsed.

- **`Access` semantics are undocumented.** `NodeRef.Access` is the raw `xs:unsignedByte` from the
  MTP; both fixtures use only `1` and `3`, and nothing in the spec, the plan or the vault says
  which bits mean read vs. write. The OPC UA client plan needs this settled.
  Related: a malformed `Access` silently parses to `0`, unlike a missing `Identifier`/`Namespace`
  which skips the node and records a warning.

## Accepted by design

- **No automated coverage of the real OPC UA session, subscription or reconnect path.** The
  consequence of targeting the Festo PA Toolkit alone rather than also building a mock MTP OPC UA
  server (spec §9, §11). `FakePeaConnection` covers the state machine, gating, arming and
  staleness with no server; everything below `IPeaConnection` — certificate handling,
  `SessionReconnectHandler`, real subscriptions — is verified only by `docs/MANUAL_TEST.md` on
  Windows. **This is the largest single risk in the design.** Keep the seam at `IPeaConnection`
  sharp enough that the untested surface stays small.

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

## Unverified

- **Nothing has confirmed the AML Editor actually lists and loads this package.** There is no
  plugin class yet, so the sandbox cannot exercise the load path. The packaging is byte-shape
  identical to a plugin known to load, which is inference, not observation. Do not publish `0.1.0`
  anywhere a user could install it.

- **Only the `String` node-ID type is exercised.** `NodeIdKind` handles all four MTP types, but
  both fixtures use `OPCUAStringNodeIDType` exclusively (447/447 and 59/59 items). The `Numeric`,
  `Guid` and `Opaque` paths are untested against real data.

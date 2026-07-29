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

## Accepted, matching the proven baseline

- **The packed `deps.json` names five runtime assemblies not inside the package**
  (`Aml.Engine.Resources.dll`, `System.Text.Json.dll`, `System.IO.Packaging.dll`,
  `System.IO.Pipelines.dll`, `System.Text.Encodings.Web.dll`, plus a `runtimes/browser` asset).
  The shipping `Aml.Editor.Plugin.MtpVerification` package has the byte-identical set, so this is
  the proven-working baseline rather than a regression — but it is the mechanism by which a future
  dependency change could silently break plugin loading. Re-check it whenever a package reference
  is added.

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

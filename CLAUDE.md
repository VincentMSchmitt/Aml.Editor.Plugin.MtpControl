# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

**`Aml.Editor.Plugin.MtpControl`** — an AutomationML (AML) Editor plugin that connects to a **live** MTP-compliant Process Equipment Assembly (PEA) over **OPC UA** and monitors or operates its services from a docked panel inside the editor.

Do not confuse it with its sibling `../Aml.Editor.Plugin.MtpVerification`: that one validates a container statically against the Semodia cloud REST API. This one talks to a running PLC. Same host, same packaging rules, opposite direction of travel. Local-only git repo — there is no remote.

## Environment: WSL + Windows

Same split as the sibling plugin. Development happens **in WSL**, but the WPF project is Windows-only (`net8.0-windows7.0`) and cannot be built by a Linux `dotnet` SDK.

- `.Core` (`net8.0`) references only `Aml.Engine` and the OPC UA client/configuration packages — genuinely cross-platform, so its build and its whole xUnit suite *could* run under a Linux SDK.
- **No Linux `dotnet` is installed in this WSL distro** (checked 2026-11-22: `dotnet: command not found`), so in practice every command below runs through the **Windows** `dotnet.exe` (`/mnt/c/Program Files/dotnet/dotnet.exe`, on the WSL `PATH`), from the repo root with relative paths — e.g. `dotnet.exe test tests/Aml.Editor.Plugin.MtpControl.Core.Tests`. `global.json` pins SDK `10.0.400` (`rollForward: latestFeature`).
- `git` in this checkout needs `-c safe.directory='*'` when invoked from WSL against the `/mnt/c` mount (dubious-ownership check).

## Repo Layout

| Project | TFM | Purpose |
|---|---|---|
| `src/Aml.Editor.Plugin.MtpControl.Core` | `net8.0` | All logic: MTP extraction, OPC UA connection, PEA controller, state machine, endpoint writers, settings. No WPF, no editor contract. `IsPackable=false`. |
| `src/Aml.Editor.Plugin.MtpControl` | `net8.0-windows7.0`, WPF | The plugin shell: docked `PluginView`, view models, settings window, certificate-trust prompt, Windows credential store, theming. References Core as a `ProjectReference` and bundles its DLL into the `.nupkg`. |
| `tests/Aml.Editor.Plugin.MtpControl.Core.Tests` | `net8.0` | xUnit tests for Core only. The WPF shell has no automated coverage — see Manual Testing. |

Core subfolders: `Connection` (OPC UA session, node resolution, trust decision seam), `Containers` (preflight, container read, repack, temp workspace), `Credentials`, `Editor`, `Endpoint` (resolve + write back), `Mtp` (extraction, `PeaModel`, conformance), `Pea` (`PeaController`), `Progress`, `ServiceState` (VDI 2658 Blatt 4 model), `Settings`, `Trust`.

Root-level `LICENSE`, `README.md`, `CHANGELOG.md`, `CONTRIBUTING.md` carry the standard repository documentation; `docs/known-gaps.md` and `docs/manual-test.md` hold the project-specific record (see below).

## Build & Test

From WSL, write `dotnet.exe` for `dotnet` (see Environment above).

```
dotnet build Aml.Editor.Plugin.MtpControl.sln -c Release
dotnet test tests/Aml.Editor.Plugin.MtpControl.Core.Tests
dotnet test tests/Aml.Editor.Plugin.MtpControl.Core.Tests --filter "FullyQualifiedName~PeaController"
dotnet build src/Aml.Editor.Plugin.MtpControl -c Release   # GeneratePackageOnBuild is on, so this also packs
```

**Always build the plugin as `Release`.** `Release` is the only configuration whose output should ever
reach `Plugins/`, because that folder is what the AML Editor's plugin source directory points at: a
`Debug` build sitting beside a `Release` one gives the Plugin Manager two packages of the same plugin
to choose between, and installing the wrong one means testing a build you did not mean to test. There
is no `Plugins/<Project>/Debug/` folder — if one reappears, a build was run without `-c Release`;
delete it rather than leaving it for the editor to find.

`dotnet pack` on its own does **not** build first, and fails with `NU5026` on a tree that has never been built — build once, then pack.

**Where the plugin build output goes.** The plugin project (only that one — `.Core` and the tests keep their default `bin/obj`) writes its DLL, `deps.json` and the bundled OPC UA dependency tree into a shared folder at the **workspace root**, one level above this repo:

```
../Plugins/Aml.Editor.Plugin.MtpControl/Release/net8.0-windows7.0/
```

i.e. `C:\Dev\AMLEditor Plugins\Plugins\Aml.Editor.Plugin.MtpControl\Release\net8.0-windows7.0\`.

**Exception — the `.nupkg` goes flat into `../Plugins/`**, not into the subfolder above. The real editor's Plugin Manager reads a folder source as a NuGet local feed, and NuGet only finds packages at the feed's top level (or in `<id>\<version>\` folders) — it does **not** search recursively. Verified 2026-10-12: with `<workspace>\Plugins` as the source, packages under `<Project>\Release\<tfm>\` were not listed at all. `PackageOutputPath` in `Directory.Build.targets` therefore points at `<workspace>\Plugins\` itself, so one source lists this plugin and its siblings together.

The reason is the host: the AML Editor's plugin source directory and the sandbox's folder picker are aimed at one path — `<workspace>\Plugins` — and pick up **both** this plugin and the sibling MTP Verification plugin, which writes into the same tree under its own project name. The sandbox's folder picker searches recursively for DLLs, so the per-project subfolder costs nothing and keeps the two plugins' bundled dependency sets from overwriting each other.

Because the output now lands outside the repo, nothing here needs a `.gitignore` entry for it. See the packaging rules below for how the path is set and why it is not `$(SolutionDir)`-based.

Live-server tests are skipped unless `MTPCONTROL_TEST_ENDPOINT` names a reachable OPC UA server (`LiveServerFactAttribute`; `MTPCONTROL_TEST_USER`/`MTPCONTROL_TEST_PASSWORD` for the username-identity case). Run `dotnet test tests/Aml.Editor.Plugin.MtpControl.Core.Tests` for the current pass/skip counts rather than trusting a number recorded here — it drifts. The skips are the live-server tests plus the security modes the development soft-PLC cannot offer (see Manual Testing).

The test project's fixtures live at `tests/Aml.Editor.Plugin.MtpControl.Core.Tests/Fixtures/`: `DrillingModule.aml`/`.mtp` (5 services, 7 procedures, 447 `OPCUAItem` interfaces — the primary fixture, and the one the manual tests run against) and `StampingModule.aml`/`.mtp` (the minimal case). The CAEX module identity inside `DrillingModule` is still `Bohrmodul` — only the file name changed to match the anonymised fixture set. `docs/known-gaps.md` records why the broader sixteen-fixture vendor-dialect regression net that used to sit alongside these two is gone.

## Plugin Versioning

Bump `<Version>` in `src/Aml.Editor.Plugin.MtpControl/Aml.Editor.Plugin.MtpControl.csproj` on **every** change that produces a new package. This is required, not optional: the AML Editor only picks up a plugin when its package version changes. Reinstall a rebuilt package under the version already installed and the editor keeps serving the *previous* build — the sandbox/editor test then silently exercises a stale DLL and the change looks like it did nothing.

| Part | Bump it for |
|---|---|
| Patch | Bug fixes and internal refactors — no user-visible behaviour change |
| Minor | New features or changed behaviour that stays backwards compatible |
| Major | Breaking changes to the plugin's contract surface or to the user-visible workflow |

The `.csproj` is the only place to edit. `PluginVersion.cs` reads `AssemblyInformationalVersionAttribute` off the executing assembly at runtime; `AboutWindow` displays it. `.Core` and the test project are `IsPackable=false` and have no version of their own.

## Architecture

### MTP acquisition and the editor echo guard (`PluginView.xaml.cs`)

`PluginView : PluginViewBase, INotifyAMLDocumentLoad, INotifyAMLDocumentSaved, IEditorCommanding, ISupportsThemes, IToolBarIntegration, ISupportsSelection` — a docked panel (`DockPositionEnum.DockRight`, `IsReactive = true`) plus three menu commands (Open MTP file, Settings, About) and one editor-toolbar button.

`ISupportsSelection` is the panel→editor direction only: a service row points the editor's own tree at the `Service` element it was extracted from, through a context-menu item or a settings-gated double-click. The host compares document identity and drops a mismatch in silence, so availability is decided *before* the gesture is offered — that is what `PeaController.IsEditorDocument` is for. `ChangeSelectedObject` stays an empty override: the editor deliberately does not drive the panel.

Two acquisition routes: the **Open MTP file** picker and simply **following the editor** via
`DocumentLoaded`/`ChangeAMLFilePath`. The picker branches on extension — only `.mtp` is preflighted,
parsed, extracted to a temp file and registered in `ContainerOriginRegistry`; `.aml` and `.amlx` are
handed straight to `this.OpenCAEXFile(...)` because the editor opens and saves those natively.
`DocumentLoaded` captures the editor's *live* `CAEXDocument` and hands it straight to the view model,
so the plugin never keeps a private re-parse of a document the editor also holds.

Provenance — whether a document is container-backed and therefore repackable — comes from
`ContainerOriginRegistry`, which records temp-`.aml` → source-`.mtp` at extraction time. It is
deliberately not inferred from the path the host echoes back: that inference degraded silently to
"ordinary document" on a single mismatch, with no visible symptom.

The remaining subtlety is that the **real AML Editor** (unlike the open-source sandbox host) fires
`DocumentUnLoaded` as a side effect of its own document-swap machinery right after a plugin-triggered
`OpenCAEXFile`. Without `_awaitingOwnEditorEcho` that call is indistinguishable from a genuine close
and would wipe the container just opened and disconnect the panel. Read the field doc comments on
`_lastOpenedAmlPath`, `_awaitingOwnEditorEcho` and `_pendingLiveDocument` before touching any of that
flow — the clearing rules are asymmetric on purpose (the host calls `ChangeAMLFilePath` twice per
open).

Temp copies of extracted AML live in a per-process session folder under `%TEMP%\aml.editor.plugin.mtpcontrol\` (`TempAmlWorkspace`); deletes are best-effort and silent, and `SweepOrphanedSessions()` on activate picks up what a crashed run left behind.

### Model extraction (`Mtp/MtpModelExtractor`, `Mtp/ConformanceChecker`)

Turns a `CAEXDocument` into a `PeaModel { ModuleName, Services[], EndpointCandidates[], Warnings }`. Resolution is by `RefBaseSystemUnitPath` plus GUID reference link, **never** document position: `ModuleTypePackage` → `ServiceSet` → `AspectSetReference` GUID → the `InstanceHierarchy` with that `ID` → `MTPServiceSUCLib/Service` elements; a `ServiceControl` in `CommunicationSet/InstanceList` matches its `Service` when their `RefID` attribute *values* are equal (not by element `ID`, not by name). Variables are `IDLinkAttributeType` attributes pointing at `OPCUAItem` external interfaces carrying `Identifier`, `Namespace` and `Access`. The full verified chain is §3.4 of the main design spec. `Warnings` are degradations, not failures — an unresolvable link still extracts, and the panel renders that service or procedure as present-but-uncontrollable with the reason shown. (They are free text today; `docs/known-gaps.md` flags that a structured reason code is needed before any UI branches on them.)

**Per-version profiles.** Everything version-specific — the class paths, plus the three steps `LocateDataAssemblies`, `LocateServers` and `ResolveAccess` — lives in an `MtpProfile` (`Mtp/Profiles/`); the chain above is shared and asks the profile only at those points. `Mtp11Profile` is the original algorithm moved unchanged, which is why its locate steps still scan the whole document by class path rather than walking `CommunicationSet`. `Mtp20Profile` follows each aspect set's `AspectSetReference` to the InstanceHierarchy with that **ID** (never the name) for DataAssemblies and servers, and reads write permission from the `AccessInfo` child of the variable in the DataAssembly *SystemUnitClass* library, walking `RefBaseClassPath` (`ServiceControl` → `ServiceElement` → `DataAssembly`) — 2.0 items carry no `Access`. `ResolveAccess` returns `byte?`: null means "the file declares none", which the extractor turns into access 0 (read-only, never guessed writable) plus one warning per service or procedure. `Mtp11Profile` never returns null, so 1.1 behaviour is unchanged. `MtpLoader.Load(document, forced?)` = `MtpVersionDetector` → profile → extract is the single entry point, and `PeaController` reads every document through it. `ContainerRepacker` verifies a repacked manifest's endpoint with the profile of the version the file itself is (`MtpVersionDetector` → `FileVersion`), trying both when that cannot be determined. The design is the vault note `01 - Projects/MTP Control/MTP Version Support.md`.

`ConformanceChecker` scans independently of the extraction chain, because the most severe deviations break that chain at its first hop. Which rule set runs is the profile's `Version`: the VDI 2658 rules for 1.1; for 2.0, a broken `ServiceSet`/`DataAssemblySet`/`ServerAssemblySet` link (reported at the hop that breaks) and elements still declared against a 1.1 library (`MTPDataObject*`, `MTPCommunication*`). The 2.0 rules also carry over the procedure-class, untyped-ID-link and node-ID-type rules. Every finding cites its clause — Blatt and table for 1.1, part and section for 2.0 (e.g. `MTP V2.0.0 Part 1 §11.2`), checked against the V2.0.0 release, whose `.docx` parts are in OneDrive under `GUIverse 2/20 Normen/MTP 2.0/MTP_Specifications_Release_2025/`. The extractor deliberately does **not** learn vendor dialects — a non-conformant file gets an explanation, not a workaround, which is also what keeps this plugin consistent with MtpVerification's purpose. The single sanctioned exception is the node-ID kind (`Mtp/NodeKindResolver`): an `Identifier` with no derived `OPCUA*NodeIDType` (TIA Portal 1.1) or only the base `OPCUABaseNodeIDType` (ABB) takes its kind from `AttributeDataType`, as TIA documents it, and the file gets one Blatt 5.1 Table 33 conformance warning. An explicit derived type always wins and is matched on its last path segment, so the 1.1 and 2.0 library prefixes both resolve. Do not widen this into value-shape guessing.

### OPC UA connection layer (`Connection/PeaConnection`)

Built directly on `OPCFoundation.NetStandard.Opc.Ua.Client` 1.5.377.21. No fluent builder: `PeaConnection` takes a `PeaConnectionOptions` record and exposes `ConnectAsync` / `DisconnectAsync` / `SubscribeAsync` / `ReadAsync` / `WriteAsync<T>`. `ReadAsync` returns `DataValue`, not a generic `T`, because a generic read would discard the `StatusCode` the staleness rule depends on.

- **Configuration is built in code**, no XML file. The four PKI stores (own / trusted / issuer / rejected) live under `%APPDATA%\Aml.Editor.Plugin.MtpControl\pki` — see `PkiPaths.Default`.
- **Certificate trust** goes through the Core interface `ICertificateTrustDecider` (reject / accept once / trust permanently). The WPF implementation is `WpfCertificateTrustDecider` (`RejectingTrustDecider` is an always-reject placeholder from before the modal existed, now referenced by nothing). `PeaConnection.OnCertificateValidation` blocks on the decision with `GetAwaiter().GetResult()` because the SDK's `CertificateValidation` event has no async form — the decider must marshal to its own Dispatcher internally. This is recorded and accepted in `docs/known-gaps.md`; there is no alternative to offer a security layer.
- **Namespace resolution** (`NodeIdResolver`) happens at connect time and is never cached across sessions, because namespace indices shift between server restarts. It is a pure function over a `NamespaceTable` — deliberately, so the riskiest logic in the layer is unit-testable with no server. Each node reports whether it resolved by URI, by a baked-in index, or not at all (`NodeResolutionReport`); a baked-in index is the failure mode where reads silently hit the wrong node.
- **Two failure modes, two mechanisms**: initial connect is a retry loop owned by `PeaConnection` with its own backoff; a runtime drop is handled by the SDK's `SessionReconnectHandler` off `Session.KeepAlive`, with separate timing, so a slow initial backoff never throttles recovery.
- `CertificateTrustStore` (Core `Trust/`) reads and promotes entries in those same stores through the SDK's own `ICertificateStore`, never by touching files directly, so it cannot drift from what the SDK wrote.

### `PeaController` — the whole PEA lifecycle (Core `Pea/`)

`PeaControllerState` is `Idle → Extracted → Connecting → Connected → Faulted`; it is distinct from `Connection.ConnectionState` because it also models "no document at all". **Version state:** `VersionInfo` is kept on success and on refusal (a refused file sits in `Idle` with `ExtractionError` = the refusal reason). `ForceVersion(MtpVersion?)` re-reads the loaded document as another version, or on automatic for `null`; it throws while `Connecting`/`Connected` (a live connection is never disturbed) and on a file whose `VersionInfo.CanForce` is false. The override (`ForcedVersion`) is per document, reset on every `LoadDocument` and never persisted. `VersionRefused` fires once per `LoadDocument` of an MTP whose version is refused — after `Changed`, never from `ForceVersion`, and not for a document that is no MTP at all; showing the info box on an explicit load only is the view's job. `LoadDocument` extracts, `ConnectAsync` builds `PeaConnectionOptions` from `PluginSettings` plus the chosen `EndpointCandidate`, resolves nodes, and subscribes to a fixed list of service variables (`StateCur`, `ProcedureCur`, `ProcedureReq`, `StateChannel`, `StateOffAct`/`StateOpAct`/`StateAutAct`, `SrcChannel`/`SrcIntAct`/`SrcExtAct`, `WQC`, `OSLevel`, `CommandEn`). Values land in per-service accumulators exposed as an immutable `PeaSnapshot`.

**Arming and gating** are the safety story:

- `ArmedState` is `Monitor` (default) or `Control`. `Arm()` throws unless a connection is live; `Disarm()` is always allowed, and happens automatically on disconnect, on a runtime connection-loss transition, and when a different document loads. An armed panel can never be inherited by a new connection.
- `CanIssueCommand` requires armed + connected + not stale + `CommandEn` permits the command + operation mode is `Operator`. `CanWriteProcedure` drops the `CommandEn` check. `CanWriteMode` deliberately drops the `Operator` check too — gating a mode switch on already being in Operator mode would make it impossible ever to leave Automatic.
- Only the `*Op` variants are written (`CommandOp`, `ProcedureOp`, `StateOffOp`/`StateOpOp`/`StateAutOp`, `SrcIntOp`/`SrcExtOp`). `ProcedureOp` is written as `uint`; an `Int32` variant gets `BadTypeMismatch` from the PLC.
- **Staleness is bad quality only**, not a time window: under change-based publishing a service can legitimately sit unchanged for minutes. A dead link is caught by the session keep-alive instead.

`ServiceStateMachine` (Core `ServiceState/`) encodes VDI/VDE/NAMUR 2658 Blatt 4 figure 3 — which states are transient and which command may be issued from which set of states. The layers are encoded as **sets**, not ordered ranges, because layer 2 steps down to include `Unholding` while leaving `Held`/`Holding` in layer 3. It answers *scope* only; whether a command is permitted right now always comes from the live `CommandEn` mask, so a wrong entry here can only hide a command, never enable a refused one. Layer memberships were measured off the figure, not read from machine-readable text — recorded in `docs/known-gaps.md`.

### Panel and view models (WPF)

**Where XAML lives.** `Views/` holds every top-level surface: the four `MetroWindow`s (`AboutWindow`, `SettingsWindow`, `CertificateTrustPromptWindow`, `NonContainerNoticeWindow`) and `PluginView`, the `PluginViewBase` the editor docks. `Controls/` holds reusable `UserControl`s together with the non-view helpers that serve them. The rule is *every **window** lives in `Views/`* — not every `.xaml`. So `Controls/StateMachineView.xaml` is correctly placed: it is a `UserControl` embedded in `PluginView`, not a screen, and it is paired with `StateMachineLayout.cs`. Do not "tidy" it into `Views/` — that breaks `PluginView.xaml`'s `xmlns:controls` and splits the control from its layout. The sibling MtpVerification plugin has no `Controls/` folder because it has no user controls; that asymmetry is deliberate.

`PeaPanelViewModel` is a Dispatcher-marshalled projection of `PeaController` with no decoding logic of its own — the single place in the plugin that touches the UI thread from a callback that might not be on it. Panel bodies are keyed off controller state (Idle / Connecting / Connected-with-services / Connected-with-none / Faulted, the last offering a Certificate Manager link when the failure is certificate-related). `Controls/StateMachineView` + `StateMachineLayout` draw the Blatt 4 machine as the per-service command surface; layout is a view concern and stays out of Core.

**Version flair** (`Controls/MtpVersionFlair.xaml`, footer right): a ToggleButton chip whose label, tone, tooltip and menu state are `PeaPanelViewModel.VersionFlair` — projected by `MtpVersionFlairProjection` in Core and unit-tested there, so the XAML holds layout and colour only. Green reuses `Channel.Free.*`, red `Error.*`, amber the `Caution.*` triplet; never `Armed.*`, whose orange means "commands reach the plant". The menu calls `ForceVersionCommand` (`RelayCommand<MtpVersion?>`, `null` = Auto) and is locked while connected. A refused version leaves `ErrorText` empty (`IsVersionRefusal`); a document that is no MTP keeps its error line and shows no flair (`PeaController.IsMtp`). The *MTP version not supported* info box is `PluginView`'s: shown only when the refused path is `_explicitOpenPath` — set by `OpenThroughEditor`, consumed on the first refusal so the host's two loads per open show one box — and posted with `Dispatcher.InvokeAsync` so it never stalls the host's open sequence half-way.

Theming: `PluginView.ApplyTheme()` re-resolves the host MahApps/ControlzEx theme and writes `Theming/StatusBrushes` into **this control's** `Resources`, not the application's — a state box asking `Application.Current` for `State.Active.Brush` gets nothing and paints transparent. `StateBoxViewModel` hands resolved `Brush` objects to its bindings, so it must be told explicitly when the palette moves (`OnThemeChanged`).

### Endpoint resolution and write-back

The endpoint lives **in the MTP**, not in plugin settings: `CommunicationSet/SourceList` → `OPCUAServer` element → its `Endpoint` attribute. Several declared servers is a legal construct the user picks between (`MP_SeparatorType.aml` is a real fixture for it). A non-blank but malformed value is shown as declared rather than suppressed — an MTP whose endpoint reads `TODO` should show `TODO`.

Two `IEndpointWriter` implementations, selected by `MtpSource` provenance: `EditorDocumentEndpointWriter`
mutates the live `CAEXDocument`, `ContainerRepackEndpointWriter` does the same for a document extracted
from a `.mtp`. Either way "Write to MTP" then runs the editor's own Save through `SaveCAEXFile`.
Provenance comes from `ContainerOriginRegistry` — a map from extracted temp `.aml` to source `.mtp`,
recorded at extraction — not from matching the path the host echoes back, which could silently
degrade a container to an ordinary document. Only `.mtp` is extracted and repackable; `.aml` and
`.amlx` are handed straight to the editor, which owns those formats. Saving a container-backed
document raises `DocumentSaved`, which offers a repack (or performs it silently under
`AutoRepackOnSave`); `ContainerRepacker` then rebuilds the `.mtp`: it refuses unrecognised entries,
builds into a temp file, verifies the result, then `File.Replace`s the original leaving a `.bak`.

### Settings, credentials, identity

`PluginSettings` (Core) holds **global defaults only** — start-in-monitor-mode, confirm-disruptive-commands, security mode/policy, identity kind, subscription and retry/reconnect parameters — persisted by `JsonSettingsStore<PluginSettings>` at `%APPDATA%\Aml.Editor.Plugin.MtpControl\settings.json`. The endpoint, session name, application name and timeouts are per-PEA and session-scoped, held by the WPF shell, never in that file.

Passwords are never in `settings.json`. Username/password goes to Windows Credential Manager via `WindowsCredentialManagerStore`, keyed by `CredentialTarget.For(endpointUrl)` = `Aml.Editor.Plugin.MtpControl:{host}`. That helper exists because the writer (Settings' Identity tab) and the reader (`PeaController`'s connect path) silently diverged once. An unresolvable stored credential falls back to Anonymous rather than throwing — the server's own authentication failure is the clearer signal.

## Plugin Technology Stack

- **Target:** AML Editor v6.4+ (`AssemblyLoadContext`, not MEF — there is no `[Export]` attribute anywhere)
- **Framework:** `net8.0-windows7.0` (WPF, Windows-only)
- **Contract:** `Aml.Editor.Plugin.Contract` 4.3.0; `Aml.Engine` 4.5.0; `MahApps.Metro` 3.0.0-rc0529

### Packaging rules (mostly in the `.csproj`; don't casually change either)

- `<EnableDynamicLoading>true</EnableDynamicLoading>`.
- Every `Aml.*` / `MahApps.Metro*` `PackageReference` has `PrivateAssets="all"` **and** `<ExcludeAssets>runtime</ExcludeAssets>` — the host provides these; bundling them breaks loading.
- `PackageTags` must include **`AMLEditorPlugin.Net`**, without which the Plugin Manager silently never lists the plugin.
- The `CopyProjectReferencesToPackage` target bundles **every** copy-local reference, not just `Core.dll` — the whole OPC UA SDK dependency tree (BitFaster.Caching, Newtonsoft.Json, …). Unlike MtpVerification's Core, this Core has real runtime dependencies the host does not provide. **Confirmed 2026-08-07: the real editor's loader does not restore missing dependencies and hangs indefinitely on "Loading Plugins…" instead of failing loudly.** That silent hang is what this target exists to prevent.
- `{AssemblyName}.deps.json` is packed into `lib/<tfm>/` via an explicit `<None Include=…>`. There is deliberately **no `Condition`** on it: items in a static `ItemGroup` are evaluated before Build produces the file, so an `Exists()` guard silently drops it on every clean build.
- `docs/known-gaps.md` records that the packed `deps.json` names nine runtime assemblies not bundled inside the package — read that entry before "fixing" it.
- **Package versions are centrally managed** in `Directory.Packages.props` (`ManagePackageVersionsCentrally=true`) — add or bump a `<PackageVersion>` there, not a version attribute on the `<PackageReference>` in the `.csproj`.
- `BaseOutputPath` redirects the build output to `<workspace>\Plugins\Aml.Editor.Plugin.MtpControl\<Config>\<tfm>\` and `PackageOutputPath` puts the `.nupkg` flat into `<workspace>\Plugins\` (the Plugin Manager's NuGet feed is not recursive) — three `..` segments up from `src\<Project>`, so it lands beside the sibling plugin's output (see Build & Test). They are **not** set in the `.csproj`: `BaseOutputPath` lives in this repo's `Directory.Build.props`, `PackageOutputPath` in `Directory.Build.targets` (it needs `$(TargetFramework)`, which isn't populated yet when `Directory.Build.props` is imported). Both are anchored on `$(MSBuildThisFileDirectory)`, deliberately **not** `$(SolutionDir)` — that variable is only defined when MSBuild is driven by the `.sln`, so a `$(SolutionDir)`-based path silently collapses to a project-relative `build\Plugins\...` whenever the `.csproj` is built directly and the output lands somewhere different depending on how the build was invoked. `PackageOutputPath` is spelled out separately because its SDK default is `$(OutputPath)` as it stands *before* the TFM is appended, which would drop the `.nupkg` a directory above the DLL. The `deps.json` `<None Include="$(OutputPath)...">` item follows `OutputPath` automatically and still carries no `Condition`.

## Fixtures

Fixtures live at `tests/Aml.Editor.Plugin.MtpControl.Core.Tests/Fixtures/`: `DrillingModule.aml`/`.mtp` (5 services, 7 procedures, 447 `OPCUAItem` interfaces — the primary fixture, and the one the manual tests run against) and `StampingModule.aml`/`.mtp` (the minimal case), both fully conformant. `ExtractionMatrixTests` and `ConformanceCheckerTests` are the authoritative record of what each yields.

`TiaBohrmodul_Mtp11.aml`/`.mtp` and `TiaBohrmodul_Mtp20.aml`/`.mtp` are one TIA Portal project exported twice, as MTP 1.1 and MTP 2.0 — the files MTP 2.0 support is measured on. They are byte-identical to the export (the `.aml` is each container's `manifest.aml`), released as-is after a check on 2026-11-22: private endpoint `192.168.0.1` only, Siemens' generic `LCFL_ServiceShell_DB` template. The 1.1 export also declares `ModuleTypePackage:ProcessValueSet.Base` 2.0.0 — the trap that makes version detection read the manifest entry only. `Undeclared_Mtp11Structure`, `Undeclared_Ambiguous`, `Declared_1_2_0` and `Declared_2_1_0` are hand-written and carry only what `MtpVersionDetector` reads. `Mtp20_NoAccessInfo.aml` is the hand-written minimal MTP 2.0 module (one service, four variables) whose class library declares `AccessInfo` directly, by inheritance from `ServiceElement`, and not at all — the `Mtp20ProfileTests` access-chain fixture.

A broader sixteen-fixture set — including vendor and customer exports with non-conformant dialects (`SeparatorType`, the BP/KW/RP dialect-C family, `Compressor`, `Electrolyzer`, `Rectifier`, `WaterTreatment`) — used to give this suite real regression coverage of vendor deviations. Those fixtures embedded real plant OPC UA endpoints and vendor module structure and could not be released, so they and the 72 test cases they backed were deleted; see `docs/known-gaps.md`. Do **not** try to restore that coverage by teaching the extractor vendor dialects — a non-conformant file getting an explanation instead of a workaround is deliberate (see Model extraction, above).

## `spec §…` citations in source comments

Many comments in `src/` and `tests/` cite a section number — `spec §3.4`, `design spec §2.2`, `parent
spec §4.2`, and similar — pointing at the design specs and phase plans that drove this plugin's
implementation. Those documents were retired in the 2026-08-17 repository cleanup (see `CHANGELOG.md`
and `docs/known-gaps.md`), so the section numbers are no longer resolvable anywhere in this repo. They
were deliberately left in place rather than stripped: the surrounding prose still stands on its own,
and rewriting ~90 citations across 41 files was judged higher-risk churn than the citations themselves.
The specs survive only outside this repo, in the pre-rewrite bundles at
`/mnt/c/Dev/AMLEditor-Plugins-baseline-2026-08-17/`.

## Manual Sandbox Testing

The WPF shell and everything below `IPeaConnection` — real sessions, subscriptions, certificate handling, reconnect — have **no automated coverage**. `docs/manual-test.md` is the checklist and must be run by hand on Windows against a CODESYS Control Win V3 soft-PLC with the Bohrmodul project loaded, after any change touching the shell, the connection layer or the command path. This is called out in `docs/known-gaps.md` as the largest single risk in the design; keep the `IPeaConnection` seam sharp so the untested surface stays small.

Known limitation of the development environment: the free CODESYS symbolic OPC UA server advertises only `None`/`None`, so the `Sign` and `SignAndEncrypt` tests detect this and skip rather than fail. Exercising those modes needs the licensed CODESYS OPC UA Server package.

For sandbox loading, the AML Editor SDK snapshot lives outside this repo at `../References/AML Foundation/Aml.Editor.Plugin.Sdk` — see that folder's `CLAUDE.md` and the sibling plugin's notes on the sandbox host's folder-picker behaviour. Point that picker at `..\Plugins\` (the workspace-level folder) to load this plugin and its sibling together, or at `..\Plugins\Aml.Editor.Plugin.MtpControl\Release\net8.0-windows7.0\` for this one alone — that folder holds the `.nupkg` and the matching DLLs side by side.

`docs/known-gaps.md` is the record of deliberately deferred review findings (no trusted-issuer store UI, no `.pfx` password prompt, no reentrancy guard on `ConnectAsync`, `MtpContext.ModuleName` being misleading, and more). Check it before assuming a rough edge is undiscovered.

## Second Brain (Obsidian Vault)

The primary knowledge base for this project lives in an Obsidian vault. Read from here for domain, architecture and MTP/OPC UA context beyond what is in this file or `docs/`.

**Vault path:** Windows `C:\Obsidian\Obsidian` (from WSL: `/mnt/c/Obsidian/Obsidian`)

Organised by [PARA](https://fortelabs.com/blog/para/); there is **no** vault-wide root index — each folder is self-indexing. **Start with** `01 - Projects/MTP Control/MTP Control.md`, the project's folder note.

Project-specific — `01 - Projects/MTP Control/`:

| Note | When to read it |
|---|---|
| `MTP Control.md` | Navigation hub — start here |
| `MTP Version Support.md` | The approved MTP 1.1 / 2.0 design: detection, `MtpProfile`, flair, tests — the spec the `MTP-CTL-*` version tickets implement |
| `Tickets/` | The project's ticket board (`01 - Tasks.base`), one note per `MTP-CTL-NN` work item with sub-tasks and a dated Log |
| `MTP Control Plugin Architecture.md` | As-built shape: Core/WPF split, `PeaController`, editor integration, packaging |
| `MTP Model Extraction.md` | The CAEX traversal chain, conformance rules, what the fixtures contain, the TIA 1.1 node-ID finding |
| `PEA OPC UA Connection.md` | Session setup, security, certificate trust, namespace resolution, the two failure modes |
| `Service State Machine Surface.md` | Bound variables, the Blatt 4 command surface, arming and gating |
| `MTP Endpoint Write-back.md` | The two writers, repack safety rules, where each setting is scoped |
| `MTP Control Panel and Theming.md` | Panel layout, status brushes, the colour/contrast system |
| `MTP Control Testing and Gaps.md` | Build split, the xUnit suite, fixture coverage, accepted risks |

General AML Editor plugin knowledge — `02 - Areas/AMLEditor/`:

| Note | When to read it |
|---|---|
| `AMLEditor.md` | The area's folder note |
| `AMLEditor Plugin Development Guide.md` | Step-by-step: project setup, NuGet packages, docked view, packaging |
| `AMLEditor Architecture.md` | Plugin loading (`AssemblyLoadContext`), contract interfaces, editor callbacks |
| `AMLEditor Plugin Contract Reference.md` | Full interface catalogue, incl. the `IsReactive` callback-gating trap |
| `AMLEditor Plugin Integration Patterns.md` | Docked / toolbar / multi-view / reactive patterns |
| `AMLEditor Plugin Dev Environment.md` | The *general* plugin toolchain (vs. this repo's own build split above) |
| `AMLEditor Plugin Testing.md` | Sandbox-based testing approach |
| `AMLEditor UI Design Language.md` | WPF/MahApps/Aml.Skins theming and XAML conventions |
| `AMLEditor SDK Examples.md` | The V8 example projects to copy from |
| `Aml Toolkit and Skins.md` | The shared toolkit/skin resources the host exposes |

Domain background this plugin leans on more than its sibling does:

| Note | When to read it |
|---|---|
| `02 - Areas/OPC UA/OPC UA.md` | Address space, sessions, subscriptions, security — the vocabulary the connection layer uses |
| `02 - Areas/MTP/MTP.md` | What VDI/VDE/NAMUR 2658 covers, sheet by sheet, and the MTP 2.0 specification |
| `02 - Areas/MTP/MTP and AML Mapping.md` | How MTP constructs are expressed in CAEX — the basis of the extraction chain |
| `02 - Areas/MTP/MTP Aspects.md` | The aspect model, and which aspects v1 deliberately ignores |
| `02 - Areas/MTP/PEA POL and S88 Concepts.md` | PEA/POL/S88 vocabulary and the service state model |
| `02 - Areas/MTP/Semodia MTP Platform.md` | Background on the sibling plugin's cloud API — not used here |

<!-- team: start -->
## Agent skills

### Issue tracker

Issues are GitHub issues. See `docs/agents/issue-tracker.md`.

### Team

Code work in MTP Control goes through a team of Claude sessions. Load the `team` skill before you start any.
If the environment variable `TEAM_ROLE` is `agent`, `spec`, `standards` or `helper`, follow your role instructions instead.
<!-- team: end -->

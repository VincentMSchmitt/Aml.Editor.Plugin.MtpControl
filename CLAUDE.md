# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

**`Aml.Editor.Plugin.MtpControl`** — an AutomationML (AML) Editor plugin that connects to a **live** MTP-compliant Process Equipment Assembly (PEA) over **OPC UA** and monitors or operates its services from a docked panel inside the editor.

Do not confuse it with its sibling `../Aml.Editor.Plugin.MtpVerification`: that one validates a container statically against the Semodia cloud REST API. This one talks to a running PLC. Same host, same packaging rules, opposite direction of travel. Local-only git repo — there is no remote.

## Environment: WSL + Windows

Same split as the sibling plugin. Development happens **in WSL**, but the WPF project is Windows-only (`net8.0-windows7.0`) and cannot be built by a Linux `dotnet` SDK.

- `.Core` (`net8.0`) references only `Aml.Engine` and the OPC UA client/configuration packages — genuinely cross-platform, so its build and its whole xUnit suite run in WSL.
- To build/pack/run the WPF shell, invoke the **Windows** `dotnet.exe` from WSL or hand off to a Windows session.
- `git` in this checkout needs `-c safe.directory='*'` when invoked from WSL against the `/mnt/c` mount (dubious-ownership check).

## Repo Layout

| Project | TFM | Purpose |
|---|---|---|
| `src/Aml.Editor.Plugin.MtpControl.Core` | `net8.0` | All logic: MTP extraction, OPC UA connection, PEA controller, state machine, endpoint writers, settings. No WPF, no editor contract. `IsPackable=false`. |
| `src/Aml.Editor.Plugin.MtpControl` | `net8.0-windows7.0`, WPF | The plugin shell: docked `PluginView`, view models, settings window, certificate-trust prompt, Windows credential store, theming. References Core as a `ProjectReference` and bundles its DLL into the `.nupkg`. |
| `tests/Aml.Editor.Plugin.MtpControl.Core.Tests` | `net9.0` | xUnit tests for Core only. The WPF shell has no automated coverage — see Manual Testing. |

Core subfolders: `Connection` (OPC UA session, node resolution, trust decision seam), `Containers` (preflight, container read, repack, temp workspace), `Credentials`, `Editor`, `Endpoint` (resolve + write back), `Mtp` (extraction, `PeaModel`, conformance), `Pea` (`PeaController`), `Progress`, `ServiceState` (VDI 2658 Blatt 4 model), `Settings`, `Trust`.

## Build & Test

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

**Where the plugin build output goes.** The plugin project (only that one — `.Core` and the tests keep their default `bin/obj`) writes its DLL, `deps.json`, the bundled OPC UA dependency tree and the `.nupkg` into a shared folder at the **workspace root**, one level above this repo:

```
../Plugins/Aml.Editor.Plugin.MtpControl/Release/net8.0-windows7.0/
```

i.e. `C:\Dev\AMLEditor Plugins\Plugins\Aml.Editor.Plugin.MtpControl\Release\net8.0-windows7.0\`.

The reason is the host: the AML Editor's plugin source directory and the sandbox's folder picker are aimed at one path — `<workspace>\Plugins` — and pick up **both** this plugin and the sibling MTP Verification plugin, which writes into the same tree under its own project name. Both search recursively, so the per-project subfolder costs nothing and keeps the two plugins' bundled dependency sets from overwriting each other.

Because the output now lands outside the repo, nothing here needs a `.gitignore` entry for it. See the packaging rules below for how the path is set and why it is not `$(SolutionDir)`-based.

Live-server tests are skipped unless `MTPCONTROL_TEST_ENDPOINT` names a reachable OPC UA server (`LiveServerFactAttribute`; `MTPCONTROL_TEST_USER`/`MTPCONTROL_TEST_PASSWORD` for the username-identity case). The suite measured **435 passed / 11 skipped** — the skips are the live-server tests plus the security modes the development soft-PLC cannot offer (see Manual Testing).

The test project links `examples/*.aml` and `examples/*.mtp` into its output as `Fixtures/` rather than keeping a second 21 MB copy under `tests/`.

## Plugin Versioning

Bump `<Version>` in `src/Aml.Editor.Plugin.MtpControl/Aml.Editor.Plugin.MtpControl.csproj` (currently `1.0.0`) on **every** change that produces a new package. This is required, not optional: the AML Editor only picks up a plugin when its package version changes. Reinstall a rebuilt package under the version already installed and the editor keeps serving the *previous* build — the sandbox/editor test then silently exercises a stale DLL and the change looks like it did nothing.

| Part | Bump it for |
|---|---|
| Patch | Bug fixes and internal refactors — no user-visible behaviour change |
| Minor | New features or changed behaviour that stays backwards compatible |
| Major | Breaking changes to the plugin's contract surface or to the user-visible workflow |

The `.csproj` is the only place to edit. `PluginVersion.cs` reads `AssemblyInformationalVersionAttribute` off the executing assembly at runtime; `AboutWindow` displays it. `.Core` and the test project are `IsPackable=false` and have no version of their own.

## Architecture

### MTP acquisition and the editor echo guard (`PluginView.xaml.cs`)

`PluginView : PluginViewBase, INotifyAMLDocumentLoad, INotifyAMLDocumentSaved, IEditorCommanding, ISupportsThemes, IToolBarIntegration, ISupportsSelection` — a docked panel (`DockPositionEnum.DockRight`, `IsReactive = true`) plus three menu commands (Open MTP file, Settings, About) and one editor-toolbar button.

`ISupportsSelection` is the panel→editor direction only: a service row points the editor's own tree at the `Service` element it was extracted from, through a context-menu item or a settings-gated double-click. The host compares document identity and drops a mismatch in silence, so availability is decided *before* the gesture is offered — that is what `PeaController.IsEditorDocument` is for. `ChangeSelectedObject` stays an empty override: the editor deliberately does not drive the panel. See `docs/superpowers/specs/2026-08-15-service-selection-in-editor-design.md`.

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

Turns a `CAEXDocument` into a `PeaModel { ModuleName, Services[], EndpointCandidates[], Warnings }`. Resolution is by `RefBaseSystemUnitPath` plus GUID reference link, **never** document position: `ModuleTypePackage` → `ServiceSet` → `AspectSetReference` GUID → the `InstanceHierarchy` with that `ID` → `MTPServiceSUCLib/Service` elements; a `ServiceControl` in `CommunicationSet/InstanceList` matches its `Service` when their `RefID` attribute *values* are equal (not by element `ID`, not by name). Variables are `IDLinkAttributeType` attributes pointing at `OPCUAItem` external interfaces carrying `Identifier`, `Namespace` and `Access`. The full verified chain is §3.4 of the main design spec. `Warnings` are degradations, not failures — an unresolvable link still extracts, and the panel renders that service or procedure as present-but-uncontrollable with the reason shown. (They are free text today; `docs/KNOWN_GAPS.md` flags that a structured reason code is needed before any UI branches on them.)

`ConformanceChecker` scans independently of the extraction chain, because the most severe deviations break that chain at its first hop. The extractor deliberately does **not** learn vendor dialects — a non-conformant file gets an explanation, not a workaround, which is also what keeps this plugin consistent with MtpVerification's purpose.

### OPC UA connection layer (`Connection/PeaConnection`)

Built directly on `OPCFoundation.NetStandard.Opc.Ua.Client` 1.5.377.21. No fluent builder: `PeaConnection` takes a `PeaConnectionOptions` record and exposes `ConnectAsync` / `DisconnectAsync` / `SubscribeAsync` / `ReadAsync` / `WriteAsync<T>`. `ReadAsync` returns `DataValue`, not a generic `T`, because a generic read would discard the `StatusCode` the staleness rule depends on.

- **Configuration is built in code**, no XML file. The four PKI stores (own / trusted / issuer / rejected) live under `%APPDATA%\Aml.Editor.Plugin.MtpControl\pki` — see `PkiPaths.Default`.
- **Certificate trust** goes through the Core interface `ICertificateTrustDecider` (reject / accept once / trust permanently). The WPF implementation is `WpfCertificateTrustDecider` (`RejectingTrustDecider` is an always-reject placeholder from before the modal existed, now referenced by nothing). `PeaConnection.OnCertificateValidation` blocks on the decision with `GetAwaiter().GetResult()` because the SDK's `CertificateValidation` event has no async form — the decider must marshal to its own Dispatcher internally. This is recorded and accepted in `docs/KNOWN_GAPS.md`; there is no alternative to offer a security layer.
- **Namespace resolution** (`NodeIdResolver`) happens at connect time and is never cached across sessions, because namespace indices shift between server restarts. It is a pure function over a `NamespaceTable` — deliberately, so the riskiest logic in the layer is unit-testable with no server. Each node reports whether it resolved by URI, by a baked-in index, or not at all (`NodeResolutionReport`); a baked-in index is the failure mode where reads silently hit the wrong node.
- **Two failure modes, two mechanisms**: initial connect is a retry loop owned by `PeaConnection` with its own backoff; a runtime drop is handled by the SDK's `SessionReconnectHandler` off `Session.KeepAlive`, with separate timing, so a slow initial backoff never throttles recovery.
- `CertificateTrustStore` (Core `Trust/`) reads and promotes entries in those same stores through the SDK's own `ICertificateStore`, never by touching files directly, so it cannot drift from what the SDK wrote.

### `PeaController` — the whole PEA lifecycle (Core `Pea/`)

`PeaControllerState` is `Idle → Extracted → Connecting → Connected → Faulted`; it is distinct from `Connection.ConnectionState` because it also models "no document at all". `LoadDocument` extracts, `ConnectAsync` builds `PeaConnectionOptions` from `PluginSettings` plus the chosen `EndpointCandidate`, resolves nodes, and subscribes to a fixed list of service variables (`StateCur`, `ProcedureCur`, `ProcedureReq`, `StateChannel`, `StateOffAct`/`StateOpAct`/`StateAutAct`, `SrcChannel`/`SrcIntAct`/`SrcExtAct`, `WQC`, `OSLevel`, `CommandEn`). Values land in per-service accumulators exposed as an immutable `PeaSnapshot`.

**Arming and gating** are the safety story:

- `ArmedState` is `Monitor` (default) or `Control`. `Arm()` throws unless a connection is live; `Disarm()` is always allowed, and happens automatically on disconnect, on a runtime connection-loss transition, and when a different document loads. An armed panel can never be inherited by a new connection.
- `CanIssueCommand` requires armed + connected + not stale + `CommandEn` permits the command + operation mode is `Operator`. `CanWriteProcedure` drops the `CommandEn` check. `CanWriteMode` deliberately drops the `Operator` check too — gating a mode switch on already being in Operator mode would make it impossible ever to leave Automatic.
- Only the `*Op` variants are written (`CommandOp`, `ProcedureOp`, `StateOffOp`/`StateOpOp`/`StateAutOp`, `SrcIntOp`/`SrcExtOp`). `ProcedureOp` is written as `uint`; an `Int32` variant gets `BadTypeMismatch` from the PLC.
- **Staleness is bad quality only**, not a time window: under change-based publishing a service can legitimately sit unchanged for minutes. A dead link is caught by the session keep-alive instead.

`ServiceStateMachine` (Core `ServiceState/`) encodes VDI/VDE/NAMUR 2658 Blatt 4 figure 3 — which states are transient and which command may be issued from which set of states. The layers are encoded as **sets**, not ordered ranges, because layer 2 steps down to include `Unholding` while leaving `Held`/`Holding` in layer 3. It answers *scope* only; whether a command is permitted right now always comes from the live `CommandEn` mask, so a wrong entry here can only hide a command, never enable a refused one. Layer memberships were measured off the figure, not read from machine-readable text — recorded in `docs/KNOWN_GAPS.md`.

### Panel and view models (WPF)

`PeaPanelViewModel` is a Dispatcher-marshalled projection of `PeaController` with no decoding logic of its own — the single place in the plugin that touches the UI thread from a callback that might not be on it. Panel bodies are keyed off controller state (Idle / Connecting / Connected-with-services / Connected-with-none / Faulted, the last offering a Certificate Manager link when the failure is certificate-related). `Controls/StateMachineView` + `StateMachineLayout` draw the Blatt 4 machine as the per-service command surface; layout is a view concern and stays out of Core.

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

### Packaging rules (all in the `.csproj`, don't casually change)

- `<EnableDynamicLoading>true</EnableDynamicLoading>`.
- Every `Aml.*` / `MahApps.Metro*` `PackageReference` has `PrivateAssets="all"` **and** `<ExcludeAssets>runtime</ExcludeAssets>` — the host provides these; bundling them breaks loading.
- `PackageTags` must include **`AMLEditorPlugin.Net`**, without which the Plugin Manager silently never lists the plugin.
- The `CopyProjectReferencesToPackage` target bundles **every** copy-local reference, not just `Core.dll` — the whole OPC UA SDK dependency tree (BitFaster.Caching, Newtonsoft.Json, …). Unlike MtpVerification's Core, this Core has real runtime dependencies the host does not provide. **Confirmed 2026-08-07: the real editor's loader does not restore missing dependencies and hangs indefinitely on "Loading Plugins…" instead of failing loudly.** That silent hang is what this target exists to prevent.
- `{AssemblyName}.deps.json` is packed into `lib/<tfm>/` via an explicit `<None Include=…>`. There is deliberately **no `Condition`** on it: items in a static `ItemGroup` are evaluated before Build produces the file, so an `Exists()` guard silently drops it on every clean build.
- `docs/KNOWN_GAPS.md` records that the packed `deps.json` names nine runtime assemblies not bundled inside the package — read that entry before "fixing" it.
- `BaseOutputPath`/`PackageOutputPath` redirect the whole build output to `<workspace>\Plugins\Aml.Editor.Plugin.MtpControl\<Config>\<tfm>\` — three `..` segments up from `src\<Project>`, so it lands beside the sibling plugin's output (see Build & Test). They are anchored on `$(MSBuildThisFileDirectory)`, deliberately **not** `$(SolutionDir)` — that variable is only defined when MSBuild is driven by the `.sln`, so a `$(SolutionDir)`-based path silently collapses to a project-relative `build\Plugins\...` whenever the `.csproj` is built directly and the output lands somewhere different depending on how the build was invoked. `PackageOutputPath` is spelled out separately because its SDK default is `$(OutputPath)` as it stands *before* the TFM is appended, which would drop the `.nupkg` a directory above the DLL. The `deps.json` `<None Include="$(OutputPath)...">` item follows `OutputPath` automatically and still carries no `Condition`.

## Examples / fixtures

`examples/` holds 26 files — 16 distinct real vendor MTPs, ten of them in both `.aml` and `.mtp` form. `Bohrmodul_new` (5 services, 7 procedures, 447 `OPCUAItem` interfaces) is the primary fixture and the one the manual tests run against; `Stempelmodul` is the minimal case. `ExtractionMatrixTests` is the authoritative record of what each file yields — the measured numbers are asserted deliberately, including the six files that yield no services and the four `SeparatorType` files that yield services but no procedures. Those numbers record what a conformant reader legitimately produces from a non-conformant file and must **not** be "fixed" by teaching the extractor vendor dialects.

## Written record: specs, plans, design mockups

- `docs/superpowers/specs/2026-07-28-mtp-control-plugin-design.md` — the overall design and the first thing to read. Scope and non-scope, the verified extraction chain, the connection layer, the control surface and safety rules, the testing strategy, the eight implementation phases, and §11's list of decisions deliberately not taken (no mock OPC UA server, no port of GUIverse's connector, no shared plugin package). §2 records why the `Aml.Editor.PluginKit` shared-package idea was built and then parked, and why infrastructure is knowingly duplicated across repos instead.
- Nine further specs in `docs/superpowers/specs/` and twelve plans in `docs/superpowers/plans/` cover the phases individually (OPC UA connection, commands/arming, read-only panel, security UI, settings window, endpoint write-back, open-MTP-file porting, panel UI redesign, header controls). Check for a dated spec+plan pair before assuming a feature's design intent is undocumented.
- `docs/design/panel-redesign/*.html` — five rendered mockups (layout, interaction, theming, service state machine, panel state machine). `StateMachineLayout` names `state-machine.html` as the reference its box positions match, and the redesign spec's contrast tables were worked out alongside these pages.
- `.superpowers/sdd/` holds task briefs and reports from one past session; it is git-ignored and not a place to write conclusions.

## Manual Sandbox Testing

The WPF shell and everything below `IPeaConnection` — real sessions, subscriptions, certificate handling, reconnect — have **no automated coverage**. `docs/MANUAL_TEST.md` is the checklist and must be run by hand on Windows against a CODESYS Control Win V3 soft-PLC with the Bohrmodul project loaded, after any change touching the shell, the connection layer or the command path. This is called out in `docs/KNOWN_GAPS.md` as the largest single risk in the design; keep the `IPeaConnection` seam sharp so the untested surface stays small.

Known limitation of the development environment: the free CODESYS symbolic OPC UA server advertises only `None`/`None`, so the `Sign` and `SignAndEncrypt` tests detect this and skip rather than fail. Exercising those modes needs the licensed CODESYS OPC UA Server package.

For sandbox loading, the AML Editor SDK snapshot lives outside this repo at `../References/AML Foundation/Aml.Editor.Plugin.Sdk` — see that folder's `CLAUDE.md` and the sibling plugin's notes on the sandbox host's folder-picker behaviour. Point that picker at `..\Plugins\` (the workspace-level folder) to load this plugin and its sibling together, or at `..\Plugins\Aml.Editor.Plugin.MtpControl\Release\net8.0-windows7.0\` for this one alone — that folder holds the `.nupkg` and the matching DLLs side by side.

`docs/KNOWN_GAPS.md` is the record of deliberately deferred review findings (no trusted-issuer store UI, no `.pfx` password prompt, no reentrancy guard on `ConnectAsync`, `MtpContext.ModuleName` being misleading, and more). Check it before assuming a rough edge is undiscovered.

## Second Brain (Obsidian Vault)

The primary knowledge base for this project lives in an Obsidian vault. Read from here for domain, architecture and MTP/OPC UA context beyond what is in this file or `docs/`.

**Vault path:** Windows `C:\Obsidian\Obsidian` (from WSL: `/mnt/c/Obsidian/Obsidian`)

Organised by [PARA](https://fortelabs.com/blog/para/); there is **no** vault-wide root index — each folder is self-indexing. **Start with** `01 - Projects/AMLEditor Plugin - MTP Control/INDEX.md`.

Project-specific — `01 - Projects/AMLEditor Plugin - MTP Control/`:

| Note | When to read it |
|---|---|
| `INDEX.md` | Navigation hub — start here |
| `MTP Control Plugin Architecture.md` | As-built shape: Core/WPF split, `PeaController`, editor integration, packaging |
| `MTP Model Extraction.md` | The CAEX traversal chain, conformance rules, what the 16 fixtures actually contain |
| `PEA OPC UA Connection.md` | Session setup, security, certificate trust, namespace resolution, the two failure modes |
| `Service State Machine Surface.md` | Bound variables, the Blatt 4 command surface, arming and gating |
| `MTP Endpoint Write-back.md` | The two writers, repack safety rules, where each setting is scoped |
| `MTP Control Panel and Theming.md` | Panel layout, status brushes, the colour/contrast system |
| `MTP Control Testing and Gaps.md` | Build split, the xUnit suite, fixture coverage, accepted risks |

General AML Editor plugin knowledge — `02 - Areas/AMLEditor/`:

| Note | When to read it |
|---|---|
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
| `02 - Areas/OPC UA/OPC UA Fundamentals.md` | Address space, sessions, subscriptions, security — the vocabulary the connection layer uses |
| `02 - Areas/MTP/MTP Standard Overview.md` | What VDI/VDE/NAMUR 2658 covers, sheet by sheet |
| `02 - Areas/MTP/MTP and AML Mapping.md` | How MTP constructs are expressed in CAEX — the basis of the extraction chain |
| `02 - Areas/MTP/MTP Aspects.md` | The aspect model, and which aspects v1 deliberately ignores |
| `02 - Areas/MTP/PEA POL and S88 Concepts.md` | PEA/POL/S88 vocabulary and the service state model |
| `02 - Areas/MTP/Semodia MTP Platform.md` | Background on the sibling plugin's cloud API — not used here |

## Planning workflow (superpowers)

Non-trivial features go through `superpowers:brainstorming` → `superpowers:writing-plans` before implementation; the resulting dated spec/plan pairs live in `docs/superpowers/`. Follow that route rather than implementing straight from a conversation.

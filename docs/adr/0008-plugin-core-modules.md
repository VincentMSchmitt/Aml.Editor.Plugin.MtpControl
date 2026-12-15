# 8. MTP Control's Core as five modules around the base, wired by hand

## Status

Accepted (2026-12-15)

## Context

`PeaController` (783 lines) is MTP Control's God Component. It does nine jobs: loading the document, endpoint write-back and repack, connection options and credentials, the connection's lifecycle, subscriptions and value decoding, arming, gating, writes, and finding elements in the editor. It changed in 12 of the last 28 commits, and every view model reaches it, also through each other (`PeaPanelViewModel.Controller`). The per-document reset is written four times, which has already caused one defect. The open flow, the echo guard and the repack prompt sit in `PluginView`'s code-behind, where nothing is tested.

The shared base `Engineerium.Mtp` takes the files, the model, the value store, the write path, the state machine and the OPC UA connection (ADR-0002). What stays in MTP Control is its frame, its settings and credentials, the safety posture, the logs, the panel and the hand-off to the editor.

Options weighed and rejected:

- **A thin `PeaController` that delegates to new parts.** Easier to migrate, but the coordinator everything depends on grows back into a Hub-Like Dependency.
- **A dependency injection container.** About fifteen objects are built once; the interesting ones (one per load, one per connection) are made later and would need factories anyway. A missing part would fail at runtime inside the editor instead of at compile time, and the container would be one more bundled package.
- **Leaving the open flow in `PluginView`.** The review allowed it, but this effort has no manual tests, and the editor's quirks need tests.

## Decision

We will replace `PeaController` with five modules in `Aml.Editor.Plugin.MtpControl.Core`, and no controller or facade:

- **`LoadedMtp`**: what came from the file: the model, file findings, the MTP version (forced or not), the endpoint candidates and the element lookup. A new one is built on every load.
- **`PeaConnection`**: one connection to the PEA. It builds the connection options from settings and credentials (the certificate identity included), opens the base's port, and holds the value store, the write session, the identity verdict and the connection findings. Disconnecting throws it away.
- **`SafetyPosture`**: the Monitor posture or Armed, Accept this PEA, Takeover and the session watch while armed. Its method `Verdict(request)` is the posture gate. It disarms when `PeaConnection` or `LoadedMtp` announces that it is lost, closed or replaced (Observer: the module announces, the posture listens).
- **`ActionLog`** and **`AlarmLog`**: the JSON Lines files, and the list the Log tab shows.
- **`MtpFiles`**: the path between a `.mtp` file and the editor: open (file picker, preflight, unpack into the workspace, open in the editor, the echo guard, the double-load rules) and save (repack, the conflict choice). It talks to the editor through the port `IEditorHost` (open a CAEX file, save, select an element), which `PluginView` implements.

`PluginView`'s constructor is the one composition root. It creates the modules with `new` and hands each view model the parts it needs ("Pure DI"). No other class creates its own parts.

Names follow one rule: "Mtp" for the file side, "Pea" for the live side, words from the glossary, and no `-Manager`, `-Handler` or `-Service`.

The Core is organised by feature: `Files`, `Loading`, `Connection`, `Posture`, `Logs`, `Settings`. ArchUnitNET tests check that there are no cycles between these folders (and between the view-model folders), that `.Core` and `.ViewModels` never use `System.Windows`, and that `.ViewModels` never uses OPC UA or the base's adapter.

## Consequences

- Each module has one reason to change and a test seam of its own. The "reset in four places" defect cannot come back, because a load replaces `LoadedMtp` as a whole.
- The editor's quirks (`DocumentUnLoaded` after the plugin's own open, the double `ChangeAMLFilePath`) become tested rules of `MtpFiles`. `PluginView` only forwards callbacks.
- The Settings window no longer connects on its own, so it can't skip arm-on-connect; it asks `PeaConnection` like everyone else. There is one settings store.
- Every class takes its parts through its constructor, so a container could be added later without changing any class, if the composition root ever grows past about a screen.
- Today's OPC UA class `PeaConnection` moves into the base as its adapter and gets a name after its technology there, freeing the name for the plugin's module.
- A dependency rule can only be broken in a way a test reports, so the review's folder cycles can't creep back.

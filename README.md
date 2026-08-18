# Aml.Editor.Plugin.MtpControl

An AutomationML Editor plugin that connects to a live MTP-compliant Process Equipment Assembly over OPC UA and monitors or operates it from a docked panel inside the editor.

## What is an MTP / PEA?

A Module Type Package (MTP) is a standardized description (VDI/VDE/NAMUR 2658) of a Process Equipment Assembly (PEA) — a self-contained process module such as a dosing or filtration skid — that lets it be integrated into a larger plant automatically. This plugin reads the MTP's service and OPC UA endpoint definitions from an AML/AMLX document, then connects to the PEA's OPC UA server to show and drive its live state.

## Features

- Docked panel showing each service in the PEA's MTP with its live state, current/requested procedure, and operation/source mode
- OPC UA session management: connect/disconnect, certificate trust decisions (reject / accept once / trust permanently), automatic reconnect on a dropped session
- Arm/disarm gating before any command can be issued, plus per-service command surface driven by the VDI/VDE/NAMUR 2658 Blatt 4 state machine
- Endpoint write-back: update the OPC UA endpoint recorded in the MTP and save the change back into the container or the editor's live document
- Two acquisition routes: open an `.mtp` file directly, or follow whatever `.aml`/`.amlx` document the editor already has open
- Theming that follows the host editor's MahApps/ControlzEx theme

## Prerequisites

- .NET SDK 10.0.302 (pinned by `global.json`)
- AML Editor 6.4 or newer
- Windows (the plugin shell is WPF, `net8.0-windows7.0`)

## Build

```
dotnet build src/Aml.Editor.Plugin.MtpControl -c Release
```

Always build `Release` — the AML Editor's plugin source directory is pointed at a shared output folder, and a `Debug` build sitting next to a `Release` one gives the Plugin Manager two packages of the same plugin to choose between.

## Install

Point the AML Editor's plugin source directory at the workspace-level `Plugins/` folder (one level above this repo). The build above writes the package to `Plugins/Aml.Editor.Plugin.MtpControl/Release/net8.0-windows7.0/`, alongside the sibling MTP Verification plugin's own output; the editor's plugin source directory needs to be set to `Plugins/` only once.

## Test

```
dotnet test tests/Aml.Editor.Plugin.MtpControl.Core.Tests
```

The suite covers `Aml.Editor.Plugin.MtpControl.Core` — MTP extraction, OPC UA node resolution, the PEA controller and state machine, endpoint read/write, settings. A handful of tests require a reachable OPC UA server and are skipped unless `MTPCONTROL_TEST_ENDPOINT` is set; the WPF shell itself has no automated coverage and is exercised through the manual checklist in `docs/manual-test.md`.

## Repository layout

```
src/Aml.Editor.Plugin.MtpControl        WPF plugin shell (net8.0-windows7.0)
  Views/                                 Windows and the dockable plugin surface
  Controls/                              Reusable UserControls and their layout logic
  ViewModels/  Commands/  Converters/  Behaviors/  Theming/  Trust/  Credentials/
  Assets/                                Packed images; pack:// URIs depend on this path
src/Aml.Editor.Plugin.MtpControl.Core   Platform-agnostic logic: MTP extraction, OPC UA
                                         connection, PEA controller, state machine (net8.0)
tests/Aml.Editor.Plugin.MtpControl.Core.Tests   xUnit tests for Core (net8.0)
docs/                                   Manual test checklist, known gaps
```

`Views/` holds every top-level surface — the four `MetroWindow`s and `PluginView`, the
`PluginViewBase` the editor docks. `Controls/` holds reusable `UserControl`s together with the
non-view helpers that serve them, which is why `StateMachineView.xaml` sits there rather than in
`Views/`: it is a widget embedded in `PluginView`, not a screen, and it is paired with
`StateMachineLayout.cs`. Moving it would break `PluginView.xaml`'s `xmlns:controls` and separate
the control from its layout.

Root convention files: `.editorconfig`, `.gitattributes`, `Directory.Build.props`, `Directory.Build.targets`, `Directory.Packages.props`, `global.json`.

## Screenshots

<!-- None captured yet. -->

## License

MIT — see [LICENSE](LICENSE).

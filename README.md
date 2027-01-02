# Aml.Editor.Plugin.MtpControl

An AutomationML Editor plugin that connects to a live MTP-compliant Process Equipment Assembly over OPC UA and monitors or operates it from a docked panel inside the editor.

## What is an MTP / PEA?

A Module Type Package (MTP) is a standardized description (VDI/VDE/NAMUR 2658) of a Process Equipment Assembly (PEA) — a self-contained process module such as a dosing or filtration skid — that lets it be integrated into a larger plant automatically. This plugin reads the MTP's service and OPC UA endpoint definitions from an AML/AMLX document, then connects to the PEA's OPC UA server to show and drive its live state.

## Features

- Docked panel showing each service in the PEA's MTP with its live state, current/requested procedure, and operation/source mode
- Reads MTP 1.1 (VDI/VDE/NAMUR 2658) and MTP 2.0 files: the version is detected from the manifest declaration (or inferred from the file's structure), shown as a flair in the panel footer, and can be overridden per document; any other declared version is refused with an explanation
- OPC UA session management: connect/disconnect, certificate trust decisions (reject / accept once / trust permanently), automatic reconnect on a dropped session
- Arm/disarm gating before any command can be issued, plus per-service command surface driven by the VDI/VDE/NAMUR 2658 Blatt 4 state machine
- Endpoint write-back: update the OPC UA endpoint recorded in the MTP and save the change back into the container or the editor's live document
- Two acquisition routes: open an `.mtp` file directly, or follow whatever `.aml`/`.amlx` document the editor already has open
- Theming that follows the host editor's MahApps/ControlzEx theme

## Prerequisites

- .NET SDK 10.0.400 (pinned by `global.json`)
- AML Editor 6.4 or newer
- Windows (the plugin shell is WPF, `net8.0-windows7.0`)

## Build

```
dotnet build src/Aml.Editor.Plugin.MtpControl -c Release
```

Always build `Release` — the AML Editor's plugin source directory is pointed at a shared output folder, and a `Debug` build sitting next to a `Release` one gives the Plugin Manager two packages of the same plugin to choose between.

## Install

Point the AML Editor's plugin source directory (Plugin Manager → Settings) at the workspace-level `Plugins/` folder, one level above this repo, once. The build above writes the package `Aml.Editor.Plugin.MtpControl.<version>.nupkg` flat into `Plugins/` — the Plugin Manager reads that folder as a NuGet feed and does not search subfolders — and the DLL with its bundled dependencies into `Plugins/Aml.Editor.Plugin.MtpControl/Release/net8.0-windows7.0/`, next to the sibling plugins' output. Install the package from the Plugin Manager and check the About window shows the version you built: the editor only picks up a package whose version changed.

## Troubleshooting

- **"… is answered by an OPC UA Local Discovery Server" when connecting to `opc.tcp://localhost:4840`.** If the OPC Foundation Local Discovery Server (`UALDS` service, installed with Siemens TIA Portal) is running, it also listens on port 4840, on IPv4 and IPv6. Windows resolves `localhost` to `::1` first, so with a PLC that listens on IPv4 only (CODESYS Control Win V3 does) the plugin reaches the discovery server instead, which refuses to open a session. Use `opc.tcp://127.0.0.1:4840` in Settings, or stop the `UALDS` service. Versions before 1.1.1 report `BadSecureChannelClosed` instead.

## Test

```
dotnet test --project tests/Aml.Editor.Plugin.MtpControl.Core.Tests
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

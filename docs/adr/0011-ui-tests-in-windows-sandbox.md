# 11. UI tests in the real editor, inside Windows Sandbox

## Status

Accepted (2026-12-15)

## Context

MTP Control 2.0.0 has no manual tests any more (ADR-0005). `docs/manual-test.md` holds points that only the real AutomationML Editor shows: the toolbar button and the PlugIns menu, opening an MTP with the echo guard, Show in AML tree, save and repack with the conflict choice, the settings window, the editor's theme switch, the dock width and the panel's look. Prove-it, the agents' step that runs a change in the real software before and after, needs the same.

Facts that shape the choice:

- vDOS is the only machine that builds and tests. Everything that reaches it over SSH, agents and Rex included, runs in Windows session 0, which has no desktop; UI Automation cannot work there.
- The editor keeps all its state per Windows user (licence, `PlugIns6`, `PlugInManager6.xml`, layout, recent files), and no setting or argument moves it. It loads only the plugins listed in `PlugInManager6.xml`, each by `IsInstalled` and the absolute path of its DLL. It opens a file given as its first argument. The free edition caps a file at 100 internal elements and 40 classes; the full scenarios need a licence file.
- Image snapshots (Verify.Xaml) render in software in a hidden window, so they do not show the docked look and differ between Windows versions.
- WinAppDriver is abandoned and the Appium Windows Driver archived. FlaUI drives Windows UI Automation from C#, attaches to a running process, finds controls by `AutomationId` and runs inside xUnit v3.

Options weighed and rejected:

- **A Windows VM in Hyper-V.** Runs at any time without the user's desktop, but needs its own Windows licence and setup; free developer VMs ended in October 2024.
- **The user's own session, with the editor profile backed up and restored.** Cheap, but windows appear while the user works, it touches the user's own profile, and it cannot run while the user's editor is open.
- **A second Windows account.** A clean profile, but Windows 11 Pro allows one active session at a time.
- **Driving the Plugin Manager window to install.** The real install path, but slow and brittle.

## Decision

We will test the WPF side in three layers:

- **Many view-model and Core tests** (xUnit v3) with fakes for `IOperatorPrompts`, `IUiThread` and `IEditorHost`, and the base's fake port with `FakeTimeProvider`.
- **Few UI tests in the real editor against the simulated PEA**, with FlaUI, one per point of `docs/manual-test.md` that needs the editor. They check structure (a control exists, its text, whether it is enabled, its badges) and save screenshots as evidence. There are no image snapshot tests. Every interactive control has an explicit `AutomationId` of the form `<Part>.<Element>`.
- **Dependency rules** with ArchUnitNET (ADR-0008).

UI tests and prove-it run in **Windows Sandbox** on vDOS. A scheduled task in the user's session starts it from a `.wsb` file. The sandbox maps the editor's folder, the Release package, the `simulated-pea` tool and the user's licence file read-only, and a results folder writable. Its logon command sets up a fresh editor profile, installs the plugin, starts `simulated-pea` with a scenario, runs the FlaUI tests or the prove-it driver, and closes.

The plugin is installed from the Release `.nupkg`, the package that ships: its `lib` folder is unpacked into `PlugIns6\<Id>.<Version>\` and the matching entry is written into `PlugInManager6.xml`, the way the editor's own installer lays it out. The editor is started with the scenario's MTP file as its argument.

UI tests and prove-it share **page objects**, one C# class per panel part (`HeaderPage`, `ServicesTab`, `FindingsTab` …) that hides the `AutomationId`s. Prove-it drives them through a small driver console (`open`, `connect`, `arm`, `start <service>`, `screenshot <name>`), so an agent runs the same steps before and after a change and attaches the screenshots. The prove-it recipe outside the repository names the steps.

## Consequences

- Every run starts from a clean editor profile; nothing is backed up or restored, and the user's own editor is never touched.
- Windows Sandbox is part of Windows 11 Pro and needs no licence of its own; it must be switched on once (a restart). Only one sandbox runs at a time, and a run needs vDOS unlocked, with the sandbox window on the user's desktop.
- Each run brings in the editor, the .NET runtime and the plugin through mapped folders, which makes a run slower to start.
- Using the user's own editor licence in the sandbox stays within a per-user licence; AutomationML's terms of use are not published yet.
- The first acceptance criterion of the work is one FlaUI run of the editor in the sandbox, started by an agent. If the sandbox cannot do it, the work stops and the user decides how to go on; a VM is not part of this effort.
- Testing the package as it ships also catches a missing `.deps.json`, which makes the editor skip the plugin without a message.
- The test projects and the driver stay out of the plugin package; the Release build's package check covers them.

# 9. View models in a project of their own, without WPF

## Status

Accepted (2026-12-15)

## Context

MTP Control uses Model-View-ViewModel (MVVM) in name, but breaks its rule that the view model never reaches toward the view. `PeaPanelViewModel` (737 lines) takes a `Dispatcher`, uses `Application.Current`, brushes and `MessageBox`, and creates `PeaController`, the OPC UA connection, the Windows credential store and a settings store itself. `SettingsWindowViewModel` calls `MessageBox` too. No view model has a test, because they all live in the WPF project and cannot be built without their real dependencies. Every value change refreshes the whole panel through a blocking `Dispatcher.Invoke`. The commands and the view-model base class are hand-written copies shared with two other plugins, and `RelayCommand` has no error handling.

The 2.0.0 panel grows to a header, six tabs, a status line, faceplates and parameter editors, and there are no manual tests any more.

Options weighed and rejected:

- **Keeping the view models in the WPF project, only adding a prompt interface.** One project fewer, but nothing except review keeps `System.Windows` out of them.
- **Naming the projects after MVVM (`.Views`, `.Model`).** The plugin project's name is its package identity in the Plugin Manager, its installed folder and its log folder; renaming it would install 2.0.0 beside 1.1.0. `.Model` would suggest the domain model lives there, but it lives in the base.
- **Keeping the hand-written commands.** They are copied across plugins and lack error handling.

## Decision

We will put the view models in their own project, `Aml.Editor.Plugin.MtpControl.ViewModels` (`net10.0`, no WPF reference), so the compiler forbids `System.Windows` in them:

- **MVVM roles.** View: the plugin project `Aml.Editor.Plugin.MtpControl` (plugin frame, composition root, editor adapter, XAML, converters, WPF dialogs). ViewModel: `.ViewModels`. Model: `.Core` and the base. Both existing projects keep their names.
- **Projections.** The pure functions that shape model data for the header, the status line and the six tabs (Services, Equipment, Alarms, Findings, PEA, Log) live in `.ViewModels`, one folder per panel part, together with the Seen state of findings.
- **Colours** are a named state, `StatusTone`, that a WPF converter turns into a `StatusBrushes` brush.
- **Threading** goes through an injected `IUiThread`; tests pass one that runs at once. The value store reports which data assembly changed, and only the affected rows update.
- **Dialogs** go through one port, `IOperatorPrompts`: confirm a write (with old → new), Accept this PEA, Disconnect anyway, the repack conflict, the file picker and notices. The WPF project implements it; tests fake it. No `MessageBox` call is left outside it.
- **CommunityToolkit.Mvvm** (8.4.2 when decided) replaces the hand-written `ViewModelBase`, `RelayCommand`, `RelayCommandOfT` and `AsyncRelayCommand`.

## Consequences

- View models are tested with xUnit v3 and fakes, without a window, a dispatcher or a server; asynchronous commands are awaited through `ExecutionTask`.
- The panel no longer blocks the OPC UA thread on every value change, and the cost of an update follows what changed, not the size of the PEA.
- The plugin package carries one more assembly (`.ViewModels`) and one more package (CommunityToolkit.Mvvm).
- What the view really looks like and the binding between XAML and view model are covered by the UI tests in the real editor (ADR-0011).

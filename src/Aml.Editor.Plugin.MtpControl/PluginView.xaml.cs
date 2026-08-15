using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Aml.Editor.Plugin.Contracts;
using Aml.Editor.Plugin.Contracts.Commanding;
using Aml.Editor.Plugin.WPFBase;
using Aml.Editor.Plugin.MtpControl.Core.Containers;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Settings;
using Aml.Editor.Plugin.MtpControl.ViewModels;
using Aml.Engine.CAEX;
using Microsoft.Win32;

namespace Aml.Editor.Plugin.MtpControl;

/// <summary>
/// The docked read-only panel (design spec §2.5). No MEF <c>[Export]</c> attribute — matching the
/// sibling MtpVerification plugin's proven convention; see this plan's "Established facts".
/// </summary>
public partial class PluginView : PluginViewBase, INotifyAMLDocumentLoad, INotifyAMLDocumentSaved,
    IEditorCommanding, ISupportsThemes, IToolBarIntegration, ISupportsSelection
{
    private readonly PeaPanelViewModel _viewModel;

    /// <summary>The container picked via <see cref="OpenMtpFile_Click"/>, remembered until the
    /// editor confirms it opened (or the document changes to something else) — mirrors
    /// MtpVerification's <c>MtpPluginController._containerPath</c>.</summary>
    private string? _pendingContainerPath;

    /// <summary>The temp copy of a container's embedded AML currently handed to the editor, if
    /// any (a bare .aml is opened in place and never recorded here). Deleted once the editor
    /// stops showing it — see <see cref="TempAmlWorkspace"/>.</summary>
    private string? _extractedAmlPath;

    /// <summary>The path last handed to <c>OpenCAEXFile</c> by this plugin itself. The editor's own
    /// <see cref="ChangeAMLFilePath"/> callback echoes this path back when the open succeeds — that
    /// echo must not be mistaken for the user switching to an unrelated document.</summary>
    private string? _lastOpenedAmlPath;

    /// <summary>Set immediately before a self-triggered <c>OpenCAEXFile</c> call (in
    /// <see cref="OpenMtpFile"/>) and consumed by whichever of <see cref="DocumentUnLoaded"/> or
    /// <see cref="ChangeAMLFilePath"/> the host calls first afterward. Confirmed against the real
    /// AML Editor — distinct from the open-source sandbox host this plugin was otherwise built
    /// against — that a plugin-triggered <c>OpenCAEXFile</c> call is followed by a
    /// <see cref="DocumentUnLoaded"/> call as a side effect of the host's own document-swap
    /// machinery, not necessarily by <see cref="ChangeAMLFilePath"/>. Without this guard, that
    /// <see cref="DocumentUnLoaded"/> call is indistinguishable from a genuine close and would
    /// wipe the just-opened container (and disconnect the panel) before the panel ever gets a
    /// chance to populate. Mirrors MtpVerification's <c>MtpPluginController._awaitingOwnEditorEcho</c>.
    /// The <see cref="DocumentUnLoaded"/> check is additionally bounded by
    /// <c>_lastOpenedAmlPath is not null</c>, so a flag left set after <see cref="ChangeAMLFilePath"/>'s
    /// else branch clears <see cref="_lastOpenedAmlPath"/> for an unrelated document can never swallow
    /// a later, genuinely unrelated close.</summary>
    private bool _awaitingOwnEditorEcho;

    /// <summary>Captured by <see cref="DocumentLoaded"/> and consumed by the next
    /// <see cref="ChangeAMLFilePath"/> call — the host calls <c>DocumentLoaded</c> then
    /// <c>ChangeAMLFilePath</c> in that order (see <c>ActiveDocumentViewModel.PropagateFileOpenEventToPlugins</c>
    /// in the sandbox host), so this hands the editor's live <see cref="CAEXDocument"/> instance
    /// straight into <see cref="PeaPanelViewModel.OnDocumentPathChanged"/> instead of letting it be
    /// discarded and re-parsed from disk (parent design spec §6.1 "one document, not two").</summary>
    private CAEXDocument? _pendingLiveDocument;

    /// <summary>Backs the "Open MTP file" menu command — gated on <see cref="PluginViewBase.IsActive"/>
    /// (via <see cref="ActivateCommandExecute"/>/<see cref="TerminateCommandExecute"/>) the same way
    /// MtpVerificationPlugin gates its own menu commands on its controller's <c>IsActive</c>.</summary>
    private readonly Aml.Editor.Plugin.MtpControl.Commands.RelayCommand _openMtpFileCommand;

    /// <summary>Backs the "Settings" menu command — see <see cref="_openMtpFileCommand"/>.</summary>
    private readonly Aml.Editor.Plugin.MtpControl.Commands.RelayCommand _settingsCommand;

    /// <summary>Set by <see cref="ServiceRow_PreviewDown"/> when the mouse-<em>down</em> that opens
    /// this click reports <c>ClickCount == 2</c>, and consumed (and always reset) by the next
    /// <see cref="ServiceRow_Click"/>. <c>ClickCount</c> is unambiguously carried on the down event;
    /// on the up event it depends on the <c>MouseDevice</c> propagating the field, which is not safe
    /// to assume — both reference plugins in this workspace bind their row gesture to Down for
    /// exactly that reason. The up handler stays where it is (changing it would change single-click
    /// behaviour), so this flag is the belt to its braces.</summary>
    private bool _serviceRowDoubleClickPending;

    /// <summary>The <c>RefId</c> the previous single click acted on. The first click of a pair
    /// toggles the row, which raises <c>ExpandRequested</c> → <c>ExpandIntoViewBehavior.BringIntoView</c>
    /// → a deferred <c>ScrollToVerticalOffset</c> that moves the clicked row to the top of the
    /// viewport — in the gap *before* the second click. The second mouse-up is therefore delivered
    /// to whatever row is under the cursor by then, which is usually not the one the user aimed at,
    /// so the jump resolves this remembered id rather than the sender's row.</summary>
    private string? _lastClickedServiceRefId;

    /// <summary>Backs <see cref="ToolBarCommands"/> — built once in the constructor because the
    /// host reads the property whenever it rebuilds the toolbar, and a fresh list each time would
    /// hand it new <see cref="PluginCommand"/> instances with no <c>CanExecute</c> subscribers.</summary>
    private readonly List<PluginCommand> _toolBarCommands;

    public PluginView()
    {
        InitializeComponent();
        DisplayName = "MTP Control";
        IsReactive = true;

        // The resolver has to be this control's own TryFindResource, not the application's:
        // ApplyTheme writes StatusBrushes into this control's Resources, and a state box asking
        // Application.Current for "State.Active.Brush" gets nothing and paints transparent.
        _viewModel = new PeaPanelViewModel(Dispatcher, key => TryFindResource(key) as System.Windows.Media.Brush);
        DataContext = _viewModel;

        var scrollBehavior = new Behaviors.ExpandIntoViewBehavior(ServiceScroller, ServiceList);
        _viewModel.ExpandRequested += (_, refId) => scrollBehavior.BringIntoView(refId);
        _viewModel.SelectInTreeRequested += (_, refId) => SelectServiceInEditor(refId);

        _openMtpFileCommand = new Aml.Editor.Plugin.MtpControl.Commands.RelayCommand(OpenMtpFile, () => IsActive);
        _settingsCommand = new Aml.Editor.Plugin.MtpControl.Commands.RelayCommand(() => OpenSettings(), () => IsActive);

        // Menu entry mirroring the sibling MtpVerification plugin's own "Open MTP file" command
        // (Aml.Editor.Plugin.MtpVerification's MtpVerificationPlugin.cs) — reachable from the
        // editor's PlugIns menu in addition to this panel's own toolbar button, both driving the
        // same OpenMtpFile() logic. Only enabled once the plugin is activated, same as
        // MtpVerification gates its equivalent menu commands.
        commands.Add(new PluginCommand
        {
            CommandName = "Open MTP file",
            CommandToolTip = "Open an MTP container or AML file and load it into the editor",
            Command = _openMtpFileCommand
        });

        // Menu entry mirroring the sibling MtpVerification plugin's own "Settings" command —
        // reachable from the editor's PlugIns menu in addition to this panel's toolbar button,
        // both driving the same OpenSettings() logic. Only enabled once the plugin is activated.
        commands.Add(new PluginCommand
        {
            CommandName = "Settings",
            CommandToolTip = "Configure connection, security, identity and other plugin settings",
            Command = _settingsCommand
        });

        commands.Add(new PluginCommand
        {
            CommandName = "About",
            CommandToolTip = "About MTP Control",
            Command = new Aml.Editor.Plugin.MtpControl.Commands.RelayCommand(OpenAbout)
        });

        // The editor toolbar entry, mirroring the sibling MtpVerification plugin's own toolbar
        // integration (MtpVerificationPlugin.cs): same command instance as the PlugIns-menu entry
        // above, just surfaced as a button with an icon. CommandButtonContent is the host's
        // fallback when CommandIcon fails to resolve.
        _toolBarCommands = new List<PluginCommand>
        {
            new PluginCommand
            {
                CommandName = "Open MTP file",
                CommandToolTip = "Open an MTP container or AML file and load it into the editor",
                CommandButtonContent = new System.Windows.Controls.TextBlock { Text = "Open MTP file" },
                Command = _openMtpFileCommand,
                CommandIcon = LoadIcon("Open_MTP.png")
            }
        };

        ApplyTheme();
    }

    /// <summary>Base sets <see cref="PluginViewBase.IsActive"/> to <c>true</c>; the menu commands'
    /// <c>CanExecute</c> reads that flag, so they need telling it changed.</summary>
    protected override void ActivateCommandExecute(object parameter)
    {
        base.ActivateCommandExecute(parameter);
        TempAmlWorkspace.SweepOrphanedSessions();
        _openMtpFileCommand.RaiseCanExecuteChanged();
        _settingsCommand.RaiseCanExecuteChanged();
    }

    /// <summary>Mirrors <see cref="ActivateCommandExecute"/> for deactivation.</summary>
    protected override void TerminateCommandExecute(object parameter)
    {
        base.TerminateCommandExecute(parameter);
        DiscardExtractedAml();
        TempAmlWorkspace.CleanupSession();
        _openMtpFileCommand.RaiseCanExecuteChanged();
        _settingsCommand.RaiseCanExecuteChanged();
    }

    /// <summary>
    /// Loads a bundled toolbar icon PNG by pack URI — the same pattern AboutWindow.xaml already
    /// uses for Plugin.png/Hochschule_Pforzheim.png, just invoked from code instead of
    /// XAML, and the same approach the sibling MtpVerification plugin uses for its own toolbar
    /// icons. <see cref="PluginCommand.CommandIcon"/> (Aml.Editor.Plugin.Contract 4.3.0) is
    /// declared as <see cref="BitmapImage"/> specifically, not the more general
    /// <c>ImageSource</c>, so the Aml.Skins Icons.xaml entries (all <c>DrawingImage</c>) cannot be
    /// used here — hence a pre-rendered PNG bundled with the plugin (Assets/Open_MTP.png, picked
    /// up by the existing "Assets\*.png" Resource glob in the csproj). Returns <c>null</c> rather
    /// than throwing if pack-URI resolution fails at runtime, so a bad asset degrades one toolbar
    /// button (the host falls back to <c>CommandButtonContent</c>) instead of taking down the
    /// whole panel's construction.
    /// </summary>
    private static BitmapImage? LoadIcon(string assetFileName)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(
                $"pack://application:,,,/Aml.Editor.Plugin.MtpControl;component/Assets/{assetFileName}");
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public List<PluginCommand> ToolBarCommands => _toolBarCommands;

    public override bool CanClose => true;

    public override string PackageName => "Aml.Editor.Plugin.MtpControl";

    public override DockPositionEnum InitialDockPosition => DockPositionEnum.DockRight;

    public CommandExecution EditorCommand { get; set; } = null!;

    /// <summary>
    /// <c>ISupportsSelection</c>. The host subscribes on activation and selects the element in its
    /// own tree. It compares <c>e.SelectedElement.CAEXDocument()</c> against the document it is
    /// showing and drops a mismatch **in silence**, which is why availability is decided before the
    /// gesture is offered rather than after (spec 2026-08-15 §1, §6).
    /// </summary>
    public event EventHandler<SelectionEventArgs>? Selected;

    /// <summary>Raises <see cref="Selected"/> for a service row, if its element can be resolved.
    /// A null <see cref="Selected"/> (no host subscribed — the sandbox, a unit run) makes this a
    /// no-op, which is the correct behaviour, not a swallowed error.</summary>
    private void SelectServiceInEditor(string refId)
    {
        if (_viewModel.TryGetServiceElement(refId) is not { } element) return;

        Selected?.Invoke(this, new ExtendedSelectionEventArgs(element) { Select = true, Expand = true });
    }

    public override void ChangeAMLFilePath(string amlFilePath)
    {
        MtpSource source;
        if (_pendingContainerPath is not null &&
            string.Equals(amlFilePath, _lastOpenedAmlPath, StringComparison.OrdinalIgnoreCase))
        {
            source = new MtpSource.Container(_pendingContainerPath);
            // Deliberately NOT clearing _pendingContainerPath/_lastOpenedAmlPath here: the host calls
            // ChangeAMLFilePath twice per open (once via PublishAutomationMLFileAndObject, once
            // directly), and the second call for the same path must still match as a Container. They
            // are cleared only when a genuinely different path arrives (the else branch below) or on
            // DocumentUnLoaded.

            // This call is the recognized echo of our own OpenCAEXFile — consume the flag now.
            // Left untouched in the else branch below: if this ChangeAMLFilePath call is for a
            // genuinely different document, our own open's echo may still be an unconsumed
            // DocumentUnLoaded arriving later, and the flag must survive to guard it — clearing
            // unconditionally here would unguard that later call and reintroduce the exact race
            // this field exists to prevent.
            _awaitingOwnEditorEcho = false;
        }
        else
        {
            _pendingContainerPath = null;
            _lastOpenedAmlPath = null;
            // The editor moved on; our copy of the previous container's AML is dead weight now.
            if (!string.Equals(amlFilePath, _extractedAmlPath, StringComparison.OrdinalIgnoreCase))
                DiscardExtractedAml();
            source = new MtpSource.EditorDocument(amlFilePath);
        }

        var liveDocument = _pendingLiveDocument;
        _pendingLiveDocument = null;

        _viewModel.OnDocumentPathChanged(amlFilePath, source, liveDocument);
    }

    public override void ChangeSelectedObject(CAEXBasicObject selectedObject) { }

    public override void PublishAutomationMLFileAndObject(string amlFilePath, CAEXBasicObject selectedObject) =>
        ChangeAMLFilePath(amlFilePath);

    /// <summary>Unused — DocumentUnLoaded is the hook this plugin actually needs, matching
    /// MtpVerificationPlugin's own established pattern for this same unused member.</summary>
#pragma warning disable CS0067 // required by INotifyAMLDocumentLoad; this plugin never raises it
    public event EventHandler<CAEXDocument>? IsDocumentLoaded;
#pragma warning restore CS0067

    public void DocumentLoaded(CAEXDocument document) => _pendingLiveDocument = document;

    public void DocumentUnLoaded()
    {
        // The real AML Editor fires this as a side effect of its own document-swap machinery
        // immediately after our own OpenCAEXFile call returns — not only on a genuine
        // user-driven close. The first DocumentUnLoaded right after our own open is that noise,
        // not "the user closed everything" — swallow it instead of wiping the container we just
        // set and disconnecting the panel.
        if (_awaitingOwnEditorEcho && _lastOpenedAmlPath is not null)
        {
            _awaitingOwnEditorEcho = false;
            return;
        }

        _pendingContainerPath = null;
        _lastOpenedAmlPath = null;
        DiscardExtractedAml();
        _viewModel.OnDocumentClosed();
    }

    public void DocumentSaved(string path) => _viewModel.OnDocumentSaved(path);

    public void ApplicationClose()
    {
        DiscardExtractedAml();
        TempAmlWorkspace.CleanupSession();
    }

    /// <summary>Deletes the temp copy currently handed to the editor, if there is one. Safe to
    /// call repeatedly, and a no-op for a bare .aml opened in place — see
    /// <see cref="TempAmlWorkspace.TryDelete"/>.</summary>
    private void DiscardExtractedAml()
    {
        TempAmlWorkspace.TryDelete(_extractedAmlPath);
        _extractedAmlPath = null;
    }

    /// <summary>The Idle body's "Open an MTP or AMLX file" link (spec §7). The panel's own
    /// toolbar button is gone, so this, the editor menu command and the editor toolbar button
    /// (<see cref="ToolBarCommands"/>) are the ways in.</summary>
    private void OpenMtpFile_Click(object sender, RoutedEventArgs e) => OpenMtpFile();

    /// <summary>Shared by the Idle body's link and the "Open MTP file" menu and editor-toolbar
    /// commands registered in the constructor — all just different entry points into the same
    /// picker.</summary>
    private void OpenMtpFile()
    {
        var dlg = new OpenFileDialog
        {
            Filter = "MTP or AML file (*.mtp;*.amlx;*.aml)|*.mtp;*.amlx;*.aml",
            Title = "Open MTP file"
        };
        if (dlg.ShowDialog() != true) return;

        var preflight = new LocalPreflightValidator().Validate(dlg.FileName);
        if (preflight.HasBlockingErrors)
        {
            var joined = string.Join("; ", preflight.Diagnostics.Where(d => d.Blocking).Select(d => d.Message));
            MessageBox.Show($"Could not open container: {joined}", "Open MTP file",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        // Not blocking at the preflight level — the reader defers to a real parse for this —
        // but there is nothing to extract or hand to the editor without it, so this refuses it
        // explicitly rather than silently doing nothing.
        var noAmlEntry = preflight.Diagnostics.FirstOrDefault(d => d.Code == LocalPreflightValidator.NoAmlEntryCode);
        if (noAmlEntry is not null)
        {
            MessageBox.Show($"Could not open container: {noAmlEntry.Message}",
                "Open MTP file", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var reader = new MtpContainerReader();

        // A full parse before anything is extracted or remembered: preflight only checks the
        // ZIP/entry shape, not whether the embedded (or bare) AML is actually well-formed.
        try
        {
            reader.Read(dlg.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open container: {ex.Message}", "Open MTP file",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        string amlPath;
        // Whatever happens below, the copy from the previous open stops being the editor's
        // document — drop it before making another one.
        DiscardExtractedAml();
        try
        {
            amlPath = reader.IsBareAmlFile(dlg.FileName) ? dlg.FileName : reader.ExtractEmbeddedAml(dlg.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open container: {ex.Message}", "Open MTP file",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (!reader.IsBareAmlFile(dlg.FileName)) _extractedAmlPath = amlPath;

        _pendingContainerPath = dlg.FileName;
        _lastOpenedAmlPath = amlPath; // set before OpenCAEXFile: the echo can land re-entrantly
        _awaitingOwnEditorEcho = true; // same reasoning — see the field's doc comment

        if (this.OpenCAEXFile(amlPath, out var args)) return;

        _pendingContainerPath = null;
        _lastOpenedAmlPath = null;
        _awaitingOwnEditorEcho = false;
        DiscardExtractedAml(); // the editor never took it, so nothing can be holding it open
        if (!args.Cancelled)
            MessageBox.Show("The editor did not open the file.", "Open MTP file",
                MessageBoxButton.OK, MessageBoxImage.Error);
    }

    /// <summary>Records a double-click on the mouse-down event, where <c>ClickCount</c> is
    /// reliable. Deliberately does nothing else: the toggle stays on the up event.</summary>
    private void ServiceRow_PreviewDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) _serviceRowDoubleClickPending = true;
    }

    /// <summary>
    /// Single click toggles the row (spec §2.2). A double-click *skips* the second toggle and jumps
    /// to the element instead: the first click of the pair has already toggled the row, so toggling
    /// again would visibly collapse and reopen it under the cursor. With the setting off, a
    /// double-click is just two ordinary toggles, exactly as before this feature.
    /// <para>Three hazards are handled here. (1) The jump goes through the row's own
    /// <c>SelectInTreeCommand</c>, not <see cref="SelectServiceInEditor"/> directly, so this gesture
    /// and the context menu share one availability gate and cannot diverge — calling the private
    /// method would raise <c>Selected</c> even when the panel holds its own re-parse, which the host
    /// drops in silence (spec §6). (2) <c>ClickCount</c> on the *up* event is not guaranteed, hence
    /// <see cref="_serviceRowDoubleClickPending"/>. (3) The list can scroll between the two clicks,
    /// hence <see cref="_lastClickedServiceRefId"/>.</para>
    /// </summary>
    private void ServiceRow_Click(object sender, MouseButtonEventArgs e)
    {
        var wasDoubleClick = _serviceRowDoubleClickPending || e.ClickCount == 2;
        _serviceRowDoubleClickPending = false; // consumed on every path, so it can never leak forward

        if (sender is not FrameworkElement { DataContext: ServiceRowViewModel row }) return;

        if (wasDoubleClick && _viewModel.SelectInTreeOnDoubleClick)
        {
            // Resolve the row the *first* click acted on; the sender is only the fallback for a
            // double-click with no remembered first click (a stray ClickCount == 2 on the first
            // mouse-up this panel ever sees).
            var target = _lastClickedServiceRefId is { } refId
                ? _viewModel.Services.FirstOrDefault(r => r.RefId == refId) ?? row
                : row;

            if (target.SelectInTreeCommand.CanExecute(null)) target.SelectInTreeCommand.Execute(null);
            return;
        }

        _lastClickedServiceRefId = row.RefId;
        _viewModel.ToggleExpanded(row);
    }

    /// <summary>The header's Settings button — see <see cref="OpenSettings"/>.</summary>
    private void SettingsButton_Click(object sender, RoutedEventArgs e) => OpenSettings();

    /// <summary>The Faulted body's Certificate Manager link (spec §7). A rejected or untrusted
    /// server certificate is the one connection failure an operator can resolve from inside this
    /// plugin, so it opens Settings already on the tab that resolves it.</summary>
    private void OpenCertificateManager_Click(object sender, RoutedEventArgs e) =>
        OpenSettings(selectCertificatesTab: true);

    /// <summary>Entry point for the "Settings" menu command registered in the constructor and for
    /// the Certificate Manager link.</summary>
    private void OpenSettings(bool selectCertificatesTab = false)
    {
        var declared = _viewModel.DeclaredEndpoint;
        if (declared is null)
        {
            MessageBox.Show(
                "Load a document with a declared endpoint before opening Settings.",
                "Settings", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        // The session-effective value (declared + any active override), shown to the user; the
        // comparison baseline passed separately below (declared) is what Apply-to-MTP gates on.
        var initialEndpointUrl = _viewModel.CurrentEndpoint?.Url ?? declared.Url;

        var settingsPath = SettingsPath.InRoamingAppData("Aml.Editor.Plugin.MtpControl");
        var store = new JsonSettingsStore<PluginSettings>(settingsPath);
        var viewModel = new SettingsWindowViewModel(
            store, _viewModel.Controller, declared, initialEndpointUrl, _viewModel.SessionName,
            _viewModel.ApplicationName, _viewModel.SessionTimeoutSeconds, () => _viewModel.LastSavedManifestPath,
            _viewModel.ClearLastSavedManifestPath);
        var main = Application.Current?.MainWindow;
        var window = new SettingsWindow(viewModel)
        {
            Owner = main is { IsLoaded: true } ? main : null
        };
        if (selectCertificatesTab) window.SelectCertificatesTab();
        window.Closed += (_, _) =>
        {
            if (!viewModel.Saved) return;
            _viewModel.SessionName = viewModel.SessionName;
            _viewModel.ApplicationName = viewModel.ApplicationName;
            _viewModel.SessionTimeoutSeconds = viewModel.SessionTimeoutSeconds;
            _viewModel.EndpointUrlOverride = viewModel.EndpointUrl;
        };
        window.Show();
    }

    private void OpenAbout()
    {
        var main = Application.Current?.MainWindow;
        new AboutWindow { Owner = main is { IsLoaded: true } ? main : null }.ShowDialog();
    }

    public void OnThemeChanged(ApplicationTheme theme) => ApplyTheme();

    /// <summary>Re-resolves both the host's MahApps theme and this panel's semantic brushes.
    /// Called once at construction and again whenever the editor changes theme.</summary>
    private void ApplyTheme()
    {
        var applicationTheme = ControlzEx.Theming.ThemeManager.Current.DetectTheme(Application.Current);
        if (applicationTheme is null) return;

        Aml.Editor.Plugin.Contract.Theming.ThemeManager.ChangeTheme(Resources, applicationTheme.BaseColorScheme);
        ControlzEx.Theming.ThemeManager.Current.ChangeTheme(this, Resources, applicationTheme);
        Theming.StatusBrushes.ApplyTo(Resources, applicationTheme);

        // Everything else in the panel reaches these keys through DynamicResource and repaints by
        // itself. The state machine's boxes do not: they hand resolved Brush objects to their
        // bindings, so they need telling the palette moved underneath them.
        _viewModel?.OnThemeChanged();
    }
}

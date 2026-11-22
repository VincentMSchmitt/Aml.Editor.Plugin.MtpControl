using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Aml.Editor.Plugin.Contracts;
using Aml.Editor.Plugin.Contracts.Commanding;
using Aml.Editor.Plugin.MtpControl.Core.Containers;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.ViewModels;
using Aml.Editor.Plugin.WPFBase;
using Aml.Engine.CAEX;
using Microsoft.Win32;

namespace Aml.Editor.Plugin.MtpControl.Views;

/// <summary>
/// The docked read-only panel (design spec §2.5). No MEF <c>[Export]</c> attribute — matching the
/// sibling MtpVerification plugin's proven convention; see this plan's "Established facts".
/// </summary>
public partial class PluginView : PluginViewBase, INotifyAMLDocumentLoad, INotifyAMLDocumentSaved,
    IEditorCommanding, ISupportsThemes, IToolBarIntegration, ISupportsSelection
{
    private readonly PeaPanelViewModel _viewModel;

    /// <summary>Which temp .aml came from which .mtp. Replaces the previous path-echo comparison as
    /// the source of truth for <see cref="MtpSource"/>: provenance is recorded when this plugin
    /// extracts the file, so it survives the host firing its callbacks in any order, and a single
    /// mismatched path can no longer silently downgrade a container to an ordinary document.</summary>
    private readonly ContainerOriginRegistry _containerOrigins = new();

    /// <summary>Read on every document save to decide whether a repack needs confirming, and by
    /// <see cref="OpenSettings"/>. <c>Load()</c> re-reads the file each call, so a value changed in
    /// the settings window is live on the next save with no change-notification plumbing.</summary>
    private readonly IPluginSettingsStore<PluginSettings> _settingsStore =
        new JsonSettingsStore<PluginSettings>(SettingsPath.InRoamingAppData("Aml.Editor.Plugin.MtpControl"));

    /// <summary>The temp copy of a container's embedded AML currently handed to the editor, if
    /// any (a bare .aml or .amlx is opened in place and never recorded here). Deleted once the editor
    /// stops showing it — see <see cref="TempAmlWorkspace"/>.</summary>
    private string? _extractedAmlPath;

    /// <summary>The path last handed to <c>OpenCAEXFile</c> by this plugin itself. The editor's own
    /// <see cref="ChangeAMLFilePath"/> callback echoes this path back when the open succeeds — that
    /// echo must not be mistaken for the user switching to an unrelated document.</summary>
    private string? _lastOpenedAmlPath;

    /// <summary>Set immediately before a self-triggered <c>OpenCAEXFile</c> call (in
    /// <see cref="OpenThroughEditor"/>) and consumed by whichever of <see cref="DocumentUnLoaded"/> or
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

    /// <summary>
    /// The path of the document this plugin was last explicitly asked to open (the Open MTP file picker), until
    /// its version refusal has been shown or another document becomes active. The refusal info box is shown
    /// only for this path, and consuming it is what makes one open show one box: the host loads every document
    /// twice per open, and the panel reports a refusal for each load.
    /// </summary>
    private string? _explicitOpenPath;

    /// <summary>Backs the "Open MTP file" menu command — gated on the base class's <c>IsActive</c>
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

    /// <summary>
    /// Builds the panel's whole object graph. This is the composition root — the only place the
    /// concrete OPC UA connection, Windows credential store and JSON settings store are named.
    /// </summary>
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
        _viewModel.NonContainerMtpLoaded += (_, _) => ShowNonContainerMtpNotice();
        _viewModel.VersionRefused += (_, e) => ShowVersionRefusalIfExplicit(e);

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

    /// <summary>Base sets its own <c>IsActive</c> to <c>true</c>; the menu commands'
    /// <c>CanExecute</c> reads that flag, so they need telling it changed.</summary>
    protected override void ActivateCommandExecute(object parameter)
    {
        base.ActivateCommandExecute(parameter);
        TempAmlWorkspace.SweepOrphanedSessions();
        _openMtpFileCommand.RaiseCanExecuteChanged();
        _settingsCommand.RaiseCanExecuteChanged();

        // The host may not re-issue ChangeAMLFilePath for a document it is already showing, so the
        // notice would otherwise never fire for a document open before the plugin was activated.
        // RaiseNonContainerNoticeIfNeeded de-duplicates, so a host that does re-issue it is fine too.
        _viewModel.RaiseNonContainerNoticeIfNeeded();
    }

    /// <summary>Mirrors <see cref="ActivateCommandExecute"/> for deactivation.</summary>
    protected override void TerminateCommandExecute(object parameter)
    {
        base.TerminateCommandExecute(parameter);
        DiscardExtractedAml();
        _containerOrigins.Clear();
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

    /// <summary>The toolbar buttons the host renders for this plugin.</summary>
    public List<PluginCommand> ToolBarCommands => _toolBarCommands;

    /// <summary>True: the user may close the panel at any time.</summary>
    public override bool CanClose => true;

    /// <summary>The package identity the AML Editor's Plugin Manager lists this under.</summary>
    public override string PackageName => "Aml.Editor.Plugin.MtpControl";

    /// <summary>Where the panel docks when first shown.</summary>
    public override DockPositionEnum InitialDockPosition => DockPositionEnum.DockRight;

    /// <summary>
    /// The host's command channel, assigned by the editor after construction — hence the
    /// null-forgiving initialiser. Used to ask the editor to open a document.
    /// </summary>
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

    /// <summary>
    /// Shows the advisory, and honours its "don't show again" checkbox by writing the same setting
    /// the Settings window's Behaviour tab writes. Load-mutate-save rather than constructing a fresh
    /// <c>PluginSettings</c>: every other setting has to survive being turned off from here.
    /// </summary>
    private void ShowNonContainerMtpNotice()
    {
        var main = Application.Current?.MainWindow;
        var window = new NonContainerNoticeWindow
        {
            Owner = main is { IsLoaded: true } ? main : null
        };
        window.ShowDialog();

        if (!window.DoNotShowAgain) return;

        var settings = _settingsStore.Load();
        settings.WarnWhenMtpNotOpenedAsContainer = false;
        _settingsStore.Save(settings);
    }

    /// <summary>
    /// The refusal info box (MTP Version Support §3): shown once, and only when the refused document is the one
    /// the user explicitly opened through this plugin — a document merely followed in the editor gets the red
    /// flair and nothing more. Posted rather than shown inline: the refusal arrives inside the host's own
    /// document-open sequence, and a modal opened there would stall that sequence half-way, before the second
    /// load that hands over the editor's live document.
    /// </summary>
    private void ShowVersionRefusalIfExplicit(MtpVersionRefusedEventArgs refusal)
    {
        if (!string.Equals(refusal.AmlPath, _explicitOpenPath, StringComparison.OrdinalIgnoreCase)) return;
        _explicitOpenPath = null;

        var reason = refusal.Version.RefusalReason ?? "This MTP's version is not supported.";
        _ = Dispatcher.InvokeAsync(() =>
            MessageBox.Show(reason, "MTP version not supported", MessageBoxButton.OK, MessageBoxImage.Information));
    }

    /// <summary>Follows the editor to a newly opened or switched-to document.</summary>
    /// <param name="amlFilePath">The path the host reports as newly active.</param>
    public override void ChangeAMLFilePath(string amlFilePath)
    {
        // A different document became active: whatever was explicitly opened is no longer the one being loaded.
        if (!string.Equals(amlFilePath, _explicitOpenPath, StringComparison.OrdinalIgnoreCase))
            _explicitOpenPath = null;

        MtpSource source;
        if (_containerOrigins.TryGetContainer(amlFilePath) is { } containerPath)
        {
            source = new MtpSource.Container(containerPath);

            // This call is the recognized echo of our own OpenCAEXFile — consume the flag now.
            // Left untouched in the else branch below: if this ChangeAMLFilePath call is for a
            // genuinely different document, our own open's echo may still be an unconsumed
            // DocumentUnLoaded arriving later, and the flag must survive to guard it — clearing
            // unconditionally here would unguard that later call and reintroduce the exact race
            // this field exists to prevent.
            if (string.Equals(amlFilePath, _lastOpenedAmlPath, StringComparison.OrdinalIgnoreCase))
                _awaitingOwnEditorEcho = false;
        }
        else
        {
            _lastOpenedAmlPath = null;
            // Cleared alongside _lastOpenedAmlPath, which is the field the DocumentUnLoaded guard
            // actually keys on (see that field's doc comment) — this flag has no remaining job once
            // _lastOpenedAmlPath is null, and leaving it true here would just be a stale value for
            // the next reader to trip over. The next OpenThroughEditor call sets both together
            // anyway, so this cannot unguard a genuine echo either way.
            _awaitingOwnEditorEcho = false;
            // The editor moved on; our copy of the previous container's AML is dead weight now.
            if (!string.Equals(amlFilePath, _extractedAmlPath, StringComparison.OrdinalIgnoreCase))
                DiscardExtractedAml();
            source = new MtpSource.EditorDocument(amlFilePath);
        }

        var liveDocument = _pendingLiveDocument;
        _pendingLiveDocument = null;

        _viewModel.OnDocumentPathChanged(amlFilePath, source, liveDocument);
    }

    /// <summary>Not used — the panel drives selection into the editor, not the other way round.</summary>
    /// <param name="selectedObject">The host's newly selected object; ignored.</param>
    public override void ChangeSelectedObject(CAEXBasicObject selectedObject) { }

    /// <summary>Not used — this plugin is driven by its own commands, not by host publications.</summary>
    /// <param name="amlFilePath">The host's published file path; ignored.</param>
    /// <param name="selectedObject">The host's published object; ignored.</param>
    public override void PublishAutomationMLFileAndObject(string amlFilePath, CAEXBasicObject selectedObject) =>
        ChangeAMLFilePath(amlFilePath);

    /// <summary>Unused — DocumentUnLoaded is the hook this plugin actually needs, matching
    /// MtpVerificationPlugin's own established pattern for this same unused member.</summary>
#pragma warning disable CS0067 // required by INotifyAMLDocumentLoad; this plugin never raises it
    public event EventHandler<CAEXDocument>? IsDocumentLoaded;
#pragma warning restore CS0067

    /// <summary>
    /// Captures the editor's live document instance, which is what makes selecting a service in
    /// the editor's AML tree possible. Consumed by the matching <see cref="ChangeAMLFilePath"/>.
    /// </summary>
    /// <param name="document">The document the editor has just loaded.</param>
    public void DocumentLoaded(CAEXDocument document) => _pendingLiveDocument = document;

    /// <summary>Fires when the editor's active document closes.</summary>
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

        _lastOpenedAmlPath = null;
        _explicitOpenPath = null;
        DiscardExtractedAml();
        _viewModel.OnDocumentClosed();
    }

    /// <summary>
    /// The sole repack trigger. A save of a document this plugin did not extract is simply not our
    /// business and returns silently; a save of a container-backed temp copy is the moment the
    /// user's edits become publishable back into the .mtp.
    /// </summary>
    public void DocumentSaved(string path)
    {
        if (_containerOrigins.TryGetContainer(path) is not { } containerPath) return;

        if (!_settingsStore.Load().AutoRepackOnSave)
        {
            var answer = MessageBox.Show(
                $"Repack '{System.IO.Path.GetFileName(containerPath)}' with the changes just saved?",
                "Repack container", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
        }

        // containerPath was resolved above, before MessageBox.Show pumps the WPF dispatcher.
        // PeaPanelViewModel.OnDocumentPathChangedSafeAsync is fire-and-forget and can run its
        // LoadDocument continuation to completion while that prompt is on screen, so a second read
        // of the "current" container here — after the user clicks Yes — could resolve a different
        // document than the one the prompt named. Passing the already-resolved path through, and
        // having RepackContainerAsync re-check it against whatever is actually loaded when the
        // repack runs, is what keeps the decision atomic; see that method's doc comment.
        //
        // DocumentSaved is void on the contract, so this cannot be awaited here — RepackAsync is an
        // async Task purely so its try/catch can wrap the call and surface a failure as a dialog
        // instead of an unobserved task exception. It is not moving work to a background thread:
        // ContainerRepacker.RepackAsync is synchronous end to end (it returns Task.FromResult), so
        // the whole rebuild-verify-replace runs inline, synchronously, before this method returns.
        _ = RepackAsync(containerPath, path);
    }

    private async Task RepackAsync(string containerPath, string savedManifestPath)
    {
        try
        {
            await _viewModel.Controller.RepackContainerAsync(containerPath, savedManifestPath, CancellationToken.None);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Repack failed: {ex.Message}", "Repack container",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>Fires when the editor itself is closing, so the session and temp files are released.</summary>
    public void ApplicationClose()
    {
        DiscardExtractedAml();
        _containerOrigins.Clear();
        TempAmlWorkspace.CleanupSession();
    }

    /// <summary>Deletes the temp copy currently handed to the editor, if there is one. Safe to
    /// call repeatedly, and a no-op for a bare .aml opened in place — see
    /// <see cref="TempAmlWorkspace.TryDelete"/>.
    /// <para>
    /// Deliberately does <em>not</em> forget the path from <see cref="_containerOrigins"/>. Both
    /// branches of <see cref="OpenMtpFile"/> call this before handing the new path to
    /// <c>OpenCAEXFile</c>; when the outgoing document is a dirty container-backed temp file, that
    /// call makes the editor prompt "save changes?", and a Yes there raises <see cref="DocumentSaved"/>
    /// re-entrantly for the very path this method just deleted. If the mapping had already been
    /// forgotten, that late-arriving save would look like a document this plugin never extracted and
    /// return silently — no repack, no error, and the user's edits go to a temp file that no longer
    /// exists. The mapping is a historical fact about a GUID-unique temp path, so keeping it after
    /// the file is gone costs nothing; <see cref="ContainerOriginRegistry.Clear"/> on terminate and
    /// <see cref="ApplicationClose"/> already bounds how long any of it lives.
    /// </para></summary>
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

        var reader = new MtpContainerReader();

        // .aml and .amlx are formats the AML Editor opens and saves natively. Interposing on them
        // would swap a working round-trip for a temp copy the editor cannot write back, so they go
        // straight to the host and are never registered as container-backed.
        if (!reader.IsMtpContainer(dlg.FileName))
        {
            DiscardExtractedAml();
            OpenThroughEditor(dlg.FileName);
            return;
        }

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

        // A full parse before anything is extracted or remembered: preflight only checks the
        // ZIP/entry shape, not whether the embedded AML is actually well-formed.
        string amlPath;
        try
        {
            reader.Read(dlg.FileName);

            // Whatever happens below, the copy from the previous open stops being the editor's
            // document — drop it before making another one.
            DiscardExtractedAml();
            amlPath = reader.ExtractEmbeddedAml(dlg.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open container: {ex.Message}", "Open MTP file",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        _extractedAmlPath = amlPath;
        _containerOrigins.Register(amlPath, dlg.FileName);

        if (!OpenThroughEditor(amlPath))
        {
            DiscardExtractedAml(); // the editor never took it, so nothing can be holding it open
        }
    }

    /// <summary>Hands a path to the editor, with the echo bookkeeping the real AML Editor's
    /// document-swap machinery requires. Returns false when the editor did not open it.</summary>
    private bool OpenThroughEditor(string path)
    {
        _lastOpenedAmlPath = path;   // set before OpenCAEXFile: the echo can land re-entrantly
        _awaitingOwnEditorEcho = true;
        _explicitOpenPath = path;

        if (this.OpenCAEXFile(path, out var args)) return true;

        _lastOpenedAmlPath = null;
        _awaitingOwnEditorEcho = false;
        _explicitOpenPath = null;
        if (!args.Cancelled)
            MessageBox.Show("The editor did not open the file.", "Open MTP file",
                MessageBoxButton.OK, MessageBoxImage.Error);
        return false;
    }

    /// <summary>
    /// Runs the editor's own Save, identically to the File ▸ Save menu item. Returns false only when
    /// the host never wired <c>IEditorCommanding</c> (the sandbox does not), so the caller can
    /// degrade rather than report a failure. Every other unsuccessful outcome throws with its own
    /// reason, because a cancelled save and a failed save mean different things to the user.
    /// </summary>
    private bool SaveDocumentThroughEditor()
    {
        if (EditorCommand is null) return false;
        if (this.SaveCAEXFile(out var args)) return true;

        // Contract 4.3.0: Cancelled and Error must both be read before any other property on args,
        // or they throw. Do not collapse the two branches into one message.
        throw new InvalidOperationException(
            args.Cancelled
                ? "The save was cancelled — the endpoint was written to the document but not saved."
                : args.Error?.Message ?? "The editor did not save the document.");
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

        var viewModel = new SettingsWindowViewModel(
            _settingsStore, _viewModel.Controller, declared, initialEndpointUrl, _viewModel.SessionName,
            _viewModel.ApplicationName, _viewModel.SessionTimeoutSeconds, SaveDocumentThroughEditor);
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

    /// <summary>Repaints the panel and its windows when the host's theme changes.</summary>
    /// <param name="theme">The host's new theme. The panel re-reads it itself.</param>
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

using System.Windows;
using System.Windows.Controls;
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
    IEditorCommanding, ISupportsThemes
{
    private readonly PeaPanelViewModel _viewModel;

    /// <summary>The container picked via <see cref="OpenMtpFile_Click"/>, remembered until the
    /// editor confirms it opened (or the document changes to something else) — mirrors
    /// MtpVerification's <c>MtpPluginController._containerPath</c>.</summary>
    private string? _pendingContainerPath;

    /// <summary>The path last handed to <c>OpenCAEXFile</c> by this plugin itself. The editor's own
    /// <see cref="ChangeAMLFilePath"/> callback echoes this path back when the open succeeds — that
    /// echo must not be mistaken for the user switching to an unrelated document.</summary>
    private string? _lastOpenedAmlPath;

    /// <summary>Captured by <see cref="DocumentLoaded"/> and consumed by the next
    /// <see cref="ChangeAMLFilePath"/> call — the host calls <c>DocumentLoaded</c> then
    /// <c>ChangeAMLFilePath</c> in that order (see <c>ActiveDocumentViewModel.PropagateFileOpenEventToPlugins</c>
    /// in the sandbox host), so this hands the editor's live <see cref="CAEXDocument"/> instance
    /// straight into <see cref="PeaPanelViewModel.OnDocumentPathChanged"/> instead of letting it be
    /// discarded and re-parsed from disk (parent design spec §6.1 "one document, not two").</summary>
    private CAEXDocument? _pendingLiveDocument;

    public PluginView()
    {
        InitializeComponent();
        DisplayName = "MTP Control";
        IsReactive = true;

        _viewModel = new PeaPanelViewModel(Dispatcher);
        DataContext = _viewModel;

        // Menu entry mirroring the sibling MtpVerification plugin's own "Open MTP file" command
        // (Aml.Editor.Plugin.MtpVerification's MtpVerificationPlugin.cs) — reachable from the
        // editor's PlugIns menu in addition to this panel's own toolbar button, both driving the
        // same OpenMtpFile() logic.
        commands.Add(new PluginCommand
        {
            CommandName = "Open MTP file",
            CommandToolTip = "Open an MTP container or AML file and load it into the editor",
            Command = new Aml.Editor.Plugin.MtpControl.Commands.RelayCommand(OpenMtpFile)
        });

        commands.Add(new PluginCommand
        {
            CommandName = "About",
            CommandToolTip = "About MTP Control",
            Command = new Aml.Editor.Plugin.MtpControl.Commands.RelayCommand(OpenAbout)
        });
    }

    public override bool CanClose => true;

    public override string PackageName => "Aml.Editor.Plugin.MtpControl";

    public override DockPositionEnum InitialDockPosition => DockPositionEnum.DockRight;

    public CommandExecution EditorCommand { get; set; } = null!;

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
        }
        else
        {
            _pendingContainerPath = null;
            _lastOpenedAmlPath = null;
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
        _pendingContainerPath = null;
        _lastOpenedAmlPath = null;
        _viewModel.OnDocumentClosed();
    }

    public void DocumentSaved(string path) => _viewModel.OnDocumentSaved(path);

    public void ApplicationClose() { }

    private void OpenMtpFile_Click(object sender, RoutedEventArgs e) => OpenMtpFile();

    /// <summary>Shared by the toolbar button and the "Open MTP file" menu command registered in the
    /// constructor — both are just different entry points into the same picker.</summary>
    private void OpenMtpFile()
    {
        var dlg = new OpenFileDialog
        {
            Filter = "MTP or AML file (*.mtp;*.amlx;*.aml)|*.mtp;*.amlx;*.aml",
            Title = "Open MTP file"
        };
        if (dlg.ShowDialog() != true) return;

        var reader = new MtpContainerReader();
        string amlPath;
        try
        {
            amlPath = reader.IsBareAmlFile(dlg.FileName) ? dlg.FileName : reader.ExtractEmbeddedAml(dlg.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open '{dlg.FileName}': {ex.Message}", "Open MTP file",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var settingsPath = SettingsPath.InRoamingAppData("Aml.Editor.Plugin.MtpControl");
        var settings = new JsonSettingsStore<PluginSettings>(settingsPath).Load();
        if (!settings.OpenAmlInEditor) return;

        _pendingContainerPath = dlg.FileName;
        _lastOpenedAmlPath = amlPath; // set before OpenCAEXFile: the echo can land re-entrantly

        if (this.OpenCAEXFile(amlPath, out var args)) return;

        _pendingContainerPath = null;
        _lastOpenedAmlPath = null;
        if (!args.Cancelled)
            MessageBox.Show("The editor did not open the file.", "Open MTP file",
                MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private void ProcedureOption_Selected(object sender, RoutedEventArgs e)
    {
        if (sender is ComboBoxItem { DataContext: ProcedureOptionViewModel option } && option.Select.CanExecute(null))
            option.Select.Execute(null);
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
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

    public void OnThemeChanged(ApplicationTheme theme)
    {
        var applicationTheme = ControlzEx.Theming.ThemeManager.Current.DetectTheme(Application.Current);
        if (applicationTheme is null) return;

        Aml.Editor.Plugin.Contract.Theming.ThemeManager.ChangeTheme(Resources, applicationTheme.BaseColorScheme);
        ControlzEx.Theming.ThemeManager.Current.ChangeTheme(this, Resources, applicationTheme);
    }
}

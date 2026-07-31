using System.Windows;
using System.Windows.Controls;
using Aml.Editor.Plugin.Contracts;
using Aml.Editor.Plugin.WPFBase;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Settings;
using Aml.Editor.Plugin.MtpControl.ViewModels;
using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl;

/// <summary>
/// The docked read-only panel (design spec §2.5). No MEF <c>[Export]</c> attribute — matching the
/// sibling MtpVerification plugin's proven convention; see this plan's "Established facts".
/// </summary>
public partial class PluginView : PluginViewBase, INotifyAMLDocumentLoad, ISupportsThemes
{
    private readonly PeaPanelViewModel _viewModel;

    public PluginView()
    {
        InitializeComponent();
        DisplayName = "MTP Control";
        IsReactive = true;

        _viewModel = new PeaPanelViewModel(Dispatcher);
        DataContext = _viewModel;
    }

    public override bool CanClose => true;

    public override string PackageName => "Aml.Editor.Plugin.MtpControl";

    public override DockPositionEnum InitialDockPosition => DockPositionEnum.DockRight;

    public override void ChangeAMLFilePath(string amlFilePath) => _viewModel.OnDocumentPathChanged(amlFilePath);

    public override void ChangeSelectedObject(CAEXBasicObject selectedObject) { }

    public override void PublishAutomationMLFileAndObject(string amlFilePath, CAEXBasicObject selectedObject) =>
        ChangeAMLFilePath(amlFilePath);

    /// <summary>Unused — DocumentUnLoaded is the hook this plugin actually needs, matching
    /// MtpVerificationPlugin's own established pattern for this same unused member.</summary>
#pragma warning disable CS0067 // required by INotifyAMLDocumentLoad; this plugin never raises it
    public event EventHandler<CAEXDocument>? IsDocumentLoaded;
#pragma warning restore CS0067

    public void DocumentLoaded(CAEXDocument document) { }

    public void DocumentUnLoaded() => _viewModel.OnDocumentClosed();

    public void ApplicationClose() { }

    private void ProcedureOption_Selected(object sender, RoutedEventArgs e)
    {
        if (sender is ComboBoxItem { DataContext: ProcedureOptionViewModel option } && option.Select.CanExecute(null))
            option.Select.Execute(null);
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var endpoint = _viewModel.CurrentEndpoint;
        if (endpoint is null)
        {
            System.Windows.MessageBox.Show(
                "Load a document with a declared endpoint before opening Settings.",
                "Settings", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var settingsPath = SettingsPath.InRoamingAppData("Aml.Editor.Plugin.MtpControl");
        var store = new JsonSettingsStore<PluginSettings>(settingsPath);
        var viewModel = new SettingsWindowViewModel(
            store, _viewModel.Controller, endpoint, _viewModel.SessionName, _viewModel.ApplicationName,
            _viewModel.SessionTimeoutSeconds);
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

    public void OnThemeChanged(ApplicationTheme theme)
    {
        var applicationTheme = ControlzEx.Theming.ThemeManager.Current.DetectTheme(Application.Current);
        if (applicationTheme is null) return;

        Aml.Editor.Plugin.Contract.Theming.ThemeManager.ChangeTheme(Resources, applicationTheme.BaseColorScheme);
        ControlzEx.Theming.ThemeManager.Current.ChangeTheme(this, Resources, applicationTheme);
    }
}

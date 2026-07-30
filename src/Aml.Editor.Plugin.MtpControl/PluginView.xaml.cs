using System.Windows;
using System.Windows.Controls;
using Aml.Editor.Plugin.Contracts;
using Aml.Editor.Plugin.WPFBase;
using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Trust;
using Aml.Editor.Plugin.MtpControl.Trust;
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

    private void ManageCertificates_Click(object sender, RoutedEventArgs e)
    {
        var store = new CertificateTrustStore(PkiPaths.Default);
        var viewModel = new CertificateManagerViewModel(store);
        var main = Application.Current?.MainWindow;
        var window = new CertificateManagerWindow(viewModel)
        {
            Owner = main is { IsLoaded: true } ? main : null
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

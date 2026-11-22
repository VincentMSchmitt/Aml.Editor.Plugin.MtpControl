using Aml.Editor.Plugin.MtpControl.Theming;
using Aml.Editor.Plugin.MtpControl.ViewModels;
using MahApps.Metro.Controls;

namespace Aml.Editor.Plugin.MtpControl.Views;

public partial class SettingsWindow : MetroWindow
{
    /// <summary>Creates the window over its view model.</summary>
    /// <param name="viewModel">Supplies every tab's state and commands.</param>
    public SettingsWindow(SettingsWindowViewModel viewModel)
    {
        InitializeComponent();
        WindowTheming.ApplyHostTheme(this);
        DataContext = viewModel;
        viewModel.CloseRequested += (_, _) => Close();
    }

    private void IdentityPasswordBox_PasswordChanged(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is SettingsWindowViewModel viewModel && sender is System.Windows.Controls.PasswordBox box)
            viewModel.IdentityPassword = box.Password;
    }

    /// <summary>Opens straight onto the Certificates tab. Used by the panel's Faulted-state
    /// Certificate Manager link (panel redesign spec §7), where the whole point of opening
    /// Settings is to trust or remove a certificate.</summary>
    public void SelectCertificatesTab() => CertificatesTabItem.IsSelected = true;
}

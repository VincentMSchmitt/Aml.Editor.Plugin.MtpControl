using MahApps.Metro.Controls;
using Aml.Editor.Plugin.MtpControl.Theming;
using Aml.Editor.Plugin.MtpControl.ViewModels;

namespace Aml.Editor.Plugin.MtpControl.Settings;

public partial class SettingsWindow : MetroWindow
{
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
}

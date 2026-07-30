using MahApps.Metro.Controls;
using Aml.Editor.Plugin.MtpControl.Theming;
using Aml.Editor.Plugin.MtpControl.ViewModels;

namespace Aml.Editor.Plugin.MtpControl.Trust;

public partial class CertificateManagerWindow : MetroWindow
{
    public CertificateManagerWindow(CertificateManagerViewModel viewModel)
    {
        InitializeComponent();
        WindowTheming.ApplyHostTheme(this);
        DataContext = viewModel;
    }
}

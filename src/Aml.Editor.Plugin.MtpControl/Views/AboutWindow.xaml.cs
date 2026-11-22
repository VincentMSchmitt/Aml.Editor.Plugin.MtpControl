using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using Aml.Editor.Plugin.MtpControl.Theming;
using MahApps.Metro.Controls;

namespace Aml.Editor.Plugin.MtpControl.Views;

public partial class AboutWindow : MetroWindow
{
    /// <summary>Creates the window, stamped with the running version and themed to match the host.</summary>
    public AboutWindow()
    {
        InitializeComponent();
        VersionRun.Text = PluginVersion.Current;

        // Clamp to the work area. At the XAML-declared Height="600" this rarely fires, but it
        // remains the only guard against an off-screen title bar on a heavily DPI-scaled display:
        // the window centres on a typically-maximized editor, so any overflow splits top and bottom
        // and takes the title bar with it. The body ScrollViewer already handles any resulting
        // body-content overflow. Matches the sibling MtpVerification plugin's own About window.
        MaxHeight = SystemParameters.WorkArea.Height;
        Height = Math.Min(600, SystemParameters.WorkArea.Height - 48);

        WindowTheming.ApplyHostTheme(this);
    }

    private void OnHyperlinkRequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            // UseShellExecute is mandatory on .NET 8 — Process.Start(string) throws for a URL.
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not open the link:\n{e.Uri}\n\n{ex.Message}",
                "MTP Control", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        e.Handled = true;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}

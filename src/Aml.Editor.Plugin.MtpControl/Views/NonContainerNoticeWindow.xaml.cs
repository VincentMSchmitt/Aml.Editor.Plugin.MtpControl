using System.Windows;
using Aml.Editor.Plugin.MtpControl.Theming;
using MahApps.Metro.Controls;

namespace Aml.Editor.Plugin.MtpControl.Views;

/// <summary>
/// The advisory shown when a loaded document is a valid MTP this plugin did not extract, and so
/// cannot repack. A plain <c>MessageBox</c> cannot carry the "don't show again" checkbox — the
/// Win32 dialog it wraps has no slot for one — so this follows
/// <see cref="CertificateTrustPromptWindow"/>'s pattern instead: a themed
/// <see cref="MetroWindow"/> whose result is read off a property after <see cref="Window.ShowDialog"/>
/// returns.
/// </summary>
public partial class NonContainerNoticeWindow : MetroWindow
{
    /// <summary>
    /// Whether the user asked not to see this notice again. Dismissing the window by any means other
    /// than ticking the box — OK, Escape, the title-bar X — leaves this false: an advisory left
    /// unanswered keeps showing, which is the opposite of the certificate prompt's rule precisely
    /// because nothing here is a security decision.
    /// </summary>
    public bool DoNotShowAgain => DoNotShowAgainCheckBox.IsChecked == true;

    /// <summary>Creates the notice shown when a loaded MTP cannot be repacked by this plugin.</summary>
    public NonContainerNoticeWindow()
    {
        InitializeComponent();
        WindowTheming.ApplyHostTheme(this);
    }

    private void OnOkClick(object sender, RoutedEventArgs e) => Close();
}

using System.Windows;
using System.Windows.Controls;
using Aml.Editor.Plugin.MtpControl.ViewModels;

namespace Aml.Editor.Plugin.MtpControl.Controls;

/// <summary>
/// The footer's MTP version chip. A left click (or Space) opens the same menu a right click does. Checking the
/// toggle is only the trigger: it is reset when the menu closes, and the chip draws no pressed look for it.
/// </summary>
public partial class MtpVersionFlair : UserControl
{
    /// <summary>Creates the control.</summary>
    public MtpVersionFlair() => InitializeComponent();

    private void Chip_Checked(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PeaPanelViewModel { VersionFlair.IsMenuEnabled: true } || Chip.ContextMenu is not { } menu)
        {
            Chip.IsChecked = false;
            return;
        }

        menu.PlacementTarget = Chip;
        menu.IsOpen = true;
    }

    private void Menu_Closed(object sender, RoutedEventArgs e) => Chip.IsChecked = false;
}

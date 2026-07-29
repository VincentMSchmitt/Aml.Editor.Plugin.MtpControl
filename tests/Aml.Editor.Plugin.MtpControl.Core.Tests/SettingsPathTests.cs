using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Settings;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class SettingsPathTests
{
    [Fact]
    public void InRoamingAppData_places_the_file_under_a_per_plugin_folder()
    {
        var path = SettingsPath.InRoamingAppData("Aml.Editor.Plugin.MtpControl");

        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        Assert.Equal(
            Path.Combine(appData, "Aml.Editor.Plugin.MtpControl", "settings.json"),
            path);
    }

    [Fact]
    public void InRoamingAppData_honours_a_custom_file_name()
    {
        var path = SettingsPath.InRoamingAppData("Aml.Editor.Plugin.MtpControl", "connection.json");

        Assert.EndsWith(Path.Combine("Aml.Editor.Plugin.MtpControl", "connection.json"), path);
    }
}

namespace Aml.Editor.Plugin.MtpControl.Core.Settings;

public static class SettingsPath
{
    /// <summary>
    /// The conventional location for a plugin's settings file:
    /// <c>%APPDATA%\{pluginFolderName}\{fileName}</c>.
    /// </summary>
    public static string InRoamingAppData(string pluginFolderName, string fileName = "settings.json") =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            pluginFolderName,
            fileName);
}

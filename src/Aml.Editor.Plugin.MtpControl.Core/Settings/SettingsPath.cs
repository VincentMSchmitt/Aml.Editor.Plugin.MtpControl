namespace Aml.Editor.Plugin.MtpControl.Core.Settings;

/// <summary>Where a plugin's settings file conventionally lives.</summary>
public static class SettingsPath
{
    /// <summary>
    /// The conventional location for a plugin's settings file:
    /// <c>%APPDATA%\{pluginFolderName}\{fileName}</c>.
    /// </summary>
    /// <param name="pluginFolderName">The plugin's own folder under roaming application data.</param>
    /// <param name="fileName">The settings file's name.</param>
    /// <returns>The full path to that plugin's settings file.</returns>
    public static string InRoamingAppData(string pluginFolderName, string fileName = "settings.json") =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            pluginFolderName,
            fileName);
}

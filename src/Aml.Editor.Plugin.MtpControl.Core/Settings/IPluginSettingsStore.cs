namespace Aml.Editor.Plugin.MtpControl.Core.Settings;

/// <typeparam name="TSettings">
/// The plugin's own settings type. Generic because two plugins loaded into the same editor
/// cannot share one settings file or one settings shape.
/// </typeparam>
public interface IPluginSettingsStore<TSettings> where TSettings : class, new()
{
    /// <summary>Never throws — an absent or unreadable file yields a default instance.</summary>
    TSettings Load();

    /// <summary>May throw on I/O failure; callers report that rather than crashing.</summary>
    void Save(TSettings settings);
}

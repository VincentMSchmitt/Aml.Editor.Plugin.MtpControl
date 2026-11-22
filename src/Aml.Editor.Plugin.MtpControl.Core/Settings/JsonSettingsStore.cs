using System.Text.Json;

namespace Aml.Editor.Plugin.MtpControl.Core.Settings;

/// <summary>
/// Stores a plugin's settings as JSON. Reading is deliberately total: a corrupt or
/// half-written file must never stop a plugin from activating, so every read failure
/// falls back to a default instance.
/// </summary>
public sealed class JsonSettingsStore<TSettings> : IPluginSettingsStore<TSettings>
    where TSettings : class, new()
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly string _filePath;

    /// <summary>Creates a store over a settings file.</summary>
    /// <param name="filePath">Where to keep the file; tests pass a temp path.</param>
    public JsonSettingsStore(string filePath) => _filePath = filePath;

    /// <inheritdoc />
    public TSettings Load()
    {
        try
        {
            if (!File.Exists(_filePath)) return new TSettings();
            return JsonSerializer.Deserialize<TSettings>(File.ReadAllText(_filePath), Options)
                   ?? new TSettings();
        }
        catch (Exception)
        {
            return new TSettings();
        }
    }

    /// <inheritdoc />
    public void Save(TSettings settings)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        File.WriteAllText(_filePath, JsonSerializer.Serialize(settings, Options));
    }
}

using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Settings;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class PluginSettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mtpcontrol-settings-" + Guid.NewGuid());

    private string FilePath => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void Defaults_are_safe_when_no_file_exists()
    {
        var settings = new JsonSettingsStore<PluginSettings>(FilePath).Load();

        Assert.True(settings.OpenAmlInEditor);
        Assert.True(settings.WriteEndpointToMtp);
        Assert.True(settings.StartInMonitorMode);
        Assert.True(settings.ConfirmDisruptiveCommands);
    }

    [Fact]
    public void Every_field_round_trips()
    {
        var store = new JsonSettingsStore<PluginSettings>(FilePath);
        store.Save(new PluginSettings
        {
            OpenAmlInEditor = false,
            WriteEndpointToMtp = false,
            StartInMonitorMode = false,
            ConfirmDisruptiveCommands = false
        });

        var reloaded = store.Load();
        Assert.False(reloaded.OpenAmlInEditor);
        Assert.False(reloaded.WriteEndpointToMtp);
        Assert.False(reloaded.StartInMonitorMode);
        Assert.False(reloaded.ConfirmDisruptiveCommands);
    }
}

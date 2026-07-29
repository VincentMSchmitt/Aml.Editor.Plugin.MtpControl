using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Settings;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class JsonSettingsStoreTests : IDisposable
{
    private sealed class SampleSettings
    {
        public bool Armed { get; set; }
        public int PublishingIntervalMs { get; set; } = 500;
        public string? EndpointUrl { get; set; }
    }

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pluginkit-settings-" + Guid.NewGuid());

    private string FilePath => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void Load_returns_a_default_instance_when_the_file_is_absent()
    {
        var settings = new JsonSettingsStore<SampleSettings>(FilePath).Load();

        Assert.False(settings.Armed);
        Assert.Equal(500, settings.PublishingIntervalMs);
        Assert.Null(settings.EndpointUrl);
    }

    [Fact]
    public void Save_creates_the_directory_and_Load_round_trips_every_field()
    {
        var store = new JsonSettingsStore<SampleSettings>(FilePath);
        store.Save(new SampleSettings
        {
            Armed = true,
            PublishingIntervalMs = 250,
            EndpointUrl = "opc.tcp://192.168.2.20:4840"
        });

        Assert.True(File.Exists(FilePath));

        var reloaded = store.Load();
        Assert.True(reloaded.Armed);
        Assert.Equal(250, reloaded.PublishingIntervalMs);
        Assert.Equal("opc.tcp://192.168.2.20:4840", reloaded.EndpointUrl);
    }

    [Fact]
    public void Load_falls_back_to_defaults_when_the_file_is_corrupt()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "{ this is not valid json");

        var settings = new JsonSettingsStore<SampleSettings>(FilePath).Load();

        Assert.Equal(500, settings.PublishingIntervalMs);
    }
}

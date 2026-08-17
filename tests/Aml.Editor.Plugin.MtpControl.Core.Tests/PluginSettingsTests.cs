using Xunit;
using Opc.Ua;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Core.Connection;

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

        Assert.True(settings.StartInMonitorMode);
        Assert.True(settings.ConfirmDisruptiveCommands);
        Assert.True(settings.SelectInTreeOnDoubleClick);
        Assert.False(settings.AutoRepackOnSave);
        Assert.True(settings.WarnWhenMtpNotOpenedAsContainer);

        Assert.Equal(MessageSecurityMode.None, settings.SecurityMode);
        Assert.Equal(SecurityPolicies.None, settings.SecurityPolicyUri);

        Assert.Equal(IdentityKind.Anonymous, settings.Identity);
        Assert.Null(settings.IdentityUserName);
        Assert.Null(settings.IdentityCertificateThumbprint);
        Assert.Null(settings.IdentityCertificatePfxPath);

        Assert.Equal(SubscriptionOptions.Default.PublishingInterval, settings.PublishingInterval);
        Assert.Equal(SubscriptionOptions.Default.SamplingInterval, settings.SamplingInterval);
        Assert.Equal(SubscriptionOptions.Default.QueueSize, settings.QueueSize);
        Assert.Equal(SubscriptionOptions.Default.DiscardOldest, settings.DiscardOldest);
        Assert.Equal(SubscriptionOptions.Default.KeepAliveCount, settings.KeepAliveCount);
        Assert.Equal(SubscriptionOptions.Default.LifetimeCount, settings.LifetimeCount);
        Assert.Equal(SubscriptionOptions.Default.ReconnectPeriod, settings.ReconnectPeriod);

        Assert.Equal(RetryOptions.Default.Attempts, settings.RetryAttempts);
        Assert.Equal(RetryOptions.Default.InitialDelay, settings.RetryInitialDelay);
        Assert.Equal(RetryOptions.Default.MaxDelay, settings.RetryMaxDelay);
        Assert.Equal(RetryOptions.Default.AttemptTimeout, settings.RetryAttemptTimeout);
    }

    [Fact]
    public void Every_field_round_trips()
    {
        var store = new JsonSettingsStore<PluginSettings>(FilePath);
        store.Save(new PluginSettings
        {
            StartInMonitorMode = false,
            ConfirmDisruptiveCommands = false,
            AutoRepackOnSave = true,
            WarnWhenMtpNotOpenedAsContainer = false,
            SecurityMode = MessageSecurityMode.SignAndEncrypt,
            SecurityPolicyUri = SecurityPolicies.Basic256Sha256,
            Identity = IdentityKind.UserName,
            IdentityUserName = "operator",
            IdentityCertificateThumbprint = "ABC123",
            IdentityCertificatePfxPath = @"C:\certs\client.pfx",
            PublishingInterval = TimeSpan.FromMilliseconds(1000),
            SamplingInterval = TimeSpan.FromMilliseconds(500),
            QueueSize = 5,
            DiscardOldest = false,
            KeepAliveCount = 20,
            LifetimeCount = 2000,
            ReconnectPeriod = TimeSpan.FromSeconds(10),
            RetryAttempts = 5,
            RetryInitialDelay = TimeSpan.FromSeconds(1),
            RetryMaxDelay = TimeSpan.FromSeconds(30),
            RetryAttemptTimeout = TimeSpan.FromSeconds(20)
        });

        var reloaded = store.Load();
        Assert.False(reloaded.StartInMonitorMode);
        Assert.False(reloaded.ConfirmDisruptiveCommands);
        Assert.True(reloaded.AutoRepackOnSave);
        Assert.False(reloaded.WarnWhenMtpNotOpenedAsContainer);

        Assert.Equal(MessageSecurityMode.SignAndEncrypt, reloaded.SecurityMode);
        Assert.Equal(SecurityPolicies.Basic256Sha256, reloaded.SecurityPolicyUri);

        Assert.Equal(IdentityKind.UserName, reloaded.Identity);
        Assert.Equal("operator", reloaded.IdentityUserName);
        Assert.Equal("ABC123", reloaded.IdentityCertificateThumbprint);
        Assert.Equal(@"C:\certs\client.pfx", reloaded.IdentityCertificatePfxPath);

        Assert.Equal(TimeSpan.FromMilliseconds(1000), reloaded.PublishingInterval);
        Assert.Equal(TimeSpan.FromMilliseconds(500), reloaded.SamplingInterval);
        Assert.Equal(5u, reloaded.QueueSize);
        Assert.False(reloaded.DiscardOldest);
        Assert.Equal(20u, reloaded.KeepAliveCount);
        Assert.Equal(2000u, reloaded.LifetimeCount);
        Assert.Equal(TimeSpan.FromSeconds(10), reloaded.ReconnectPeriod);

        Assert.Equal(5, reloaded.RetryAttempts);
        Assert.Equal(TimeSpan.FromSeconds(1), reloaded.RetryInitialDelay);
        Assert.Equal(TimeSpan.FromSeconds(30), reloaded.RetryMaxDelay);
        Assert.Equal(TimeSpan.FromSeconds(20), reloaded.RetryAttemptTimeout);
    }

    [Fact]
    public void The_double_click_selection_setting_survives_a_round_trip()
    {
        var store = new JsonSettingsStore<PluginSettings>(FilePath);
        store.Save(new PluginSettings { SelectInTreeOnDoubleClick = false });

        Assert.False(new JsonSettingsStore<PluginSettings>(FilePath).Load().SelectInTreeOnDoubleClick);
    }
}

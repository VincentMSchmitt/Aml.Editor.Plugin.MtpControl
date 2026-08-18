using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Credentials;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Tests.Credentials;
using Opc.Ua;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Pea;

public class PeaControllerBuildOptionsTests
{
    private static (PeaController Controller, Func<PeaConnectionOptions?> Captured) MakeController(
        ICredentialStore? credentialStore = null)
    {
        PeaConnectionOptions? captured = null;
        var fake = new FakePeaConnection();
        var controller = new PeaController(
            o => { captured = o; return fake; },
            credentialStoreFactory: _ => credentialStore ?? new FakeCredentialStore());
        return (controller, () => captured);
    }

    private static async Task ConnectAsync(PeaController controller, PluginSettings settings)
    {
        controller.LoadDocument(FixtureLoader.DrillingModule());
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], settings,
            sessionName: "test-session", applicationName: "test-app",
            sessionTimeout: TimeSpan.FromSeconds(42), CancellationToken.None);
    }

    [Fact]
    public async Task Security_mode_and_policy_pass_through_unchanged()
    {
        var (controller, captured) = MakeController();
        var settings = new PluginSettings
        {
            SecurityMode = MessageSecurityMode.SignAndEncrypt,
            SecurityPolicyUri = SecurityPolicies.Basic256Sha256
        };

        await ConnectAsync(controller, settings);

        Assert.Equal(MessageSecurityMode.SignAndEncrypt, captured()!.SecurityMode);
        Assert.Equal(SecurityPolicies.Basic256Sha256, captured()!.SecurityPolicyUri);
    }

    [Fact]
    public async Task Anonymous_identity_needs_no_credential_lookup()
    {
        var (controller, captured) = MakeController();
        await ConnectAsync(controller, new PluginSettings { Identity = IdentityKind.Anonymous });

        Assert.IsType<PeaUserIdentity.AnonymousIdentity>(captured()!.Identity);
    }

    [Fact]
    public async Task UserName_identity_resolves_its_password_from_the_credential_store()
    {
        var credentials = new FakeCredentialStore();
        credentials.Seed(new StoredCredential("operator", "s3cret"));
        var (controller, captured) = MakeController(credentials);

        await ConnectAsync(controller, new PluginSettings
        {
            Identity = IdentityKind.UserName,
            IdentityUserName = "operator"
        });

        var identity = Assert.IsType<PeaUserIdentity.UserName>(captured()!.Identity);
        Assert.Equal("operator", identity.User);
        Assert.Equal("s3cret", identity.Password);
    }

    [Fact]
    public async Task UserName_identity_falls_back_to_anonymous_when_nothing_is_stored()
    {
        var (controller, captured) = MakeController(new FakeCredentialStore()); // nothing seeded
        await ConnectAsync(controller, new PluginSettings
        {
            Identity = IdentityKind.UserName,
            IdentityUserName = "operator"
        });

        Assert.IsType<PeaUserIdentity.AnonymousIdentity>(captured()!.Identity);
    }

    [Fact]
    public async Task Subscription_and_retry_fields_map_field_for_field()
    {
        var (controller, captured) = MakeController();
        var settings = new PluginSettings
        {
            PublishingInterval = TimeSpan.FromMilliseconds(1234),
            SamplingInterval = TimeSpan.FromMilliseconds(567),
            QueueSize = 9,
            DiscardOldest = false,
            KeepAliveCount = 15,
            LifetimeCount = 1500,
            ReconnectPeriod = TimeSpan.FromSeconds(8),
            RetryAttempts = 7,
            RetryInitialDelay = TimeSpan.FromSeconds(3),
            RetryMaxDelay = TimeSpan.FromSeconds(60),
            RetryAttemptTimeout = TimeSpan.FromSeconds(25)
        };

        await ConnectAsync(controller, settings);

        var options = captured()!;
        Assert.Equal(TimeSpan.FromMilliseconds(1234), options.Subscription.PublishingInterval);
        Assert.Equal(TimeSpan.FromMilliseconds(567), options.Subscription.SamplingInterval);
        Assert.Equal(9u, options.Subscription.QueueSize);
        Assert.False(options.Subscription.DiscardOldest);
        Assert.Equal(15u, options.Subscription.KeepAliveCount);
        Assert.Equal(1500u, options.Subscription.LifetimeCount);
        Assert.Equal(TimeSpan.FromSeconds(8), options.Subscription.ReconnectPeriod);

        Assert.Equal(7, options.InitialConnect.Attempts);
        Assert.Equal(TimeSpan.FromSeconds(3), options.InitialConnect.InitialDelay);
        Assert.Equal(TimeSpan.FromSeconds(60), options.InitialConnect.MaxDelay);
        Assert.Equal(TimeSpan.FromSeconds(25), options.InitialConnect.AttemptTimeout);
    }

    [Fact]
    public async Task Session_scoped_fields_pass_through_from_the_caller_not_settings()
    {
        var (controller, captured) = MakeController();
        await ConnectAsync(controller, new PluginSettings());

        Assert.Equal("test-session", captured()!.SessionName);
        Assert.Equal("test-app", captured()!.ApplicationName);
        Assert.Equal(TimeSpan.FromSeconds(42), captured()!.SessionTimeout);
    }
}

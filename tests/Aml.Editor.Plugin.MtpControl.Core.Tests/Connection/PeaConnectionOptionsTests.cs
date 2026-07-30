using Xunit;
using Opc.Ua;
using Aml.Editor.Plugin.MtpControl.Core.Connection;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

public class PeaConnectionOptionsTests
{
    private static PeaConnectionOptions Valid() => new(
        EndpointUrl: "opc.tcp://localhost:4840",
        SecurityMode: MessageSecurityMode.None,
        SecurityPolicyUri: SecurityPolicies.None,
        Identity: PeaUserIdentity.Anonymous,
        ApplicationName: "MtpControl",
        SessionName: "MtpControl",
        SessionTimeout: TimeSpan.FromSeconds(60),
        InitialConnect: RetryOptions.Default,
        Subscription: SubscriptionOptions.Default,
        Pki: PkiPaths.Default);

    [Fact]
    public void A_well_formed_set_of_options_validates() => Valid().Validate();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("http://localhost")]      // wrong scheme
    [InlineData("not a url")]
    public void A_bad_endpoint_url_is_rejected(string url)
        => Assert.Throws<ArgumentException>(() => (Valid() with { EndpointUrl = url }).Validate());

    [Fact]
    public void A_non_positive_session_timeout_is_rejected()
        => Assert.Throws<ArgumentException>(
            () => (Valid() with { SessionTimeout = TimeSpan.Zero }).Validate());

    [Fact]
    public void Security_mode_None_requires_policy_None_and_vice_versa()
    {
        Assert.Throws<ArgumentException>(() =>
            (Valid() with { SecurityMode = MessageSecurityMode.SignAndEncrypt }).Validate());

        Assert.Throws<ArgumentException>(() =>
            (Valid() with { SecurityPolicyUri = SecurityPolicies.Basic256Sha256 }).Validate());
    }

    [Fact]
    public void A_signing_mode_with_a_real_policy_validates()
        => (Valid() with
        {
            SecurityMode = MessageSecurityMode.SignAndEncrypt,
            SecurityPolicyUri = SecurityPolicies.Basic256Sha256
        }).Validate();

    [Fact]
    public void Retry_options_reject_a_non_positive_attempt_count()
        => Assert.Throws<ArgumentException>(
            () => (Valid() with { InitialConnect = RetryOptions.Default with { Attempts = 0 } })
                .Validate());

    [Fact]
    public void A_username_identity_requires_a_user_name()
        => Assert.Throws<ArgumentException>(() =>
            (Valid() with { Identity = new PeaUserIdentity.UserName("", "pw") }).Validate());

    [Fact]
    public void Retry_delays_grow_and_are_capped()
    {
        var options = new RetryOptions(Attempts: 5, InitialDelay: TimeSpan.FromMilliseconds(100),
            MaxDelay: TimeSpan.FromMilliseconds(400), AttemptTimeout: TimeSpan.FromSeconds(5));

        var delays = options.Delays().ToList();

        Assert.Equal(4, delays.Count); // one fewer wait than attempts
        Assert.Equal([100, 200, 400, 400], delays.Select(d => (int)d.TotalMilliseconds));
    }
}

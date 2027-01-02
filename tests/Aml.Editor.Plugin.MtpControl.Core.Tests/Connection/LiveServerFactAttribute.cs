using System.Runtime.CompilerServices;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

/// <summary>
/// A Fact that runs only when MTPCONTROL_TEST_ENDPOINT names a reachable OPC UA server, so the
/// suite stays green where no PEA exists. xUnit evaluates Skip at discovery, so setting
/// it in the constructor is enough.
/// </summary>
/// <remarks>
/// Prefer the literal 127.0.0.1 over localhost. Where Siemens TIA Portal is installed it also
/// installs the OPC Foundation Local Discovery Server, which holds port 4840 on the IPv6 wildcard
/// as well as the IPv4 one; CODESYS Control Win V3 binds IPv4 only, and Windows resolves localhost
/// to ::1 first, so localhost reaches the discovery server and fails with BadSecureChannelClosed
/// at session creation. See docs/manual-test.md.
/// </remarks>
public sealed class LiveServerFactAttribute : FactAttribute
{
    internal const string EndpointVariable = "MTPCONTROL_TEST_ENDPOINT";

    public LiveServerFactAttribute(
        [CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
    {
        if (string.IsNullOrWhiteSpace(Endpoint))
            Skip = $"Set {EndpointVariable} (e.g. opc.tcp://127.0.0.1:4840) to run live-server tests.";
    }

    internal static string? Endpoint => Environment.GetEnvironmentVariable(EndpointVariable);
}

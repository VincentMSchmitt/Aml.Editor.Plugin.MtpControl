using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

/// <summary>
/// A Fact that runs only when MTPCONTROL_TEST_ENDPOINT names a reachable OPC UA server, so the
/// suite stays green where no PEA exists (spec §8.2). xUnit evaluates Skip at discovery, so setting
/// it in the constructor is enough.
/// </summary>
public sealed class LiveServerFactAttribute : FactAttribute
{
    internal const string EndpointVariable = "MTPCONTROL_TEST_ENDPOINT";

    public LiveServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Endpoint))
            Skip = $"Set {EndpointVariable} (e.g. opc.tcp://localhost:4840) to run live-server tests.";
    }

    internal static string? Endpoint => Environment.GetEnvironmentVariable(EndpointVariable);
}

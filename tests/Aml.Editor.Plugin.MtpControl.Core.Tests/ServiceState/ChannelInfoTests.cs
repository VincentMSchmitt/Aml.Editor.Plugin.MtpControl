using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.ServiceState;

public class ChannelInfoTests
{
    [Fact]
    public void Zero_decodes_as_Operator()
    {
        var info = ChannelInfo.From(0);
        Assert.Equal("Operator", info.DisplayName);
        Assert.Equal(0u, info.Value);
    }

    [Fact]
    public void One_decodes_as_Automatic()
    {
        var info = ChannelInfo.From(1);
        Assert.Equal("Automatic", info.DisplayName);
    }

    [Fact]
    public void An_unrecognised_value_is_never_guessed()
    {
        var info = ChannelInfo.From(7);
        Assert.Equal("Unknown (0x7)", info.DisplayName);
        Assert.Equal(7u, info.Value);
    }
}

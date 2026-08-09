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

    [Theory]
    [InlineData(0u)]
    [InlineData(1u)]
    public void Recognised_values_say_so(uint raw) =>
        Assert.True(ChannelInfo.From(raw).IsRecognised);

    [Theory]
    [InlineData(2u)]
    [InlineData(0xFFu)]
    public void Unrecognised_values_say_so_without_the_caller_parsing_DisplayName(uint raw) =>
        Assert.False(ChannelInfo.From(raw).IsRecognised);
}

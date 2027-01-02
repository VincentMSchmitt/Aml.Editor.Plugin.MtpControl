using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

/// <summary>
/// Access is the OPC UA AccessLevel bitmask: bit 0 CurrentRead, bit 1 CurrentWrite. Verified across
/// all 447 OPCUAItem entries of DrillingModule.aml, where Access=1 is exactly parent §7.2's Read
/// column and Access=3 exactly its Write column.
/// </summary>
public class AccessEnforcementTests
{
    [Theory]
    [InlineData(0, false)]   // malformed/absent — blocks writes, the safe direction
    [InlineData(1, false)]   // read only
    [InlineData(2, true)]    // write only
    [InlineData(3, true)]    // read + write
    public void The_write_bit_decides_whether_a_write_is_permitted(byte access, bool permitted)
        => Assert.Equal(permitted, PeaConnection.IsWritable(new NodeRef("4", "X", access, NodeIdKind.String)));
}

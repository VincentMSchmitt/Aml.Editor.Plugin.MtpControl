namespace Aml.Editor.Plugin.MtpControl.Core.ServiceState;

/// <summary>
/// A decoded <c>StateChannel</c>/<c>SrcChannel</c> reading — which channel currently holds write
/// access to the mode/source Op variable (parent spec §7.3: "read-only indicators, never
/// controls").
///
/// <b>Provisional:</b> 0 = Operator, 1 = Automatic, per VDI/VDE 2658 Blatt 4's channel semantics —
/// not yet cross-checked against a live PEA (design spec §2.3). Verify against the vendor HMI in
/// manual testing (docs/manual-test.md) and correct this mapping if it disagrees. An unrecognised
/// value is never guessed, matching <see cref="ServiceStateInfo"/>'s rule.
/// </summary>
public readonly record struct ChannelInfo(uint Value, string DisplayName, bool IsRecognised)
{
    public static ChannelInfo From(uint raw) => raw switch
    {
        0 => new ChannelInfo(raw, "Operator", IsRecognised: true),
        1 => new ChannelInfo(raw, "Automatic", IsRecognised: true),
        _ => new ChannelInfo(raw, $"Unknown (0x{raw:X})", IsRecognised: false)
    };
}

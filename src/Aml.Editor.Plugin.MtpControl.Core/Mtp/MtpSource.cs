namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// Where the loaded MTP came from. This selects the endpoint write-back strategy (spec §6.3):
/// an editor document is edited in place and saved by the editor, a picked container is repacked.
/// </summary>
public abstract record MtpSource
{
    private MtpSource() { }

    public sealed record EditorDocument(string Path) : MtpSource;

    public sealed record Container(string Path) : MtpSource;
}

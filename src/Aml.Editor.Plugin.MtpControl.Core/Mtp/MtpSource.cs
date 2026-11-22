namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// Where the loaded MTP came from. This selects the endpoint write-back strategy (spec §6.3):
/// an editor document is edited in place and saved by the editor, a picked container is repacked.
/// </summary>
public abstract record MtpSource
{
    private MtpSource() { }

    /// <summary>The editor's own live document, edited in place and saved by the editor.</summary>
    /// <param name="Path">Path of the document as the editor knows it.</param>
    public sealed record EditorDocument(string Path) : MtpSource;

    /// <summary>A container the user picked, written back by repacking it.</summary>
    /// <param name="Path">Full path of the picked container.</param>
    public sealed record Container(string Path) : MtpSource;
}

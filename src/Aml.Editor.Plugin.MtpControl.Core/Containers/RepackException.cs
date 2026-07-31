namespace Aml.Editor.Plugin.MtpControl.Core.Containers;

/// <summary>Raised when a container cannot be safely repacked — an unrecognized part, a missing
/// manifest, or a post-build verification failure. The original container is never touched when
/// this is thrown.</summary>
public class RepackException : Exception
{
    public RepackException(string message) : base(message) { }
}

namespace Aml.Editor.Plugin.MtpControl.Core.Containers;

/// <summary>Raised when a container cannot be safely repacked — an unrecognized part, a missing
/// manifest, or a post-build verification failure. The original container is never touched when
/// this is thrown.</summary>
public class RepackException : Exception
{
    /// <summary>Creates the exception with a message written to be shown to the user directly.</summary>
    /// <param name="message">Why the repack was refused or failed verification.</param>
    public RepackException(string message) : base(message) { }
}

namespace Aml.Editor.Plugin.MtpControl.Core.Containers;

/// <summary>Raised when a file is not a readable MTP/AMLX container or bare AML document.</summary>
public class ContainerFormatException : Exception
{
    /// <summary>Creates the exception with a message written to be shown to the user directly.</summary>
    /// <param name="message">What about the file could not be read.</param>
    public ContainerFormatException(string message) : base(message) { }
}

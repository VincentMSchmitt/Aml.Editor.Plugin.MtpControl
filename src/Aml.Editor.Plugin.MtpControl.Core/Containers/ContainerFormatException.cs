namespace Aml.Editor.Plugin.MtpControl.Core.Containers;

/// <summary>Raised when a file is not a readable MTP/AMLX container or bare AML document.</summary>
public class ContainerFormatException : Exception
{
    public ContainerFormatException(string message) : base(message) { }
}

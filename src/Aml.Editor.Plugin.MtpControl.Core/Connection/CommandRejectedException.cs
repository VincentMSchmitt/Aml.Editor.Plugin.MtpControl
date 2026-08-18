using Opc.Ua;

namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>The server returned a Bad status for a write.</summary>
public sealed class CommandRejectedException(StatusCode status, string message) : Exception(message)
{
    public StatusCode Status { get; } = status;
}

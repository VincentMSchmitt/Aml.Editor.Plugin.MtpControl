using Opc.Ua;

namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>The server returned a Bad status for a write.</summary>
public sealed class CommandRejectedException(StatusCode status, string message) : Exception(message)
{
    /// <summary>The OPC UA status the server returned, for callers that branch on the specific code.</summary>
    public StatusCode Status { get; } = status;
}

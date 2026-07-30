namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// Where a connect attempt died. Each phase implies a different remedy, which is why
/// <c>Configuration</c> and <c>Resolution</c> are not folded into their neighbours (spec §7).
/// </summary>
public enum ConnectionPhase
{
    /// <summary>Building or validating the ApplicationConfiguration — e.g. an unwritable PKI path.</summary>
    Configuration,

    /// <summary>The client's own certificate, or the server certificate's trust decision.</summary>
    Certificate,

    /// <summary>Endpoint discovery, or no endpoint matching the requested mode and policy.</summary>
    Discovery,

    /// <summary>Creating the session — bad credentials, timeout, server refusal.</summary>
    Session,

    /// <summary>Binding the MTP's nodes to the server's namespace table.</summary>
    Resolution
}

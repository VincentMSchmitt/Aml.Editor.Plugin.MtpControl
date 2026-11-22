namespace Aml.Editor.Plugin.MtpControl.Core.ServiceState;

/// <summary>
/// A decoded <c>CommandEn</c> reading — which commands the PEA permits right now. This is live
/// authorization from the machine, not a static capability list: the MTP file supplies structure,
/// the running PEA supplies permission.
/// </summary>
public readonly record struct CommandPermissions(uint Mask)
{
    /// <summary>Wraps a raw <c>CommandEn</c> reading.</summary>
    /// <param name="raw">The mask as read from the PEA.</param>
    /// <returns>The permission mask.</returns>
    public static CommandPermissions From(uint raw) => new(raw);

    /// <summary>Never permits <see cref="ServiceCommand.None"/>.</summary>
    public bool Permits(ServiceCommand command) =>
        command != ServiceCommand.None && (Mask & (uint)command) == (uint)command;
}

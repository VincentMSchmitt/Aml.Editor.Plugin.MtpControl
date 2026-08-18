namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// A write was attempted that the panel should already have prevented — here, to a node whose MTP
/// Access byte lacks the write bit. A guard against a caller bug, not a user-facing path.
/// </summary>
public sealed class CommandNotPermittedException(string message) : Exception(message);

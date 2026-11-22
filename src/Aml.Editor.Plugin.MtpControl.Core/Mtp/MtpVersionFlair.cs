namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>The colour family the version flair takes.</summary>
public enum MtpVersionFlairTone
{
    /// <summary>Green: the file declares a supported version and is read as it.</summary>
    Supported,

    /// <summary>Yellow: read, but on a weaker footing — inferred from the structure, or forced by the user.</summary>
    Caution,

    /// <summary>Red: refused, nothing is read.</summary>
    Refused,
}

/// <summary>Everything the footer's version flair shows, decided in one place so the view has no logic.</summary>
/// <param name="IsVisible">False when no MTP is loaded — a document that is no MTP at all has no version to show.</param>
/// <param name="Label">The chip's text, e.g. <c>MTP 2.0</c> or <c>File 2.0 · Using 1.1 (forced)</c>.</param>
/// <param name="Tone">Its colour family.</param>
/// <param name="ToolTip">The full declaration, why it was read the way it was, and any refusal reason.</param>
/// <param name="HasMenu">
/// Whether the chip offers the override menu at all: false only for a file whose declared version can never be
/// forced (<see cref="MtpVersionInfo.CanForce"/>).
/// </param>
/// <param name="IsMenuEnabled">Whether the menu can be opened now — never while a connection is live or being made.</param>
/// <param name="AutoItemLabel">The menu's automatic entry, e.g. <c>Auto (detected: 2.0)</c>.</param>
/// <param name="ForcedVersion">The version the user forced, or null on automatic — which menu entry is checked.</param>
public sealed record MtpVersionFlair(
    bool IsVisible,
    string Label,
    MtpVersionFlairTone Tone,
    string ToolTip,
    bool HasMenu,
    bool IsMenuEnabled,
    string AutoItemLabel,
    MtpVersion? ForcedVersion)
{
    /// <summary>The flair when there is nothing to show.</summary>
    public static MtpVersionFlair Hidden { get; } =
        new(false, string.Empty, MtpVersionFlairTone.Supported, string.Empty, false, false, string.Empty, null);
}

/// <summary>
/// Projects a version decision onto the footer flair (design note <i>MTP Version Support</i> §3). Pure, so the
/// five states — declared, inferred, forced, refused but forceable, refused — are unit-tested rather than left to
/// the untested WPF shell.
/// </summary>
public static class MtpVersionFlairProjection
{
    /// <summary>The flair for a version decision.</summary>
    /// <param name="version">The loaded document's version decision, or null when nothing is loaded.</param>
    /// <param name="isMtp">Whether the loaded document is an MTP at all — has a <c>ModuleTypePackage</c>.</param>
    /// <param name="isConnected">Whether a connection is live or being made; the menu is disabled then.</param>
    /// <returns>What the flair shows.</returns>
    public static MtpVersionFlair Project(MtpVersionInfo? version, bool isMtp, bool isConnected)
    {
        if (version is null || !isMtp) return MtpVersionFlair.Hidden;

        var declaration = version.DeclaredId is { } id
            ? $"Declared: {id} {version.DeclaredVersion}"
            : "No manifest version declared.";

        var (label, tone, explanation) = version switch
        {
            { Source: VersionSource.Forced, InUse: { } inUse } => Forced(version, inUse),

            { InUse: { } inUse, Source: VersionSource.Inferred } => (
                $"MTP {Name(inUse)} (inferred)",
                MtpVersionFlairTone.Caution,
                $"Inferred from the aspect structure: {Structure(inUse)}."),

            { InUse: { } inUse } => ($"MTP {Name(inUse)}", MtpVersionFlairTone.Supported, (string?)null),

            { Source: VersionSource.Declared } => (
                $"{DeclaredName(version.DeclaredVersion)} · not supported",
                MtpVersionFlairTone.Refused,
                version.RefusalReason),

            _ => ("MTP version unknown", MtpVersionFlairTone.Refused, version.RefusalReason),
        };

        var hasMenu = version.CanForce;
        var lines = new List<string> { declaration };
        if (!string.IsNullOrWhiteSpace(explanation)) lines.Add(explanation);
        if (hasMenu && isConnected) lines.Add("Disconnect to change the version this file is read as.");

        return new MtpVersionFlair(
            IsVisible: true,
            Label: label,
            Tone: tone,
            ToolTip: string.Join(Environment.NewLine, lines),
            HasMenu: hasMenu,
            IsMenuEnabled: hasMenu && !isConnected,
            AutoItemLabel: version.FileVersion is { } detected ? $"Auto (detected: {Name(detected)})" : "Auto (not detected)",
            ForcedVersion: version.Source == VersionSource.Forced ? version.InUse : null);
    }

    private static (string Label, MtpVersionFlairTone Tone, string? Explanation) Forced(MtpVersionInfo version, MtpVersion inUse)
    {
        var label = version.FileVersion switch
        {
            null => $"Using {Name(inUse)} (forced)",
            { } file when file == inUse => $"MTP {Name(inUse)} (forced)",
            { } file => $"File {Name(file)} · Using {Name(inUse)} (forced)",
        };

        var auto = version.FileVersion is { } detected
            ? $"Auto reads it as MTP {Name(detected)}."
            : "Auto cannot tell which version it is.";

        return (label, MtpVersionFlairTone.Caution, $"Read as MTP {Name(inUse)} because you chose it. {auto}");
    }

    private static string Name(MtpVersion version) => version switch
    {
        MtpVersion.Mtp11 => "1.1",
        MtpVersion.Mtp20 => "2.0",
        _ => version.ToString(),
    };

    private static string Structure(MtpVersion version) => version switch
    {
        MtpVersion.Mtp11 => "CommunicationSet (MTP 1.1)",
        MtpVersion.Mtp20 => "DataAssemblySet and ServerAssemblySet (MTP 2.0)",
        _ => version.ToString(),
    };

    /// <summary>
    /// "MTP 1.2" from a declared manifest version "1.2.0": both manifest families number their manifest after the
    /// MTP release (2658-1 manifest 1.1.0 is MTP 1.1, Manifest.Base 2.0.0 is MTP 2.0).
    /// </summary>
    private static string DeclaredName(string? declaredVersion)
    {
        var parts = declaredVersion?.Split('.') ?? [];
        return parts.Length >= 2 && int.TryParse(parts[0], out var major) && int.TryParse(parts[1], out var minor)
            ? $"MTP {major}.{minor}"
            : "MTP version";
    }
}

namespace Aml.Editor.Plugin.MtpControl.Core.Containers;

/// <summary>
/// Maps an extracted temp .aml back to the .mtp container it came from. Provenance is recorded at
/// the moment this plugin creates the file, so unlike the path-echo comparison this replaces, it
/// cannot be lost to the order in which the host happens to fire its document callbacks.
/// </summary>
public sealed class ContainerOriginRegistry
{
    private readonly Dictionary<string, string> _origins = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Records that <paramref name="extractedAmlPath"/> was extracted from
    /// <paramref name="containerPath"/>. Registering the same extracted path twice overwrites —
    /// reopening a container after an edit is ordinary, not an error.</summary>
    /// <summary>Records which container an extracted AML file came from.</summary>
    /// <param name="extractedAmlPath">The temp AML file handed to the editor.</param>
    /// <param name="containerPath">The container it was extracted from.</param>
    public void Register(string extractedAmlPath, string containerPath)
    {
        if (Normalize(extractedAmlPath) is not { } key) return;
        _origins[key] = containerPath;
    }

    /// <summary>The container <paramref name="amlPath"/> came from, or null if this plugin did not
    /// extract it. A null, blank or unusable path is a miss, never an exception — callers ask this
    /// about every path the host hands them.</summary>
    /// <summary>Looks up the container an AML file came from.</summary>
    /// <param name="amlPath">The AML file to look up; null is accepted and yields null.</param>
    /// <returns>The originating container's path, or null if this file was not extracted by us.</returns>
    public string? TryGetContainer(string? amlPath)
    {
        if (Normalize(amlPath) is not { } key) return null;
        return _origins.TryGetValue(key, out var containerPath) ? containerPath : null;
    }

    /// <summary>Drops one entry, so a closed document stops being repackable.</summary>
    /// <param name="amlPath">The AML file to forget; null is accepted and does nothing.</param>
    public void Forget(string? amlPath)
    {
        if (Normalize(amlPath) is not { } key) return;
        _origins.Remove(key);
    }

    /// <summary>Drops every entry. Used when the plugin deactivates.</summary>
    public void Clear() => _origins.Clear();

    /// <summary>Full-path normalisation so that differing but equivalent spellings of the same file
    /// agree. Mirrors <see cref="TempAmlWorkspace.IsTempCopy"/>'s tolerance of unusable input.</summary>
    private static string? Normalize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try { return Path.GetFullPath(path); }
        catch (Exception) { return null; }
    }
}

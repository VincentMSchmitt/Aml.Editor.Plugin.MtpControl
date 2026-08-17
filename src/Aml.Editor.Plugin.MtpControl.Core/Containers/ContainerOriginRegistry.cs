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
    public void Register(string extractedAmlPath, string containerPath)
    {
        if (Normalize(extractedAmlPath) is not { } key) return;
        _origins[key] = containerPath;
    }

    /// <summary>The container <paramref name="amlPath"/> came from, or null if this plugin did not
    /// extract it. A null, blank or unusable path is a miss, never an exception — callers ask this
    /// about every path the host hands them.</summary>
    public string? TryGetContainer(string? amlPath)
    {
        if (Normalize(amlPath) is not { } key) return null;
        return _origins.TryGetValue(key, out var containerPath) ? containerPath : null;
    }

    public void Forget(string? amlPath)
    {
        if (Normalize(amlPath) is not { } key) return;
        _origins.Remove(key);
    }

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

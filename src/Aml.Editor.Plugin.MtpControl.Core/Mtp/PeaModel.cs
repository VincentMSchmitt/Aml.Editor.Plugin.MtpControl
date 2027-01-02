namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// <paramref name="Warnings"/> names every node the extractor could not resolve and why — a blank
/// ID-link target, a dangling <c>ExternalInterface</c> reference, a missing <c>Identifier</c> or
/// <c>Namespace</c>, or a service/procedure whose <c>RefID</c> matches no instance. These are
/// degradations, not failures (see <see cref="ExtractionResult{T}"/>): the model still extracts,
/// and the panel renders the affected service or procedure as present-but-uncontrollable with the
/// reason shown (spec §8). An empty list means every link in the document resolved.
/// </summary>
public sealed record PeaModel(
    string? ModuleName,
    IReadOnlyList<ServiceModel> Services,
    IReadOnlyList<EndpointCandidate> EndpointCandidates,
    IReadOnlyList<string> Warnings)
{
    /// <summary>
    /// The version decision this model was read under. Set by <see cref="MtpLoader"/>; null when the model
    /// came straight from <see cref="MtpModelExtractor.Extract"/> with an explicitly chosen profile.
    /// </summary>
    public MtpVersionInfo? Version { get; init; }

    /// <summary>
    /// The finding that explains why the file has no services, for the empty panel. Null when the file has
    /// services, or has none without a fault that explains it.
    /// </summary>
    public string? NoServicesReason => Services.Count > 0
        ? null
        : Warnings.FirstOrDefault(w => w.Contains(ConformanceChecker.NoServicesConsequence, StringComparison.Ordinal));
}

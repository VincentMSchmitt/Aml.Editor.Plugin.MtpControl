using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl.Core.Endpoint;

/// <summary>
/// Writes an edited endpoint URL into the CAEX element identified by <see cref="EndpointCandidate.ElementId"/>.
/// Selected by <see cref="MtpSource"/> — <see cref="PeaController.WriteEndpointToDocumentAsync"/> picks
/// whichever implementation's <see cref="AppliesTo"/> matches (design spec §6.3).
/// </summary>
public interface IEndpointWriter
{
    bool AppliesTo(MtpSource source);

    Task<EndpointWriteResult> WriteAsync(
        CAEXDocument document, string elementId, string endpointUrl, CancellationToken ct);
}

public enum EndpointWriteOutcome
{
    /// <summary>An ordinary editor edit — the document's own dirty flag and undo cover it.</summary>
    Applied,

    /// <summary>Same document edit, but the container it came from now needs an explicit Repack.</summary>
    AppliedContainerOutOfDate
}

public sealed record EndpointWriteResult(EndpointWriteOutcome Outcome);

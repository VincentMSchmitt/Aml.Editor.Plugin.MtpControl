using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl.Core.Endpoint;

/// <summary>
/// Writes an edited endpoint URL into the CAEX element identified by <see cref="EndpointCandidate.ElementId"/>.
/// Selected by <see cref="MtpSource"/> — <see cref="Pea.PeaController.WriteEndpointToDocumentAsync"/> picks
/// whichever implementation's <see cref="AppliesTo"/> matches (design spec §6.3).
/// </summary>
public interface IEndpointWriter
{
    /// <summary>Whether this writer is the right strategy for where the MTP came from.</summary>
    /// <param name="source">Where the loaded MTP came from.</param>
    /// <returns>True when this implementation should handle the write.</returns>
    bool AppliesTo(MtpSource source);

    /// <summary>Writes the endpoint URL into the document.</summary>
    /// <param name="document">The CAEX document to edit.</param>
    /// <param name="elementId">The element whose endpoint URL is being replaced.</param>
    /// <param name="endpointUrl">The new URL.</param>
    /// <param name="ct">Cancels the write.</param>
    /// <returns>Whether the edit alone is enough, or the container is now out of date.</returns>
    Task<EndpointWriteResult> WriteAsync(
        CAEXDocument document, string elementId, string endpointUrl, CancellationToken ct);
}

/// <summary>What an endpoint write leaves behind for the user to do.</summary>
public enum EndpointWriteOutcome
{
    /// <summary>An ordinary editor edit — the document's own dirty flag and undo cover it.</summary>
    Applied,

    /// <summary>Same document edit, but the container it came from now needs an explicit Repack.</summary>
    AppliedContainerOutOfDate
}

/// <summary>The result of writing an endpoint URL back into a document.</summary>
/// <param name="Outcome">Whether a follow-up Repack is still required.</param>
public sealed record EndpointWriteResult(EndpointWriteOutcome Outcome);

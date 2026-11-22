using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl.Core.Endpoint;

/// <summary>
/// Writes the endpoint into a document that came from a picked container. The edit alone is not
/// enough — the container on disk is stale until it is repacked, which the outcome says.
/// </summary>
public sealed class ContainerRepackEndpointWriter : IEndpointWriter
{
    /// <inheritdoc />
    public bool AppliesTo(MtpSource source) => source is MtpSource.Container;

    /// <inheritdoc />
    public Task<EndpointWriteResult> WriteAsync(
        CAEXDocument document, string elementId, string endpointUrl, CancellationToken ct)
    {
        EndpointAttributeWriter.SetEndpoint(document, elementId, endpointUrl);
        return Task.FromResult(new EndpointWriteResult(EndpointWriteOutcome.AppliedContainerOutOfDate));
    }
}

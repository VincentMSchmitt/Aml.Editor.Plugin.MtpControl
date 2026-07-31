using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl.Core.Endpoint;

public sealed class ContainerRepackEndpointWriter : IEndpointWriter
{
    public bool AppliesTo(MtpSource source) => source is MtpSource.Container;

    public Task<EndpointWriteResult> WriteAsync(
        CAEXDocument document, string elementId, string endpointUrl, CancellationToken ct)
    {
        EndpointAttributeWriter.SetEndpoint(document, elementId, endpointUrl);
        return Task.FromResult(new EndpointWriteResult(EndpointWriteOutcome.AppliedContainerOutOfDate));
    }
}

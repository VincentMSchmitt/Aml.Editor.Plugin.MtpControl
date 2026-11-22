using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl.Core.Endpoint;

/// <summary>
/// Writes the endpoint into the editor's own live document, where the editor's dirty flag and
/// undo stack cover the change like any other edit.
/// </summary>
public sealed class EditorDocumentEndpointWriter : IEndpointWriter
{
    /// <inheritdoc />
    public bool AppliesTo(MtpSource source) => source is MtpSource.EditorDocument;

    /// <inheritdoc />
    public Task<EndpointWriteResult> WriteAsync(
        CAEXDocument document, string elementId, string endpointUrl, CancellationToken ct)
    {
        EndpointAttributeWriter.SetEndpoint(document, elementId, endpointUrl);
        return Task.FromResult(new EndpointWriteResult(EndpointWriteOutcome.Applied));
    }
}

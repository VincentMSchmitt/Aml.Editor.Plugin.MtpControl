using Aml.Engine.CAEX;
using Aml.Engine.CAEX.Extensions;

namespace Aml.Editor.Plugin.MtpControl.Core.Endpoint;

/// <summary>
/// The one place the <c>Endpoint</c> attribute is ever mutated, shared by both
/// <see cref="IEndpointWriter"/> implementations — parent spec §6.1's "one document, not two" means
/// there is exactly one write path regardless of where the MTP came from.
/// </summary>
internal static class EndpointAttributeWriter
{
    public static void SetEndpoint(CAEXDocument document, string elementId, string url)
    {
        var element = document.CAEXFile.InstanceHierarchy
            .SelectMany(h => h.Descendants<InternalElementType>())
            .FirstOrDefault(e => e.ID == elementId)
            ?? throw new InvalidOperationException($"No element with ID '{elementId}' found in the document.");

        var attribute = element.Attribute["Endpoint"]
            ?? throw new InvalidOperationException($"Element '{elementId}' has no 'Endpoint' attribute.");
        attribute.Value = url;
    }
}

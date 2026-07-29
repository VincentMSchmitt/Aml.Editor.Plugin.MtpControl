using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Engine.CAEX;
using Aml.Engine.CAEX.Extensions;

namespace Aml.Editor.Plugin.MtpControl.Core.Endpoint;

/// <summary>
/// Finds the OPC UA servers an MTP declares. Verified against both sample files: the endpoint
/// lives on the <c>Endpoint</c> attribute of an element whose system-unit-class path is
/// <c>MTPCommunicationSUCLib/ServerAssembly/OPCUAServer</c>, inside the communication aspect's
/// <c>SourceList</c>.
/// </summary>
public static class EndpointResolver
{
    private const string OpcUaServerSucPath = "MTPCommunicationSUCLib/ServerAssembly/OPCUAServer";

    private const string EndpointAttributeName = "Endpoint";

    /// <summary>
    /// Never throws and never partially fails: a document declaring no server yields an empty
    /// list, which the panel presents as an empty, editable endpoint field.
    /// </summary>
    public static IReadOnlyList<EndpointCandidate> Resolve(CAEXDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var candidates = new List<EndpointCandidate>();

        foreach (var hierarchy in document.CAEXFile.InstanceHierarchy)
        {
            foreach (var element in hierarchy.Descendants<InternalElementType>())
            {
                if (element.RefBaseSystemUnitPath != OpcUaServerSucPath) continue;

                var url = element.Attribute[EndpointAttributeName]?.Value;
                if (string.IsNullOrWhiteSpace(url)) continue;

                candidates.Add(new EndpointCandidate(
                    ElementName: element.Name ?? string.Empty,
                    ElementId: element.ID ?? string.Empty,
                    Url: url.Trim()));
            }
        }

        return candidates;
    }
}

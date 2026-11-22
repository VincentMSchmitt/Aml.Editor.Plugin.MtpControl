using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;
using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl.Core.Endpoint;

/// <summary>
/// Finds the OPC UA servers an MTP declares: the <c>Endpoint</c> attribute of each server element the
/// profile's <see cref="MtpProfile.LocateServers"/> returns. In MTP 1.1 that is an element of class
/// <c>MTPCommunicationSUCLib/ServerAssembly/OPCUAServer</c> inside the communication aspect's
/// <c>SourceList</c> — verified against both sample files; in MTP 2.0 it is an element of class
/// <c>MTPServerAssemblySUCLib/ServerAssembly/OPCUAServer</c> in the hierarchy the <c>ServerAssemblySet</c>
/// references — verified against the TIA Portal 2.0 export.
/// </summary>
public static class EndpointResolver
{
    private const string EndpointAttributeName = "Endpoint";

    /// <summary>
    /// Never throws and never partially fails: a document declaring no server — or no
    /// <c>ModuleTypePackage</c> to declare one in — yields an empty list, which the panel presents as an
    /// empty, editable endpoint field.
    /// </summary>
    /// <param name="document">The MTP document to read.</param>
    /// <param name="profile">The version profile that knows where its servers are.</param>
    /// <returns>One candidate per declared server with a non-blank endpoint, in document order.</returns>
    public static IReadOnlyList<EndpointCandidate> Resolve(CAEXDocument document, MtpProfile profile)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(profile);

        var moduleTypePackage = MtpModelExtractor.FindModuleTypePackage(document);
        if (moduleTypePackage is null) return [];

        var candidates = new List<EndpointCandidate>();

        foreach (var element in profile.LocateServers(document, moduleTypePackage))
        {
            var url = element.Attribute[EndpointAttributeName]?.Value;
            if (string.IsNullOrWhiteSpace(url)) continue;

            candidates.Add(new EndpointCandidate(
                ElementName: element.Name ?? string.Empty,
                ElementId: element.ID ?? string.Empty,
                Url: url.Trim()));
        }

        return candidates;
    }
}

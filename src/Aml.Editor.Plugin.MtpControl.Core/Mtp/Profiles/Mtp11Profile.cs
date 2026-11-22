using Aml.Engine.CAEX;
using Aml.Engine.CAEX.Extensions;

namespace Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

/// <summary>
/// MTP 1.1 — VDI/VDE/NAMUR 2658. The plugin's original reading algorithm, moved here unchanged.
///
/// Both locate steps scan the whole document by class path rather than walking
/// <c>CommunicationSet → InstanceList / SourceList</c>: that is what the extractor and the endpoint resolver
/// did before profiles existed, and narrowing the scope here would change which elements a file yields.
/// </summary>
public sealed class Mtp11Profile : MtpProfile
{
    private Mtp11Profile()
    {
    }

    /// <summary>The single instance; the profile holds no state.</summary>
    public static Mtp11Profile Instance { get; } = new();

    /// <inheritdoc />
    public override MtpVersion Version => MtpVersion.Mtp11;

    /// <inheritdoc />
    public override string CitedStandard => "VDI/VDE/NAMUR 2658";

    /// <inheritdoc />
    public override string ServiceControlSuc => "MTPDataObjectSUCLib/DataAssembly/ServiceElement/ServiceControl";

    /// <inheritdoc />
    public override string ProcedureHealthViewSuc =>
        "MTPDataObjectSUCLib/DataAssembly/ServiceElement/ProcedureHealthView";

    /// <inheritdoc />
    public override string OpcUaItemClass => "MTPCommunicationICLib/DataItem/OPCUAItem";

    /// <inheritdoc />
    public override string OpcUaServerSuc => "MTPCommunicationSUCLib/ServerAssembly/OPCUAServer";

    /// <inheritdoc />
    public override IEnumerable<InternalElementType> LocateDataAssemblies(
        CAEXDocument document, InternalElementType moduleTypePackage) => AllInternalElements(document);

    /// <inheritdoc />
    public override IEnumerable<InternalElementType> LocateServers(
        CAEXDocument document, InternalElementType moduleTypePackage) =>
        AllInternalElements(document).Where(e => e.RefBaseSystemUnitPath == OpcUaServerSuc);

    /// <summary>
    /// The <c>Access</c> attribute on the OPC UA item itself (Blatt 5.1). Absent or unparseable reads as 0 and
    /// is never null — the original 1.1 behaviour, kept unchanged, so a 1.1 file is not warned about it.
    /// </summary>
    /// <inheritdoc />
    public override byte? ResolveAccess(ExternalInterfaceType item, InternalElementType owner, AttributeType variable)
    {
        _ = byte.TryParse(item.Attribute["Access"]?.Value, out var access);
        return access;
    }

    /// <summary>
    /// Every InternalElement in the document, at any depth. `CAEXDocument.FindAll&lt;T&gt;()` does not
    /// exist in Aml.Engine 4.5.0; `Descendants&lt;T&gt;()` from Aml.Engine.CAEX.Extensions does.
    /// </summary>
    private static IEnumerable<InternalElementType> AllInternalElements(CAEXDocument document) =>
        document.CAEXFile.InstanceHierarchy.SelectMany(h => h.Descendants<InternalElementType>());
}

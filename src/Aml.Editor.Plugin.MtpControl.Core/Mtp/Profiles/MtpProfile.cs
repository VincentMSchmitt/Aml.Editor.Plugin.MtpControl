using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

/// <summary>
/// Everything that differs between MTP versions when a file is read: the version-specific class paths, and
/// exactly three steps of the extraction chain. The chain itself — services, the RefID join, node resolution —
/// is shared and lives in <see cref="MtpModelExtractor"/>; it asks the profile only at those three points.
///
/// The paths both versions share are constants here rather than members, so a profile cannot drift on them.
/// </summary>
public abstract class MtpProfile
{
    /// <summary>The module's root element, in both versions.</summary>
    public const string ModuleTypePackageSuc = "MTPSUCLib/ModuleTypePackage";

    /// <summary>The service aspect set under <see cref="ModuleTypePackageSuc"/>.</summary>
    public const string ServiceSetSuc = "MTPServiceSUCLib/ServiceSet";

    /// <summary>One service in the service hierarchy.</summary>
    public const string ServiceSuc = "MTPServiceSUCLib/Service";

    /// <summary>One procedure, nested directly in its service.</summary>
    public const string ProcedureSuc = "MTPServiceSUCLib/Service/Procedure";

    /// <summary>The interface whose <c>AspectRef</c> holds the ID of the hierarchy an aspect set points at.</summary>
    public const string AspectSetReferenceClass = "MTPICLib/AspectSetReference";

    /// <summary>The suffix of the attribute type that marks an attribute as an ID link to an OPC UA item.</summary>
    public const string IdLinkAttributeType = "IDLinkAttributeType";

    /// <summary>The version this profile reads.</summary>
    public abstract MtpVersion Version { get; }

    /// <summary>The standard conformance findings cite, e.g. <c>VDI/VDE/NAMUR 2658</c>.</summary>
    public abstract string CitedStandard { get; }

    /// <summary>The system-unit class of a service's <c>ServiceControl</c> DataAssembly.</summary>
    public abstract string ServiceControlSuc { get; }

    /// <summary>The system-unit class of a procedure's <c>ProcedureHealthView</c> DataAssembly.</summary>
    public abstract string ProcedureHealthViewSuc { get; }

    /// <summary>The interface class of an OPC UA item an ID link points at.</summary>
    public abstract string OpcUaItemClass { get; }

    /// <summary>The system-unit class of a declared OPC UA server, which carries the <c>Endpoint</c>.</summary>
    public abstract string OpcUaServerSuc { get; }

    /// <summary>The elements among which <c>ServiceControl</c> and <c>ProcedureHealthView</c> instances are searched.</summary>
    /// <param name="document">The document being read.</param>
    /// <param name="moduleTypePackage">Its <see cref="ModuleTypePackageSuc"/> element.</param>
    /// <returns>The candidate elements; filtering by class path is the extractor's job.</returns>
    public abstract IEnumerable<InternalElementType> LocateDataAssemblies(
        CAEXDocument document, InternalElementType moduleTypePackage);

    /// <summary>The declared OPC UA server elements, each of class <see cref="OpcUaServerSuc"/>.</summary>
    /// <param name="document">The document being read.</param>
    /// <param name="moduleTypePackage">Its <see cref="ModuleTypePackageSuc"/> element.</param>
    /// <returns>The server elements, in document order.</returns>
    public abstract IEnumerable<InternalElementType> LocateServers(
        CAEXDocument document, InternalElementType moduleTypePackage);

    /// <summary>The OPC UA AccessLevel bitmask for one variable (bit 0 read, bit 1 write).</summary>
    /// <param name="item">The OPC UA item the variable links to.</param>
    /// <param name="owner">The DataAssembly instance that declares the variable.</param>
    /// <param name="variable">The ID-link attribute itself.</param>
    /// <returns>
    /// The access mask, or null when the file declares none for this variable. The extractor reads null as 0 —
    /// no access, so no write; guessing write permission is not acceptable on a panel that drives equipment —
    /// and warns about it.
    /// </returns>
    public abstract byte? ResolveAccess(ExternalInterfaceType item, InternalElementType owner, AttributeType variable);
}

using Aml.Engine.CAEX;
using Aml.Engine.CAEX.Extensions;

namespace Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

/// <summary>
/// MTP 2.0 — the NAMUR/ZVEI/PI specification series V2.0.0 (November 2025). The service half of the chain is the
/// same as in 1.1; what moves is where DataAssemblies, servers and write permission are found:
/// <list type="bullet">
/// <item>DataAssemblies and the OPC UA server each live in their own InstanceHierarchy, reached from the
/// <c>ModuleTypePackage</c> element through a <c>DataAssemblySet</c> / <c>ServerAssemblySet</c> whose
/// <c>AspectSetReference</c> holds that hierarchy's <b>ID</b>. The hierarchy is matched by ID, never by name.</item>
/// <item>The OPC UA item carries no <c>Access</c>. Each variable's <c>AccessInfo</c> is a child attribute "added only
/// in the DataAssembly definitions within the SystemUnitClass library" (Part 3 §8.4.4), found by walking from the
/// instance's class up its <c>RefBaseClassPath</c> chain — <c>ServiceControl</c> → <c>ServiceElement</c> →
/// <c>DataAssembly</c>. Its values — 0 no access, 1 read, 2 write, 3 read/write (§8.4.4, Table 35) — are the same
/// bitmask as 1.1 <c>Access</c>, so they are passed through unchanged.</item>
/// </list>
/// Class paths were read off the TIA Portal 2.0 export (<c>TiaBohrmodul_Mtp20</c>), not inferred from prose.
/// </summary>
public sealed class Mtp20Profile : MtpProfile
{
    /// <summary>The aspect set under <c>ModuleTypePackage</c> that points at the DataAssemblies hierarchy.</summary>
    public const string DataAssemblySetSuc = "MTPDataAssemblySUCLib/DataAssemblySet";

    /// <summary>The aspect set under <c>ModuleTypePackage</c> that points at the ServerAssemblies hierarchy.</summary>
    public const string ServerAssemblySetSuc = "MTPServerAssemblySUCLib/ServerAssemblySet";

    private const string AccessInfoAttribute = "AccessInfo";

    /// <summary>
    /// How far up a class chain <see cref="ResolveAccess"/> looks. The real chain is three deep; the bound only
    /// guards against a malformed library whose base-class references loop.
    /// </summary>
    private const int MaxClassDepth = 16;

    private Mtp20Profile()
    {
    }

    /// <summary>The single instance; the profile holds no state.</summary>
    public static Mtp20Profile Instance { get; } = new();

    /// <inheritdoc />
    public override MtpVersion Version => MtpVersion.Mtp20;

    /// <inheritdoc />
    public override string CitedStandard => "MTP V2.0.0";

    /// <inheritdoc />
    public override string ServiceControlSuc => "MTPDataAssemblySUCLib/DataAssembly/ServiceElement/ServiceControl";

    /// <inheritdoc />
    public override string ProcedureHealthViewSuc =>
        "MTPDataAssemblySUCLib/DataAssembly/ServiceElement/ProcedureHealthView";

    /// <inheritdoc />
    public override string OpcUaItemClass => "MTPServerAssemblyICLib/DataItem/OPCUAItem";

    /// <inheritdoc />
    public override string OpcUaServerSuc => "MTPServerAssemblySUCLib/ServerAssembly/OPCUAServer";

    /// <summary>Every element of the hierarchy the <see cref="DataAssemblySetSuc"/> references; none when the link is broken.</summary>
    /// <inheritdoc />
    public override IEnumerable<InternalElementType> LocateDataAssemblies(
        CAEXDocument document, InternalElementType moduleTypePackage) =>
        AspectHierarchy(document, moduleTypePackage, DataAssemblySetSuc)?.Descendants<InternalElementType>() ?? [];

    /// <summary>The server elements in the hierarchy the <see cref="ServerAssemblySetSuc"/> references.</summary>
    /// <inheritdoc />
    public override IEnumerable<InternalElementType> LocateServers(
        CAEXDocument document, InternalElementType moduleTypePackage) =>
        AspectHierarchy(document, moduleTypePackage, ServerAssemblySetSuc)
            ?.Descendants<InternalElementType>()
            .Where(e => e.RefBaseSystemUnitPath == OpcUaServerSuc)
        ?? [];

    /// <summary>
    /// The variable's <c>AccessInfo</c>, from the owner's SystemUnitClass or the nearest base class that declares
    /// it. The instance itself is not consulted: Part 3 §8.4.4 puts <c>AccessInfo</c> in the class definition only.
    /// Null when no class in the chain declares a parseable value — including when the class library is missing.
    /// </summary>
    /// <inheritdoc />
    public override byte? ResolveAccess(ExternalInterfaceType item, InternalElementType owner, AttributeType variable)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(variable);

        if (string.IsNullOrEmpty(variable.Name)) return null;

        SystemUnitFamilyType? suc = owner.SystemUnitClass as SystemUnitFamilyType;

        for (var depth = 0; suc is not null && depth < MaxClassDepth; depth++)
        {
            var declared = suc.Attribute[variable.Name]?.Attribute[AccessInfoAttribute]?.Value;
            if (byte.TryParse(declared, out var access)) return access;

            suc = suc.BaseClass;
        }

        return null;
    }

    /// <summary>
    /// The InstanceHierarchy an aspect set under <paramref name="moduleTypePackage"/> points at: the set's
    /// <c>AspectSetReference</c> holds the hierarchy's ID. Null at the first broken hop — the
    /// <see cref="ConformanceChecker"/> says which one.
    /// </summary>
    /// <param name="document">The document being read.</param>
    /// <param name="moduleTypePackage">Its <c>ModuleTypePackage</c> element.</param>
    /// <param name="setSuc">The aspect set's system-unit class.</param>
    /// <returns>The referenced hierarchy, or null.</returns>
    internal static InstanceHierarchyType? AspectHierarchy(
        CAEXDocument document, InternalElementType moduleTypePackage, string setSuc)
    {
        var aspectId = AspectRef(moduleTypePackage, setSuc);
        if (string.IsNullOrWhiteSpace(aspectId)) return null;

        return document.CAEXFile.InstanceHierarchy
            .FirstOrDefault(h => string.Equals(h.ID, aspectId.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The <c>AspectRef</c> value of the first <paramref name="setSuc"/> child, or null when there is none.</summary>
    /// <param name="moduleTypePackage">The <c>ModuleTypePackage</c> element.</param>
    /// <param name="setSuc">The aspect set's system-unit class.</param>
    /// <returns>The raw reference, or null.</returns>
    internal static string? AspectRef(InternalElementType moduleTypePackage, string setSuc) =>
        moduleTypePackage.InternalElement
            .FirstOrDefault(e => e.RefBaseSystemUnitPath == setSuc)
            ?.ExternalInterface
            .FirstOrDefault(i => i.RefBaseClassPath == AspectSetReferenceClass)
            ?.Attribute["AspectRef"]?.Value;
}

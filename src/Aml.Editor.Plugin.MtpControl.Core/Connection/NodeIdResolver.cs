using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Opc.Ua;

namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// Binds MTP-declared nodes to live server NodeIds. A pure function over a
/// <see cref="NamespaceTable"/> — deliberately, so the riskiest logic in the connection layer is
/// unit-testable with no session and no server (spec §8.1).
///
/// Resolution happens at connect time and is never cached across sessions, because namespace
/// indices can shift between server restarts (parent spec §4.3).
/// </summary>
public static class NodeIdResolver
{
    /// <summary>Binds one declared node against the server's live namespace table.</summary>
    /// <param name="node">The node reference extracted from the MTP.</param>
    /// <param name="table">The server's namespace table, read at connect time.</param>
    /// <returns>The binding, including how it was reached and whether it succeeded at all.</returns>
    public static NodeResolution Resolve(NodeRef node, NamespaceTable table)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(table);

        if (node.Kind == NodeIdKind.Unknown)
            return NodeResolution.Fail(
                "the MTP declares no recognised OPC UA node-ID kind for this item, and guessing one "
                + "would build a NodeId that resolves to nothing or to the wrong node");

        if (string.IsNullOrWhiteSpace(node.Namespace))
            return NodeResolution.Fail("the MTP declares no namespace for this item");

        if (string.IsNullOrWhiteSpace(node.Identifier))
            return NodeResolution.Fail("the MTP declares no identifier for this item");

        var namespaceText = node.Namespace.Trim();

        NodeResolutionKind kind;
        ushort index;

        if (ushort.TryParse(namespaceText, out var bakedIndex))
        {
            if (bakedIndex >= table.Count)
                return NodeResolution.Fail(
                    $"the MTP baked in namespace index {bakedIndex}, but this server's namespace "
                    + $"table has only {table.Count} entries ({Describe(table)})");

            kind = NodeResolutionKind.ResolvedByBakedIndex;
            index = bakedIndex;
        }
        else
        {
            var found = table.GetIndex(namespaceText);
            if (found < 0)
                return NodeResolution.Fail(
                    $"this server does not advertise the namespace '{namespaceText}' the MTP names "
                    + $"({Describe(table)})");

            kind = NodeResolutionKind.ResolvedByUri;
            index = (ushort)found;
        }

        var identifier = node.Identifier.Trim();

        switch (node.Kind)
        {
            case NodeIdKind.String:
                return NodeResolution.Ok(kind, new NodeId(identifier, index));

            case NodeIdKind.Numeric:
                return uint.TryParse(identifier, out var numeric)
                    ? NodeResolution.Ok(kind, new NodeId(numeric, index))
                    : NodeResolution.Fail(
                        $"the item declares a numeric node ID but its identifier '{identifier}' is "
                        + "not an unsigned integer");

            case NodeIdKind.Guid:
                return Guid.TryParse(identifier, out var guid)
                    ? NodeResolution.Ok(kind, new NodeId(guid, index))
                    : NodeResolution.Fail(
                        $"the item declares a GUID node ID but its identifier '{identifier}' is not "
                        + "a GUID");

            case NodeIdKind.Opaque:
                return TryFromBase64(identifier, out var bytes)
                    ? NodeResolution.Ok(kind, new NodeId(bytes, index))
                    : NodeResolution.Fail(
                        $"the item declares an opaque node ID but its identifier '{identifier}' is "
                        + "not valid base64");

            default:
                return NodeResolution.Fail($"unhandled node-ID kind '{node.Kind}'");
        }
    }

    /// <summary>Binds every node in the model, so degradation is visible at connect time.</summary>
    /// <param name="model">The extracted PEA whose nodes are to be bound.</param>
    /// <param name="table">The server's namespace table, read at connect time.</param>
    /// <returns>Every node's binding, keyed by service and variable name.</returns>
    public static NodeResolutionReport ResolveAll(PeaModel model, NamespaceTable table)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(table);

        var byKey = new Dictionary<string, NodeResolution>();

        foreach (var service in model.Services)
            foreach (var (variableName, node) in service.Nodes)
                byKey[NodeResolutionReport.Key(service.RefId, variableName)] = Resolve(node, table);

        return new NodeResolutionReport(byKey);
    }

    private static bool TryFromBase64(string text, out byte[] bytes)
    {
        var buffer = new byte[((text.Length * 3) + 3) / 4];
        if (Convert.TryFromBase64String(text, buffer, out var written))
        {
            bytes = buffer[..written];
            return true;
        }

        bytes = [];
        return false;
    }

    /// <summary>The server's table as "index=uri" pairs, so a mismatch is easy to spot.</summary>
    private static string Describe(NamespaceTable table) =>
        "server namespaces: "
        + string.Join(", ", Enumerable.Range(0, table.Count).Select(i => $"{i}={table.GetString((uint)i)}"));
}

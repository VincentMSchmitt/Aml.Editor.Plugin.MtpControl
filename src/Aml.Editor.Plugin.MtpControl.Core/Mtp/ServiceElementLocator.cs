using Aml.Engine.CAEX;
using Aml.Engine.CAEX.Extensions;

namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// Resolves a <see cref="ServiceModel.ElementId"/> back to the element it names, in whichever
/// document is passed in. Shaped after <c>Endpoint.EndpointAttributeWriter</c> — the same scan over
/// the same scope — but returning <c>null</c> instead of throwing, because the caller is a
/// navigation gesture: nothing is mutated, and an unresolvable id has already been explained to the
/// user by a disabled menu item (spec 2026-08-15 §6).
///
/// Public rather than internal so the Core suite can test it directly, as it does
/// <see cref="MtpModelExtractor"/> and <c>Connection.NodeIdResolver</c>; the test project has no
/// <c>InternalsVisibleTo</c>.
/// </summary>
public static class ServiceElementLocator
{
    /// <summary>Finds the CAEX element a service was extracted from.</summary>
    /// <param name="document">The document to search.</param>
    /// <param name="elementId">The element's id, as recorded on the service model.</param>
    /// <returns>The element, or null when the document no longer contains it.</returns>
    public static InternalElementType? Find(CAEXDocument document, string elementId)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (string.IsNullOrWhiteSpace(elementId)) return null;

        return document.CAEXFile.InstanceHierarchy
            .SelectMany(h => h.Descendants<InternalElementType>())
            .FirstOrDefault(e => e.ID == elementId);
    }
}

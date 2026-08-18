using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Pea;

/// <summary>
/// The controller half of "show this service in the editor's tree" (spec 2026-08-15 §3). The
/// lookup runs against the document the controller holds *now*, which is what stops a stale
/// element ever reaching the host — the host compares document identity and drops mismatches in
/// silence.
/// </summary>
public class PeaControllerSelectionTests
{
    [Fact]
    public void Finds_the_element_of_a_loaded_service()
    {
        var controller = new PeaController();
        controller.LoadDocument(FixtureLoader.DrillingModule());
        var service = controller.Model!.Services.First();

        var element = controller.TryGetServiceElement(service.RefId);

        Assert.NotNull(element);
        Assert.Equal(service.ElementId, element!.ID);
    }

    [Fact]
    public void Returns_null_before_any_document_is_loaded()
    {
        Assert.Null(new PeaController().TryGetServiceElement("anything"));
    }

    [Fact]
    public void Returns_null_for_an_unknown_service()
    {
        var controller = new PeaController();
        controller.LoadDocument(FixtureLoader.DrillingModule());

        Assert.Null(controller.TryGetServiceElement("no-such-refid"));
    }

    [Fact]
    public void Returns_null_after_the_document_is_unloaded()
    {
        var controller = new PeaController();
        controller.LoadDocument(FixtureLoader.DrillingModule());
        var refId = controller.Model!.Services.First().RefId;

        controller.UnloadDocument();

        Assert.Null(controller.TryGetServiceElement(refId));
    }

    [Fact]
    public void A_document_is_not_the_editors_unless_it_is_said_to_be()
    {
        var controller = new PeaController();
        controller.LoadDocument(FixtureLoader.DrillingModule());

        Assert.False(controller.IsEditorDocument);
    }

    [Fact]
    public void Remembers_that_a_document_is_the_editors_live_instance()
    {
        var controller = new PeaController();
        controller.LoadDocument(FixtureLoader.DrillingModule(), source: null, isEditorDocument: true);

        Assert.True(controller.IsEditorDocument);
    }

    [Fact]
    public void Forgets_it_again_when_the_document_is_unloaded()
    {
        var controller = new PeaController();
        controller.LoadDocument(FixtureLoader.DrillingModule(), source: null, isEditorDocument: true);

        controller.UnloadDocument();

        Assert.False(controller.IsEditorDocument);
    }
}

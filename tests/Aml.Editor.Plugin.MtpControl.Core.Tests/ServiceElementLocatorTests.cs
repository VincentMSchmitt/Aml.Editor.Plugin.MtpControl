using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

/// <summary>
/// The lookup behind "show this service in the editor's tree" (spec 2026-08-15 §2). Every failure
/// mode returns null rather than throwing: a jump that cannot be made is a no-op the UI has
/// already explained, never an error the user has to dismiss.
/// </summary>
public class ServiceElementLocatorTests
{
    [Fact]
    public void Finds_the_element_a_service_was_extracted_from()
    {
        var document = FixtureLoader.DrillingModule();
        var service = MtpModelExtractor.Extract(document, Mtp11Profile.Instance).Value!.Services
            .Single(s => s.ElementName == "MTP_GVL_MoveX_Axis");

        var element = ServiceElementLocator.Find(document, service.ElementId);

        Assert.NotNull(element);
        Assert.Equal(service.ElementName, element!.Name);
        Assert.Equal(service.ElementId, element.ID);
    }

    [Fact]
    public void Returns_null_for_an_unknown_id()
    {
        var element = ServiceElementLocator.Find(
            FixtureLoader.DrillingModule(), "00000000-0000-0000-0000-000000000000");

        Assert.Null(element);
    }

    [Fact]
    public void Returns_null_for_a_blank_id()
    {
        Assert.Null(ServiceElementLocator.Find(FixtureLoader.DrillingModule(), string.Empty));
        Assert.Null(ServiceElementLocator.Find(FixtureLoader.DrillingModule(), "   "));
    }
}

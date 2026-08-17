using Aml.Editor.Plugin.MtpControl.Core.Containers;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class ContainerOriginRegistryTests
{
    private static string TempPath(string name) => Path.Combine(Path.GetTempPath(), name);

    [Fact]
    public void A_registered_path_resolves_to_its_container()
    {
        var registry = new ContainerOriginRegistry();
        registry.Register(TempPath("extracted.aml"), TempPath("source.mtp"));

        Assert.Equal(TempPath("source.mtp"), registry.TryGetContainer(TempPath("extracted.aml")));
    }

    [Fact]
    public void Lookup_ignores_case()
    {
        var registry = new ContainerOriginRegistry();
        registry.Register(TempPath("Extracted.aml"), TempPath("source.mtp"));

        Assert.Equal(TempPath("source.mtp"), registry.TryGetContainer(TempPath("EXTRACTED.AML")));
    }

    [Fact]
    public void Lookup_normalises_relative_segments()
    {
        var registry = new ContainerOriginRegistry();
        registry.Register(TempPath("extracted.aml"), TempPath("source.mtp"));

        var roundabout = Path.Combine(Path.GetTempPath(), "sub", "..", "extracted.aml");

        Assert.Equal(TempPath("source.mtp"), registry.TryGetContainer(roundabout));
    }

    [Fact]
    public void An_unregistered_path_resolves_to_null()
    {
        var registry = new ContainerOriginRegistry();

        Assert.Null(registry.TryGetContainer(TempPath("never-seen.aml")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void An_unusable_path_resolves_to_null_rather_than_throwing(string? path)
    {
        var registry = new ContainerOriginRegistry();

        Assert.Null(registry.TryGetContainer(path));
    }

    [Fact]
    public void Registering_the_same_path_again_overwrites_rather_than_throwing()
    {
        var registry = new ContainerOriginRegistry();
        registry.Register(TempPath("extracted.aml"), TempPath("first.mtp"));
        registry.Register(TempPath("extracted.aml"), TempPath("second.mtp"));

        Assert.Equal(TempPath("second.mtp"), registry.TryGetContainer(TempPath("extracted.aml")));
    }

    [Fact]
    public void Forget_removes_one_entry_and_leaves_the_others()
    {
        var registry = new ContainerOriginRegistry();
        registry.Register(TempPath("a.aml"), TempPath("a.mtp"));
        registry.Register(TempPath("b.aml"), TempPath("b.mtp"));

        registry.Forget(TempPath("a.aml"));

        Assert.Null(registry.TryGetContainer(TempPath("a.aml")));
        Assert.Equal(TempPath("b.mtp"), registry.TryGetContainer(TempPath("b.aml")));
    }

    [Fact]
    public void Clear_empties_the_registry()
    {
        var registry = new ContainerOriginRegistry();
        registry.Register(TempPath("a.aml"), TempPath("a.mtp"));
        registry.Register(TempPath("b.aml"), TempPath("b.mtp"));

        registry.Clear();

        Assert.Null(registry.TryGetContainer(TempPath("a.aml")));
        Assert.Null(registry.TryGetContainer(TempPath("b.aml")));
    }
}

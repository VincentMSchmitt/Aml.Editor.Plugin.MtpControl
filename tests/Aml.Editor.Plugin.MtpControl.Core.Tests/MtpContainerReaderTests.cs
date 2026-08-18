using Aml.Editor.Plugin.MtpControl.Core.Containers;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class MtpContainerReaderTests
{
    private static string Fixture(string name) => Path.Combine("Fixtures", name);

    [Fact]
    public void IsBareAmlFile_is_true_for_aml_and_false_for_mtp()
    {
        var reader = new MtpContainerReader();

        Assert.True(reader.IsBareAmlFile("whatever/StampingModule.aml"));
        Assert.True(reader.IsBareAmlFile("whatever/StampingModule.AML"));
        Assert.False(reader.IsBareAmlFile("whatever/StampingModule.mtp"));
        Assert.False(reader.IsBareAmlFile("whatever/StampingModule.amlx"));
    }

    [Fact]
    public void Read_parses_a_bare_aml_file()
    {
        var context = new MtpContainerReader().Read(Fixture("StampingModule.aml"));

        Assert.Equal(Fixture("StampingModule.aml"), context.ContainerPath);
        Assert.Equal("ModuleTypePackage", context.ModuleName);
        Assert.False(string.IsNullOrWhiteSpace(context.CaexVersion));
        Assert.True(context.AspectCount > 0);
    }

    [Fact]
    public void Read_parses_the_manifest_inside_an_mtp_container()
    {
        var context = new MtpContainerReader().Read(Fixture("StampingModule.mtp"));

        Assert.Equal("ModuleTypePackage", context.ModuleName);
        Assert.True(context.AspectCount > 0);
    }

    [Fact]
    public void ExtractEmbeddedAml_writes_the_manifest_to_a_temp_file()
    {
        var path = new MtpContainerReader().ExtractEmbeddedAml(Fixture("StampingModule.mtp"));

        try
        {
            Assert.True(File.Exists(path));
            Assert.EndsWith(".aml", path);
            Assert.True(new FileInfo(path).Length > 0);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Read_throws_ContainerFormatException_when_the_file_is_not_a_zip()
    {
        var notAZip = Path.Combine(Path.GetTempPath(), $"not-a-zip-{Guid.NewGuid():N}.mtp");
        File.WriteAllText(notAZip, "this is plainly not a zip archive");

        try
        {
            var ex = Assert.Throws<ContainerFormatException>(
                () => new MtpContainerReader().Read(notAZip));
            Assert.Contains("not a valid MTP/zip container", ex.Message);
        }
        finally
        {
            File.Delete(notAZip);
        }
    }

    [Theory]
    [InlineData("C:\\some\\module.mtp", true)]
    [InlineData("C:\\some\\module.MTP", true)]
    [InlineData("C:\\some\\module.amlx", false)]
    [InlineData("C:\\some\\module.aml", false)]
    [InlineData("C:\\some\\module.zip", false)]
    [InlineData("C:\\some\\module", false)]
    public void IsMtpContainer_is_true_only_for_the_mtp_extension(string path, bool expected)
    {
        Assert.Equal(expected, new MtpContainerReader().IsMtpContainer(path));
    }
}

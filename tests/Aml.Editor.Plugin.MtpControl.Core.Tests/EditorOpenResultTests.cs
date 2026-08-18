using Aml.Editor.Plugin.MtpControl.Core.Editor;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class EditorOpenResultTests
{
    [Fact]
    public void Opened_carries_no_reason()
    {
        Assert.Equal(EditorOpenStatus.Opened, EditorOpenResult.Opened.Status);
        Assert.Null(EditorOpenResult.Opened.Reason);
    }

    [Fact]
    public void Cancelled_is_not_an_error_and_carries_a_reason()
    {
        Assert.Equal(EditorOpenStatus.Cancelled, EditorOpenResult.Cancelled.Status);
        Assert.Equal("cancelled", EditorOpenResult.Cancelled.Reason);
    }

    [Fact]
    public void Failed_carries_the_wording_shown_to_the_user()
    {
        var result = EditorOpenResult.Failed("the editor refused the file");

        Assert.Equal(EditorOpenStatus.Failed, result.Status);
        Assert.Equal("the editor refused the file", result.Reason);
    }
}

using MarzInk.Core;

namespace MarzInk.Tests;

public sealed class ScreenRecordTests
{
    [Fact]
    public void Opens_the_snipping_tool_recorder()
    {
        var uri = new Uri(ScreenRecord.VideoUri);
        Assert.Equal("ms-screenclip", uri.Scheme);
        Assert.Equal("capture", uri.Host);
        Assert.Equal("/video", uri.AbsolutePath);
        Assert.Contains("user-agent=MarzInk", uri.Query);
        Assert.DoesNotContain("redirect-uri", uri.Query); // no answer back: MarzInk is not a packaged app
    }
}

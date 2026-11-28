using ModelContextProtocol;
using VsDebugMcp.VisualStudio;

namespace VsDebugMcp.Tests;

public class DebuggerServiceTests
{
    [Theory]
    [InlineData(-5, 1)]
    [InlineData(0, 1)]
    [InlineData(60, 60)]
    [InlineData(300, 300)]
    [InlineData(1000, 300)]
    public void ClampsWaitTimeout(int requestedSeconds, int expectedSeconds) =>
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), DebuggerService.ClampWaitTimeout(requestedSeconds));

    [Theory]
    [InlineData(-5, 1)]
    [InlineData(0, 1)]
    [InlineData(20, 20)]
    [InlineData(100, 100)]
    [InlineData(1000, 100)]
    public void ClampsStackFrames(int requestedFrames, int expectedFrames) =>
        Assert.Equal(expectedFrames, DebuggerService.ClampStackFrames(requestedFrames));

    [Theory]
    [InlineData(-5, 1)]
    [InlineData(0, 1)]
    [InlineData(100, 100)]
    [InlineData(1000, 1000)]
    [InlineData(5000, 1000)]
    public void ClampsOutputLines(int requestedLines, int expectedLines) =>
        Assert.Equal(expectedLines, DebuggerService.ClampOutputLines(requestedLines));

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(3, 3)]
    [InlineData(10, 3)]
    public void ClampsVariableDepth(int requestedDepth, int expectedDepth) =>
        Assert.Equal(expectedDepth, DebuggerService.ClampDepth(requestedDepth));

    [Theory]
    [InlineData(0)]
    [InlineData(21)]
    public async Task RejectsWatchPathCountsOutOfRange(int count)
    {
        // The count is checked before Visual Studio is involved, so no session is needed.
        var error = await Assert.ThrowsAsync<McpException>(() => new DebuggerService(null!).GetWatchAsync([.. Enumerable.Repeat("x", count)], null, 1));
        Assert.Equal($"Pass 1 to 20 paths, got {count}.", error.Message);
    }
}

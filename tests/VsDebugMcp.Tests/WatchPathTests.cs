using VsDebugMcp.VisualStudio;

namespace VsDebugMcp.Tests;

public class WatchPathTests
{
    [Theory]
    [InlineData("count", false, "count")]
    [InlineData(" local.origin.x ", false, "local|origin|x")]
    [InlineData("shape -> name", false, "shape|name")]
    [InlineData("many[ 05 ]", false, "many|[5]")]
    [InlineData("names[\"two words\"].first", false, "names|[\"two words\"]|first")]
    [InlineData("* pointer", true, "pointer")]
    [InlineData("this->m_count", false, "this|m_count")]
    public void ParsesVariablePaths(string text, bool dereference, string steps)
    {
        Assert.True(WatchPath.TryParse(text, out var path, out _));
        Assert.Equal(steps.Split('|'), path.Steps);
        Assert.Equal(dereference, path.Dereference);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a + b")]
    [InlineData("count = 0")]
    [InlineData("CountCall()")]
    [InlineData("(char)number")]
    [InlineData("many[i]")]
    [InlineData("many[99999999999]")]
    [InlineData("number,x")]
    public void RejectsExpressions(string text)
    {
        Assert.False(WatchPath.TryParse(text, out _, out var error));
        Assert.Contains("not a variable path", error);
    }

    [Theory]
    [InlineData("[5]", 5)]
    [InlineData("[\"5\"]", null)]
    [InlineData("origin", null)]
    public void FindsIndexSteps(string step, int? index) => Assert.Equal(index, WatchPath.IndexOf(step));

    [Fact]
    public void BuildsPrefixesForMessages()
    {
        Assert.True(WatchPath.TryParse("names[\"one\"].first.x", out var path, out _));
        Assert.Equal("names[\"one\"].first", path.Prefix(3));
    }
}

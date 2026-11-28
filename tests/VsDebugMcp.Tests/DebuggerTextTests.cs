using EnvDTE;
using VsDebugMcp.VisualStudio;

namespace VsDebugMcp.Tests;

public class DebuggerTextTests
{
    [Theory]
    [InlineData(dbgDebugMode.dbgDesignMode, "design")]
    [InlineData(dbgDebugMode.dbgRunMode, "run")]
    [InlineData(dbgDebugMode.dbgBreakMode, "break")]
    public void NamesModes(dbgDebugMode mode, string expected) => Assert.Equal(expected, DebuggerText.Mode(mode));

    [Theory]
    [InlineData(dbgEventReason.dbgEventReasonBreakpoint, "breakpoint")]
    [InlineData(dbgEventReason.dbgEventReasonExceptionThrown, "exceptionThrown")]
    [InlineData(dbgEventReason.dbgEventReasonExceptionNotHandled, "exceptionNotHandled")]
    [InlineData(dbgEventReason.dbgEventReasonUserBreak, "userBreak")]
    [InlineData(dbgEventReason.dbgEventReasonStep, "step")]
    public void NamesBreakReasons(dbgEventReason reason, string expected) => Assert.Equal(expected, DebuggerText.Reason(reason));

    [Fact]
    public void ExceptionReasonConstantsMatchReasonNames()
    {
        Assert.Equal(DebuggerText.ExceptionThrown, DebuggerText.Reason(dbgEventReason.dbgEventReasonExceptionThrown));
        Assert.Equal(DebuggerText.ExceptionNotHandled, DebuggerText.Reason(dbgEventReason.dbgEventReasonExceptionNotHandled));
    }

    [Fact]
    public void ExtractsExceptionMessageWithoutNotices()
    {
        const string output =
            "'ExceptionDemo.exe' (Win32): Loaded 'C:\\Windows\\System32\\ntdll.dll'. \r\n" +
            "The thread 77672 has exited with code 0 (0x0).\r\n" +
            "Exception thrown: read access violation.\r\n" +
            "**pointer** was nullptr.\r\n" +
            "\r\n";

        Assert.Equal(("Exception thrown: read access violation.\n**pointer** was nullptr.", true), DebuggerText.ExceptionMessage(output));
    }

    [Fact]
    public void TakesTheLastBlockBeforeTheBlankLine() =>
        Assert.Equal(
            ("Exception thrown at 0x1 in app.exe: std::runtime_error.\nUnhandled exception at 0x1 in app.exe: std::runtime_error.", true),
            DebuggerText.ExceptionMessage(
                "Earlier message.\r\n\r\n" +
                "Exception thrown at 0x1 in app.exe: std::runtime_error.\r\n" +
                "The thread 50560 has exited with code 0 (0x0).\r\n" +
                "Unhandled exception at 0x1 in app.exe: std::runtime_error.\r\n\r\n"));

    [Fact]
    public void KeepsOnlyTheLastTwoLinesOfTheBlock() =>
        Assert.Equal(("program 2\nA breakpoint instruction was executed.", true), DebuggerText.ExceptionMessage("program 1\nprogram 2\nA breakpoint instruction was executed.\n\n"));

    [Fact]
    public void ReportsAMessageWithoutTheBlankLineAsIncomplete() =>
        Assert.Equal(("5\n6", false), DebuggerText.ExceptionMessage("1\n2\n3\n4\n5\n6\n"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("'ExceptionDemo.exe' (Win32): Unloaded 'C:\\Windows\\System32\\kernel.appcore.dll'\r\nThe program '[42] ExceptionDemo.exe' has exited with code 0 (0x0).\r\n")]
    public void FindsNoMessageInNotices(string? output) => Assert.Null(DebuggerText.ExceptionMessage(output).Message);

    private const string Output =
        "'InspectDemo.exe' (Win32): Loaded 'C:\\Windows\\System32\\ntdll.dll'. Symbol loading disabled by Include/Exclude setting.\r\n" +
        "InspectDemo: first line\r\n" +
        "\r\n" +
        "The thread 51368 has exited with code 0 (0x0).\r\n" +
        "InspectDemo: no newlineInspectDemo: next\r\n" +
        "The program '[57096] InspectDemo.exe' has exited with code 0 (0x0).\r\n";

    [Fact]
    public void DropsNoticesAndBlankLinesFromOutput() =>
        AssertOutput(DebuggerText.OutputLines(Output, includeNotices: false, maxLines: 100), 0, "InspectDemo: first line", "InspectDemo: no newlineInspectDemo: next");

    [Fact]
    public void KeepsNoticesInOutputWhenAsked() =>
        Assert.Equal(5, DebuggerText.OutputLines(Output, includeNotices: true, maxLines: 100).Lines.Count);

    [Fact]
    public void KeepsTheLastOutputLinesAndCountsTheRest() =>
        AssertOutput(DebuggerText.OutputLines("1\n2\n3\n4\n5\n", includeNotices: false, maxLines: 2), 3, "4", "5");

    [Fact]
    public void CutsLongOutputLines() =>
        AssertOutput(DebuggerText.OutputLines(new string('x', 1500), includeNotices: false, maxLines: 1), 0, new string('x', 1000) + "... (1500 characters)");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ReturnsNoOutputLinesForNoText(string? output) => AssertOutput(DebuggerText.OutputLines(output, includeNotices: true, maxLines: 10), 0);

    private static void AssertOutput((List<string> Lines, int Skipped) actual, int skipped, params string[] lines)
    {
        Assert.Equal(lines, actual.Lines);
        Assert.Equal(skipped, actual.Skipped);
    }
}

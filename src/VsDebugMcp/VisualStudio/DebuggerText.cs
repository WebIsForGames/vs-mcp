using System.Text.RegularExpressions;
using EnvDTE;

namespace VsDebugMcp.VisualStudio;

/// <summary>Stable names for debugger enums in tool results.</summary>
public static partial class DebuggerText
{
    public const string Design = "design";
    public const string Run = "run";
    public const string Break = "break";
    public const string ExceptionThrown = "exceptionThrown";
    public const string ExceptionNotHandled = "exceptionNotHandled";

    // Visual Studio writes at most two lines for a stop: e.g. the first chance and the unhandled exception line.
    private const int MaxExceptionMessageLines = 2;
    private const int MaxOutputLineLength = 1000;

    public static string Mode(dbgDebugMode mode) => mode switch
    {
        dbgDebugMode.dbgDesignMode => Design,
        dbgDebugMode.dbgRunMode => Run,
        dbgDebugMode.dbgBreakMode => Break,
        _ => mode.ToString(),
    };

    /// <summary>Maps e.g. dbgEventReasonExceptionThrown to "exceptionThrown".</summary>
    public static string Reason(dbgEventReason reason)
    {
        const string prefix = "dbgEventReason";
        var name = reason.ToString();
        if (!name.StartsWith(prefix, StringComparison.Ordinal) || name.Length == prefix.Length)
        {
            return name;
        }

        return char.ToLowerInvariant(name[prefix.Length]) + name[(prefix.Length + 1)..];
    }

    /// <summary>
    /// Picks the exception message from Debug pane text written since the program resumed. Visual Studio writes the
    /// message there as it breaks and ends it with a blank line, so the message is the last block of lines before
    /// that blank line, without module load and exit notices. Complete is false until the blank line is written;
    /// Message then holds the last lines so far. Output the program wrote right before can open the block.
    /// </summary>
    public static (string? Message, bool Complete) ExceptionMessage(string? output)
    {
        var lines = Lines(output).Where(line => !IsNotice(line)).ToList();
        var complete = lines.Count >= 2 && string.IsNullOrWhiteSpace(lines[^1]) && string.IsNullOrWhiteSpace(lines[^2]);
        var block = Enumerable.Reverse(lines)
            .SkipWhile(string.IsNullOrWhiteSpace)
            .TakeWhile(line => !string.IsNullOrWhiteSpace(line))
            .Take(MaxExceptionMessageLines)
            .Reverse()
            .ToList();
        return (block.Count > 0 ? string.Join("\n", block) : null, complete);
    }

    /// <summary>
    /// The last <paramref name="maxLines"/> non-blank lines of Debug pane text, each cut to 1000 characters, and how
    /// many earlier lines were left out. Module load and exit notices are dropped unless <paramref name="includeNotices"/>.
    /// </summary>
    public static (List<string> Lines, int Skipped) OutputLines(string? output, bool includeNotices, int maxLines)
    {
        var lines = Lines(output).Where(line => !string.IsNullOrWhiteSpace(line) && (includeNotices || !IsNotice(line))).ToList();
        var kept = lines.TakeLast(maxLines).Select(line => Cut(line, MaxOutputLineLength)).ToList();
        return (kept, lines.Count - kept.Count);
    }

    /// <summary>The text, or its first <paramref name="maxLength"/> characters and its full length.</summary>
    public static string Cut(string text, int maxLength) =>
        text.Length > maxLength ? $"{text[..maxLength]}... ({text.Length} characters)" : text;

    private static IEnumerable<string> Lines(string? output) => (output ?? "").Split('\n').Select(line => line.TrimEnd('\r'));

    private static bool IsNotice(string line) => ModuleNotice().IsMatch(line) || ExitNotice().IsMatch(line);

    // "'app.exe' (Win32): Loaded 'C:\Windows\System32\ntdll.dll'." in any UI language.
    [GeneratedRegex(@"^'[^']+' \([^)]+\): ")]
    private static partial Regex ModuleNotice();

    // "The thread 42 has exited with code 0 (0x0)." and the same for the program, in any UI language.
    [GeneratedRegex(@"\(0x[0-9A-Fa-f]+\)\.$")]
    private static partial Regex ExitNotice();
}

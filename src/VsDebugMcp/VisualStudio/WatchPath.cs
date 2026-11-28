using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace VsDebugMcp.VisualStudio;

/// <summary>
/// A variable path for vs_get_watch: a name, then members (<c>.</c> or <c>-&gt;</c>), indexes (<c>[5]</c>) and string
/// keys (<c>["one"]</c>), and an optional leading <c>*</c> for the pointed-to value. Each step is the name of a member
/// as the debugger shows it, so the path is followed through the variable tree and never evaluated.
/// </summary>
public sealed partial record WatchPath(IReadOnlyList<string> Steps, bool Dereference)
{
    public static bool TryParse(string text, [NotNullWhen(true)] out WatchPath? path, [NotNullWhen(false)] out string? error)
    {
        var trimmed = text.Trim();
        var dereference = trimmed.StartsWith('*');
        var match = Path().Match(dereference ? trimmed[1..].TrimStart() : trimmed);
        var steps = new List<string>();
        if (match.Success)
        {
            steps.Add(match.Groups["name"].Value);
            steps.AddRange(match.Groups["step"].Captures.Select(step => Step(step.Value)).TakeWhile(step => step is not null)!);
        }

        if (!match.Success || steps.Count != match.Groups["step"].Captures.Count + 1)
        {
            path = null;
            error = $"'{text}' is not a variable path. Use names, members (. or ->), indexes ([5]) and string keys ([\"one\"]); " +
                "operators, casts and function calls are not evaluated.";
            return false;
        }

        path = new WatchPath(steps, dereference);
        error = null;
        return true;
    }

    /// <summary>The index of an index step such as <c>[5]</c>, or null for other steps.</summary>
    public static int? IndexOf(string step) =>
        step.Length > 2 && step[0] == '[' && int.TryParse(step.AsSpan(1, step.Length - 2), out var index) ? index : null;

    /// <summary>The path up to, not including, the step at <paramref name="count"/>: <c>shape.origin</c>.</summary>
    public string Prefix(int count) => string.Concat(Steps.Take(count).Select((step, i) => i == 0 || step.StartsWith('[') ? step : "." + step));

    // A member step is the member's name, an index step [5] and a key step ["one"], as natvis names them.
    private static string? Step(string text)
    {
        var step = text.Trim();
        if (!step.StartsWith('['))
        {
            return step.TrimStart('.', '-', '>').Trim();
        }

        var inner = step[1..^1].Trim();
        return inner.StartsWith('"') ? $"[{inner}]" : int.TryParse(inner, out var index) ? $"[{index}]" : null;
    }

    [GeneratedRegex("""^(?<name>[A-Za-z_]\w*)(\s*(?<step>(\.|->)\s*[A-Za-z_]\w*|\[\s*\d+\s*\]|\[\s*"[^"]*"\s*\]))*\s*$""")]
    private static partial Regex Path();
}

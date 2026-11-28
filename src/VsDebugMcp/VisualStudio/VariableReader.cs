using System.Text.RegularExpressions;

namespace VsDebugMcp.VisualStudio;

/// <summary>One value of the debugger's variable tree, as the Locals window shows it.</summary>
public interface IValueNode
{
    string? Name { get; }
    string? Type { get; }

    /// <summary>The formatted value, or the reason there is none when <see cref="IsValid"/> is false.</summary>
    string? Value { get; }

    bool IsValid { get; }
    int MemberCount { get; }

    /// <summary>The member at a zero-based index, or null if Visual Studio refuses to give it.</summary>
    IValueNode? Member(int index);
}

/// <summary>
/// Turns debugger values into tool results within limits on depth, members, value length and time. Values are only
/// read, the way the Locals window shows them; no expression is evaluated.
/// </summary>
public sealed partial class VariableReader(Func<bool> timeUp)
{
    public const int MaxDepth = 3;
    public const int MaxMembers = 50;
    public const int MaxValueLength = 500;
    public const int MaxWatchPaths = 20;

    // Members natvis adds to describe a container rather than its contents.
    private static readonly HashSet<string> ServiceMembers =
        ["[allocator]", "[comparator]", "[deleter]", "[hash_function]", "[key_eq]", "[Raw View]"];

    // How far to look for the [0] member of a container: natvis puts [size], [capacity] and the like first.
    private const int MaxMembersBeforeFirstItem = 8;

    /// <summary>True when reading stopped because the time ran out.</summary>
    public bool Incomplete { get; private set; }

    public List<VariableInfo> ReadAll(IEnumerable<(IValueNode Node, string? Name)> variables, int depth)
    {
        var result = new List<VariableInfo>();
        foreach (var (node, name) in variables)
        {
            if (TimeUp())
            {
                break;
            }

            result.Add(Read(node, depth, name));
        }

        return result;
    }

    /// <summary>The value at a watch path such as <c>shape.origin.x</c>, or an error naming the part that is missing.</summary>
    public VariableInfo Watch(IReadOnlyList<IValueNode> locals, string path, int depth)
    {
        if (!WatchPath.TryParse(path, out var watchPath, out var error))
        {
            return new VariableInfo(path, null, null, error);
        }

        IValueNode? node = null;
        for (var i = 0; i < watchPath.Steps.Count; i++)
        {
            var step = watchPath.Steps[i];
            node = node is null ? Find(locals, step) : Find(node, step);
            if (node is null)
            {
                var where = i == 0 ? "the frame's variables" : $"'{watchPath.Prefix(i)}'";
                return new VariableInfo(path, null, null, Incomplete ? "Not found before the time ran out." : $"No '{step}' in {where}.");
            }
        }

        return Read(watchPath.Dereference ? Pointee(node!) : node!, depth, path);
    }

    /// <summary>
    /// The variables the Autos window would show for these source lines: the locals named in them, in the order of
    /// <paramref name="locals"/>, then the members of <c>this</c> named without <c>this-&gt;</c>. Comments are ignored.
    /// </summary>
    public static IEnumerable<(IValueNode Node, string? Name)> Autos(IReadOnlyList<IValueNode> locals, IEnumerable<string> sourceLines)
    {
        var names = sourceLines
            .Select(line => line.IndexOf("//", StringComparison.Ordinal) is var comment and >= 0 ? line[..comment] : line)
            .SelectMany(code => Identifier().Matches(code))
            .Select(match => match.Value)
            .ToHashSet(StringComparer.Ordinal);
        var used = locals.Where(local => local.Name is { } name && names.Contains(name)).Select(local => (local, (string?)null)).ToList();
        var self = locals.FirstOrDefault(local => local.Name == "this");
        if (self is null)
        {
            return used;
        }

        var localNames = locals.Select(local => local.Name).ToHashSet(StringComparer.Ordinal);
        var members = Members(self)
            .Where(member => member.Name is { } name && names.Contains(name) && !localNames.Contains(name))
            .Select(member => (member, (string?)$"this->{member.Name}"));
        return used.Concat(members);
    }

    private VariableInfo Read(IValueNode node, int depth, string? name = null)
    {
        var value = node.Value;
        var info = node.IsValid
            ? new VariableInfo(name ?? NameOf(node), node.Type, value is null ? null : DebuggerText.Cut(value, MaxValueLength))
            : new VariableInfo(name ?? NameOf(node), node.Type, null, value);
        var count = node.MemberCount;
        if (count == 0)
        {
            return info;
        }

        // A string's members are its characters; its value already shows them.
        var members = depth > 0 && !(value is not null && Text().IsMatch(value)) ? ReadMembers(node, depth - 1) : null;
        return info with { Members = members, TotalMembers = members?.Count == count ? null : count };
    }

    private List<VariableInfo> ReadMembers(IValueNode node, int depth)
    {
        var members = new List<VariableInfo>();
        foreach (var member in Members(node))
        {
            if (members.Count == MaxMembers || TimeUp())
            {
                break;
            }

            if (!ServiceMembers.Contains(member.Name ?? ""))
            {
                members.Add(Read(member, depth));
            }
        }

        return members;
    }

    private IValueNode? Find(IReadOnlyList<IValueNode> locals, string name) => locals.FirstOrDefault(local => !TimeUp() && local.Name == name);

    private IValueNode? Find(IValueNode node, string step)
    {
        // Indexes are found from the position of [0], so a large container is not searched one member at a time.
        if (WatchPath.IndexOf(step) is { } index)
        {
            var first = Members(node).Take(MaxMembersBeforeFirstItem).Select((member, position) => (member, position)).FirstOrDefault(m => m.member.Name == "[0]");
            if (first.member is not null && node.Member(first.position + index) is { } item && item.Name == step)
            {
                return item;
            }
        }

        // Members of a base class sit under a member named like the base class.
        return Members(node).TakeWhile(_ => !TimeUp()).FirstOrDefault(member => member.Name == step)
            ?? Members(node).Where(member => member.Name is not null && member.Name == member.Type).Select(baseClass => Find(baseClass, step)).FirstOrDefault(found => found is not null);
    }

    // The pointed-to value of a pointer: its only member, unnamed. Pointers to classes show the members directly.
    private static IValueNode Pointee(IValueNode node) =>
        node.MemberCount == 1 && node.Member(0) is { Name: null or "" } pointee ? pointee : node;

    private static IEnumerable<IValueNode> Members(IValueNode node)
    {
        var count = node.MemberCount;
        for (var i = 0; i < count; i++)
        {
            if (node.Member(i) is { } member)
            {
                yield return member;
            }
        }
    }

    private static string NameOf(IValueNode node) => string.IsNullOrEmpty(node.Name) ? "*" : node.Name;

    private bool TimeUp() => Incomplete = Incomplete || timeUp();

    // A quoted string, maybe after the address of a char pointer: "text", L"text", 0x00007ff6 "text".
    [GeneratedRegex(@"^(0x[0-9A-Fa-f]+ )?(L|u8|u|U)?""")]
    private static partial Regex Text();

    // Names used on a line, not members of something else: count and shape in shape->origin.x + count.
    [GeneratedRegex(@"(?<!(\.|->|::)\s*)\b[A-Za-z_]\w*")]
    private static partial Regex Identifier();
}

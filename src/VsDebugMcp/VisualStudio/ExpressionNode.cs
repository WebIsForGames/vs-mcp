using EnvDTE;

namespace VsDebugMcp.VisualStudio;

/// <summary>
/// An <see cref="Expression"/> from the Locals tree, each property read on first use: every read is a call into
/// Visual Studio. A property Visual Studio refuses to give reads as empty. Use only on the STA thread.
/// </summary>
internal sealed class ExpressionNode : IValueNode
{
    private readonly Lazy<string?> _name;
    private readonly Lazy<string?> _type;
    private readonly Lazy<string?> _value;
    private readonly Lazy<bool> _isValid;
    private readonly Lazy<Expressions?> _members;
    private readonly Lazy<int> _memberCount;

    private ExpressionNode(Expression expression)
    {
        _name = new(() => ComValue.Try(() => expression.Name));
        _type = new(() => ComValue.NullIfEmpty(ComValue.Try(() => expression.Type)));
        _value = new(() => ComValue.Try(() => expression.Value));
        _isValid = new(() => ComValue.Try(() => expression.IsValidValue));
        _members = new(() => ComValue.Try(() => expression.DataMembers));
        _memberCount = new(() => _members.Value is { } members ? ComValue.Try(() => members.Count) : 0);
    }

    public string? Name => _name.Value;
    public string? Type => _type.Value;
    public string? Value => _value.Value;
    public bool IsValid => _isValid.Value;
    public int MemberCount => _memberCount.Value;

    public IValueNode? Member(int index) => _members.Value is { } members ? At(members, index) : null;

    /// <summary>
    /// The items of a collection such as <see cref="StackFrame.Locals"/>. Items are read by index: in optimized code
    /// enumerating returns nothing and single items can fail although Count includes them.
    /// </summary>
    public static IEnumerable<IValueNode> All(Expressions expressions)
    {
        var count = ComValue.Try(() => expressions.Count);
        for (var i = 0; i < count; i++)
        {
            if (At(expressions, i) is { } node)
            {
                yield return node;
            }
        }
    }

    private static ExpressionNode? At(Expressions expressions, int index) =>
        ComValue.Try(() => expressions.Item(index + 1)) is { } expression ? new ExpressionNode(expression) : null;
}

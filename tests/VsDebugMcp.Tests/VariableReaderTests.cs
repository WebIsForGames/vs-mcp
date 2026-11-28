using VsDebugMcp.VisualStudio;

namespace VsDebugMcp.Tests;

public class VariableReaderTests
{
    private static readonly Node Origin = new("origin", "{x=3 y=4 }", "Point", members: [new("x", "3"), new("y", "4")]);
    private static readonly Node Local = new("local", "{name=0x1 \"square\" origin={x=3 y=4 } }", "Shape", members: [new("name", "0x00007ff6 \"square\"", "const char *", members: [new("", "115 's'", "char")]), Origin]);
    private static readonly Node Three = new("three", "{ size=3 }", "std::vector<int>", members: [new("[capacity]", "3"), new("[allocator]", "allocator"), new("[0]", "1"), new("[1]", "2"), new("[2]", "3"), new("[Raw View]", "{...}")]);
    private static readonly Node Names = new("names", "{ size=2 }", "std::map<std::string,int>", members: [new("[comparator]", "less"), new("[allocator]", "allocator"), new("[\"one\"]", "1"), new("[\"two\"]", "2")]);
    private static readonly Node Pointer = new("pointer", "0x000000f9461dec24 {42}", "int *", members: [new("", "42")]);
    private static readonly Node Optimized = new("count", "Variable is optimized away and not available.", null, isValid: false);
    private static readonly Node Derived = new("derived", "{...}", "Derived", members: [new("Base", "{base=1 }", "Base", members: [new("base", "1")]), new("own", "2")]);

    private static readonly List<IValueNode> Locals = [Local, Three, Names, Pointer, Optimized, Derived];

    [Fact]
    public void ReadsValuesWithoutMembersAtDepthZero()
    {
        var local = Read(Local, depth: 0);

        Assert.Equal(new VariableInfo("local", "Shape", Local.Value, TotalMembers: 2), local);
    }

    [Fact]
    public void ReadsMembersDownToTheDepth()
    {
        var local = Read(Local, depth: 1);

        Assert.Equal(["name", "origin"], local.Members!.Select(member => member.Name));
        Assert.Null(local.TotalMembers);
        Assert.Null(local.Members![1].Members);
        Assert.Equal(2, local.Members[1].TotalMembers);
    }

    [Fact]
    public void LeavesOutNatvisMembersAndCountsThem()
    {
        var three = Read(Three, depth: 1);

        Assert.Equal(["[capacity]", "[0]", "[1]", "[2]"], three.Members!.Select(member => member.Name));
        Assert.Equal(6, three.TotalMembers);
    }

    [Fact]
    public void DoesNotExpandStrings() => Assert.Null(Read(Local, depth: 2).Members![0].Members);

    [Fact]
    public void ReadsAtMostFiftyMembers()
    {
        var many = Container("many", 10_000);

        var result = Read(many, depth: 1);

        Assert.Equal(VariableReader.MaxMembers, result.Members!.Count);
        Assert.Equal(10_003, result.TotalMembers);
        Assert.True(many.MembersRead < 60);
    }

    [Fact]
    public void CutsLongValues()
    {
        var value = Read(new Node("longText", "\"" + new string('x', 600) + "\""), depth: 0).Value!;

        Assert.StartsWith("\"xxx", value);
        Assert.EndsWith("... (602 characters)", value);
    }

    [Fact]
    public void ReportsAMissingValueAsError() =>
        Assert.Equal(new VariableInfo("count", null, null, "Variable is optimized away and not available."), Read(Optimized, depth: 1));

    [Fact]
    public void NamesThePointeeOfAPointer() => Assert.Equal("*", Read(Pointer, depth: 1).Members![0].Name);

    [Fact]
    public void StopsWhenTheTimeIsUp()
    {
        var calls = 0;
        var reader = new VariableReader(() => ++calls > 2);

        var result = reader.ReadAll(Locals.Select(local => (local, (string?)null)), depth: 0);

        Assert.Equal(2, result.Count);
        Assert.True(reader.Incomplete);
    }

    [Theory]
    [InlineData("local.origin.x", "3")]
    [InlineData("local->origin", "{x=3 y=4 }")]
    [InlineData("three[2]", "3")]
    [InlineData("names[\"two\"]", "2")]
    [InlineData("*pointer", "42")]
    [InlineData("derived.base", "1")]
    [InlineData("derived.own", "2")]
    public void FindsValuesAtWatchPaths(string path, string value)
    {
        var result = new VariableReader(() => false).Watch(Locals, path, depth: 0);

        Assert.Equal(path, result.Name);
        Assert.Equal(value, result.Value);
    }

    [Fact]
    public void FindsAnIndexWithoutReadingTheMembersBeforeIt()
    {
        var many = Container("many", 10_000);

        var result = new VariableReader(() => false).Watch([many], "many[5000]", depth: 0);

        Assert.Equal("7", result.Value);
        Assert.True(many.MembersRead < 10);
    }

    [Theory]
    [InlineData("missing", "No 'missing' in the frame's variables.")]
    [InlineData("local.origin.z", "No 'z' in 'local.origin'.")]
    [InlineData("three[3]", "No '[3]' in 'three'.")]
    [InlineData("count + 1", "not a variable path")]
    public void ReportsWatchPathsThatAreNotFound(string path, string error) =>
        Assert.Contains(error, new VariableReader(() => false).Watch(Locals, path, depth: 0).Error);

    [Fact]
    public void PicksAutosFromTheSourceLines()
    {
        Node self = new("this", "0x1 {m_count=2 total=0 }", "Counter *", members: [new("m_count", "2"), new("total", "0")]);
        Node total = new("total", "5");
        Node unused = new("unused", "0");

        var autos = VariableReader.Autos([self, total, unused, Origin], ["    total += m_count * other.origin; // unused?", "{"]).ToList();

        Assert.Equal([(total, null), (self.Members[0], "this->m_count")], autos.Select(auto => ((Node)auto.Node, auto.Name)));
    }

    private static VariableInfo Read(IValueNode node, int depth) => new VariableReader(() => false).ReadAll([(node, null)], depth).Single();

    private static Node Container(string name, int count) =>
        new(name, $"{{ size={count} }}", "std::vector<int>", count + 3, index => index switch
        {
            0 => new Node("[capacity]", count.ToString()),
            1 => new Node("[allocator]", "allocator"),
            _ when index == count + 2 => new Node("[Raw View]", "{...}"),
            _ => new Node($"[{index - 2}]", "7"),
        });

    private sealed class Node : IValueNode
    {
        private readonly Func<int, Node> _member;

        public Node(string name, string value, string? type = "int", bool isValid = true, Node[]? members = null)
            : this(name, value, type, members?.Length ?? 0, index => members![index], isValid)
        {
            Members = members ?? [];
        }

        public Node(string name, string value, string? type, int memberCount, Func<int, Node> member, bool isValid = true)
        {
            Name = name;
            Value = value;
            Type = type;
            MemberCount = memberCount;
            IsValid = isValid;
            _member = member;
            Members = [];
        }

        public Node[] Members { get; }
        public int MembersRead { get; private set; }
        public string? Name { get; }
        public string? Type { get; }
        public string? Value { get; }
        public bool IsValid { get; }
        public int MemberCount { get; }

        public IValueNode? Member(int index)
        {
            MembersRead++;
            return index < MemberCount ? _member(index) : null;
        }
    }
}

using System.ComponentModel;
using ModelContextProtocol.Server;
using VsDebugMcp.VisualStudio;

namespace VsDebugMcp.Tools;

[McpServerToolType]
public sealed class VariableTools(DebuggerService debugger)
{
    private const string FrameDescription =
        "Frame index in vs_get_call_stack, 0 for its first frame. Omit for the frame of the stop's location.";

    private const string Values =
        "Values are read as the debugger formats them; nothing is evaluated, so reading has no side effects in the program.";

    [McpServerTool(Name = "vs_get_locals", ReadOnly = true)]
    [Description(
        "Returns the arguments and local variables of a stack frame in break mode, as the Locals window shows them: name, type " +
        "and value, and members down to depth. Error tells why a value is missing, e.g. optimized away. " + Values)]
    public Task<FrameVariables> GetLocals(
        [Description(FrameDescription)] int? frame = null,
        [Description("Levels of members to include, 0-3. Default 0: values only, with totalMembers for values that have members.")]
        int depth = DebuggerService.DefaultVariableDepth) =>
        debugger.GetLocalsAsync(frame, depth);

    [McpServerTool(Name = "vs_get_autos", ReadOnly = true)]
    [Description(
        "Returns the variables used on the current and previous source line of a stack frame in break mode, like the Autos " +
        "window: locals named there, and members of this named without this->. " + Values)]
    public Task<FrameVariables> GetAutos(
        [Description(FrameDescription)] int? frame = null,
        [Description("Levels of members to include, 0-3. Default 0.")] int depth = DebuggerService.DefaultVariableDepth) =>
        debugger.GetAutosAsync(frame, depth);

    [McpServerTool(Name = "vs_get_watch", ReadOnly = true)]
    [Description(
        "Returns values at variable paths in a stack frame in break mode, like the Watch window but without evaluating: a " +
        "name, then members (. or ->), indexes ([5]) and string keys ([\"one\"]), optionally with a leading * for a " +
        "pointer's value. Indexes work on arrays and containers, not on raw pointers; operators, casts and function calls " +
        "are not supported. " + Values)]
    public Task<FrameVariables> GetWatch(
        [Description("Variable paths, 1-20, e.g. shape.origin.x, items[5], names[\"one\"], *pointer.")] string[] paths,
        [Description(FrameDescription)] int? frame = null,
        [Description("Levels of members to include, 0-3. Default 1.")] int depth = DebuggerService.DefaultWatchDepth) =>
        debugger.GetWatchAsync(paths, frame, depth);
}

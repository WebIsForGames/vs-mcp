namespace VsDebugMcp.VisualStudio;

public sealed record InstanceInfo(
    int ProcessId,
    string Version,
    string? Solution,
    string? Configuration,
    string? Mode,
    bool Selected,
    string? Error);

/// <param name="BindState">
/// "notDebugging", "bound" (code was found for the line) or "unbound" (module not loaded yet, no symbols, or no code at the line).
/// </param>
/// <param name="BoundLines">Lines the debugger actually bound to; may differ from <paramref name="Line"/>.</param>
public sealed record BreakpointInfo(
    string? File,
    int? Line,
    string? Function,
    string? Condition,
    bool Enabled,
    int Hits,
    string BindState,
    int[]? BoundLines,
    bool? AlreadyExisted = null);

public sealed record SourceLocation(string? File, int? Line, string? Function, string? Module);

public sealed record BreakpointHit(string? File, int? Line, string? Function, int Hits);

/// <param name="TotalFrames">Frames on the stack; more than <paramref name="Frames"/> when the list was cut short.</param>
/// <param name="Frames">The current frame first, then its callers.</param>
public sealed record CallStack(int TotalFrames, List<SourceLocation> Frames);

/// <param name="Lines">Debug output pane lines, oldest first.</param>
/// <param name="SkippedLines">Earlier lines left out to keep within maxLines.</param>
public sealed record DebugOutput(List<string> Lines, int SkippedLines, string? Note = null);

/// <param name="Value">The value as the Locals window shows it, cut to 500 characters.</param>
/// <param name="Error">Why there is no value, e.g. "Variable is optimized away and not available.".</param>
/// <param name="Members">Members down to the requested depth, at most 50 per level, without natvis members such as [allocator].</param>
/// <param name="TotalMembers">How many members the debugger has, natvis ones included, when not all are in <paramref name="Members"/>.</param>
public sealed record VariableInfo(
    string Name,
    string? Type,
    string? Value,
    string? Error = null,
    List<VariableInfo>? Members = null,
    int? TotalMembers = null);

/// <param name="Frame">The stack frame the variables belong to.</param>
/// <param name="Incomplete">True when reading stopped after 3 s; ask for less depth or use vs_get_watch.</param>
public sealed record FrameVariables(SourceLocation? Frame, List<VariableInfo> Variables, bool? Incomplete = null, string? Note = null);

/// <param name="Mode">"design" (not debugging), "run" or "break".</param>
/// <param name="BreakReason">Why the debugger stopped, e.g. "breakpoint", "exceptionThrown", "step"; break mode only.</param>
/// <param name="Location">
/// Where execution stopped in source code: the current stack frame, or its nearest caller with source when the
/// current frame has none; break mode only.
/// </param>
/// <param name="Breakpoint">Breakpoint that caused the break, when <paramref name="BreakReason"/> is "breakpoint".</param>
/// <param name="StoppedIn">The frame execution stopped in when it has no source, e.g. a CRT function.</param>
/// <param name="ExceptionMessage">
/// What Visual Studio wrote to the Debug output pane for an exception stop, e.g. "Exception thrown: read access
/// violation."; worded in the Visual Studio UI language.
/// </param>
public sealed record DebuggerState(
    string Mode,
    string? BreakReason,
    SourceLocation? Location,
    BreakpointHit? Breakpoint,
    string? Process,
    SourceLocation? StoppedIn = null,
    string? ExceptionMessage = null,
    bool? TimedOut = null,
    string? Note = null);

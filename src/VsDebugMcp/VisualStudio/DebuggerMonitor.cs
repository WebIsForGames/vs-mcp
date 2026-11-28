using EnvDTE;
using EnvDTE80;

namespace VsDebugMcp.VisualStudio;

/// <summary>
/// Follows one Visual Studio debugger beyond what polling shows. It counts transitions into run and break mode, so a
/// new stop that looks like the previous one (a __debugbreak in a loop) or a program that exits between two polls is
/// still noticed. It also reads the Debug output pane: the program's debug output, and the only place automation shows
/// native exception messages.
/// Create it and call the output methods on the STA thread; Visual Studio raises the events on RPC threads.
/// </summary>
public sealed class DebuggerMonitor
{
    // GUID_OutWindowDebugPane: the pane name follows the UI language, the GUID does not.
    private static readonly Guid DebugPaneGuid = new("FC076020-078A-11D1-A7DF-00A0C9110051");

    private readonly DTE _dte;

    // The event source must stay referenced, or the subscription ends when it is collected.
    private readonly DebuggerEvents? _events;
    private int _runs;
    private int _breaks;
    private int _sessions;

    // Debug pane offsets with the debugging session they were taken in: Visual Studio clears the pane when a session
    // starts, so an offset from an earlier session points into text that is gone.
    private (int Session, int Offset) _outputMark = (0, 1);
    private (int Session, int Offset) _newOutputMark = (0, 1);

    public DebuggerMonitor(DTE dte)
    {
        _dte = dte;
        _events = ComValue.Try(() =>
        {
            var events = dte.Events.DebuggerEvents;
            events.OnEnterRunMode += reason =>
            {
                Interlocked.Increment(ref _runs);
                if (reason is dbgEventReason.dbgEventReasonLaunchProgram or dbgEventReason.dbgEventReasonAttachProgram)
                {
                    Interlocked.Increment(ref _sessions);
                }
            };
            events.OnEnterBreakMode += (dbgEventReason reason, ref dbgExecutionAction action) => Interlocked.Increment(ref _breaks);
            return events;
        });
    }

    /// <summary>Transitions into run and break mode seen since the monitor was created; zero without events.</summary>
    public (int Runs, int Breaks) Transitions => (Volatile.Read(ref _runs), Volatile.Read(ref _breaks));

    /// <summary>Remembers the end of the Debug pane, so <see cref="ReadOutput"/> returns only text written after it.</summary>
    public void MarkOutput() => _outputMark = (Session, ComValue.Try(() => DebugPane()?.TextDocument.EndPoint.AbsoluteCharOffset) ?? 1);

    /// <summary>
    /// Debug pane text written since <see cref="MarkOutput"/>, or all of it if the pane was cleared or a new session
    /// started since then.
    /// </summary>
    public string? ReadOutput() => Read(OffsetIn(_outputMark))?.Text;

    /// <summary>
    /// Debug pane text written since the previous call in this debugging session, or all of it with
    /// <paramref name="fromStart"/> and on the first call of a session. Null while Visual Studio does not expose the
    /// pane's text, as in an instance that was just opened.
    /// </summary>
    public string? ReadNewOutput(bool fromStart)
    {
        var session = Session;
        if (Read(fromStart ? 1 : OffsetIn(_newOutputMark)) is not { } read)
        {
            return null;
        }

        _newOutputMark = (session, read.End);
        return read.Text;
    }

    private int Session => Volatile.Read(ref _sessions);

    private int OffsetIn((int Session, int Offset) mark) => mark.Session == Session ? mark.Offset : 1;

    // Text from the offset to the end and the end offset; all of it if the pane was cleared since the offset was taken.
    // Offsets count a line break as one character, the same way for reading and moving.
    private (string Text, int End)? Read(int start) => ComValue.Try<(string, int)?>(() =>
    {
        if (DebugPane()?.TextDocument is not { } document)
        {
            return null;
        }

        var end = document.EndPoint.AbsoluteCharOffset;
        var from = document.StartPoint.CreateEditPoint();
        if (start <= end)
        {
            from.MoveToAbsoluteOffset(start);
        }

        var to = document.StartPoint.CreateEditPoint();
        to.MoveToAbsoluteOffset(end);
        return (from.GetText(to), end);
    });

    private OutputWindowPane? DebugPane()
    {
        var panes = ((DTE2)_dte).ToolWindows.OutputWindow.OutputWindowPanes;
        for (var i = 1; i <= panes.Count; i++)
        {
            var pane = panes.Item(i);
            if (Guid.TryParse(pane.Guid, out var guid) && guid == DebugPaneGuid)
            {
                return pane;
            }
        }

        return null;
    }
}

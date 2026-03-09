using System.Collections.Generic;

namespace TinyMesh.Core.Commands;

public class CommandStack
{
    private readonly List<ICommand> _undoStack = new();
    private readonly List<ICommand> _redoStack = new();
    private readonly int _maxDepth;

    public CommandStack(int maxDepth = 100) { _maxDepth = maxDepth; }

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;
    public int UndoCount => _undoStack.Count;
    public int RedoCount => _redoStack.Count;
    public IReadOnlyList<ICommand> UndoStack => _undoStack;
    public IReadOnlyList<ICommand> RedoStack => _redoStack;

    public void Execute(ICommand command)
    {
        command.Execute();
        _undoStack.Add(command);
        _redoStack.Clear(); // new action invalidates redo history

        // Enforce depth limit
        while (_undoStack.Count > _maxDepth)
            _undoStack.RemoveAt(0);
    }

    public void Undo()
    {
        if (!CanUndo) return;
        var cmd = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        cmd.Undo();
        _redoStack.Add(cmd);
    }

    public void Redo()
    {
        if (!CanRedo) return;
        var cmd = _redoStack[^1];
        _redoStack.RemoveAt(_redoStack.Count - 1);
        cmd.Execute();
        _undoStack.Add(cmd);
    }

    public void Clear()
    {
        _undoStack.Clear();
        _redoStack.Clear();
    }
}

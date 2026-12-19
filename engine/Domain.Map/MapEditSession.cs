using System;
using System.Collections.Generic;
using System.Linq;

namespace Domain.Map;

/// <summary>
/// Editing one map: painting cell states, moving the grid, auto-reading dark cells as impassable, with a
/// short undo history and an unsaved-changes flag. One paint stroke is one undo step; a run of grid or
/// auto-read changes (dragging a slider) is one step until something else happens.
/// <para>
/// Auto-read never touches cells painted by hand in this session, and never decides challenging ground:
/// challenging cells are left alone, and other cells become impassable when darker than the threshold and
/// clear otherwise.
/// </para>
/// <para>
/// The map's name and lore are edited here too. They aren't part of undo (their text boxes have their own),
/// but they count as unsaved changes.
/// </para>
/// </summary>
public sealed class MapEditSession
{
    public const int DefaultUndoDepth = 3;
    /// <summary>Cells this close to the threshold (either side) are flagged as borderline.</summary>
    public const double BorderlineBand = 0.04;

    private sealed record Snapshot(HexLayout Layout, CellState[,] States, HashSet<HexCoord> HandPainted, bool Dirty);

    private readonly LinkedList<Snapshot> _undo = new();
    private HashSet<HexCoord> _handPainted = new();
    private int _undoDepth;
    private string? _runKind;
    private bool _strokeOpen;
    private bool _strokeChanged;

    public MapEditSession(BattleMap map, int undoDepth = DefaultUndoDepth, bool dirty = false)
    {
        Map = map.WithLayout(map.Layout);   // a working copy, without tokens or effects
        UndoDepth = undoDepth;
        Dirty = dirty;
    }

    public BattleMap Map { get; private set; }

    private bool _cellsDirty;
    private bool _infoDirty;

    /// <summary>True when there are changes since the map was opened or last saved.</summary>
    public bool Dirty
    {
        get => _cellsDirty || _infoDirty;
        private set => _cellsDirty = value;
    }

    /// <summary>Brush radius 0 paints one cell; radius 1 paints the cell and its six neighbours.</summary>
    public const int LargeBrushRadius = 1;

    public int UndoCount => _undo.Count;

    public int UndoDepth
    {
        get => _undoDepth;
        set
        {
            _undoDepth = Math.Clamp(value, 0, 100);
            while (_undo.Count > _undoDepth) _undo.RemoveFirst();
        }
    }

    public IReadOnlyCollection<HexCoord> HandPainted => _handPainted;

    public void MarkSaved()
    {
        Dirty = false;
        _infoDirty = false;
        // Every earlier state now differs from the saved file, so undoing back to one is an unsaved change.
        var steps = _undo.Select(u => u with { Dirty = true }).ToList();
        _undo.Clear();
        foreach (var step in steps) _undo.AddLast(step);
    }

    // ---- Painting -----------------------------------------------------------------------------

    public void BeginStroke()
    {
        EndStroke();
        Checkpoint(null);
        _strokeOpen = true;
        _strokeChanged = false;
    }

    /// <summary>Paints one cell inside a stroke (starting one if needed). Returns true if the cell changed.</summary>
    public bool Paint(HexCoord cell, CellState state)
    {
        if (!_strokeOpen) BeginStroke();
        if (!Map.Layout.Contains(cell)) return false;
        _handPainted.Add(cell);
        if (!Map.SetState(cell, state)) return false;
        _strokeChanged = Dirty = true;
        return true;
    }

    /// <summary>
    /// Paints the cells within <paramref name="radius"/> of a cell (0 = that cell alone, 1 = with its six
    /// neighbours), inside a stroke. Cells off the map are skipped. Returns how many cells changed.
    /// </summary>
    public int PaintBrush(HexCoord cell, int radius, CellState state)
    {
        int changed = 0;
        foreach (var c in cell.Disc(radius))
            if (Paint(c, state)) changed++;
        return changed;
    }

    /// <summary>
    /// Sets every cell on the map to one state, as one undo step. It's a fresh start: no cell counts as
    /// hand-painted afterwards, so auto-read can work on all of them. Returns how many cells changed.
    /// </summary>
    public int Fill(CellState state)
    {
        EndStroke();
        // Check first: a fill that changes nothing mustn't take an undo step (or push an old one out).
        if (Map.Layout.AllCells().All(c => Map.StateOf(c) == state)) { _handPainted = new HashSet<HexCoord>(); return 0; }
        Checkpoint(null);   // before clearing the hand-painted marks, so undo brings them back
        _handPainted = new HashSet<HexCoord>();
        int changed = 0;
        foreach (var c in Map.Layout.AllCells())
            if (Map.SetState(c, state)) changed++;
        Dirty = true;
        return changed;
    }

    /// <summary>Changes the map's name and lore. Returns true if either changed.</summary>
    public bool SetInfo(string name, string lore)
    {
        string oldName = Map.Name, oldLore = Map.Lore;
        Map.Name = name;
        Map.Lore = lore ?? "";
        bool changed = Map.Name != oldName || Map.Lore != oldLore;
        if (changed) _infoDirty = true;
        return changed;
    }

    public void EndStroke()
    {
        if (!_strokeOpen) return;
        _strokeOpen = false;
        // A stroke that changed nothing shouldn't use up an undo step. Cells it touched stay marked as
        // hand-painted, though: painting clear over clear still says "keep this clear".
        if (!_strokeChanged && _undo.Count > 0) _undo.RemoveLast();
    }

    /// <summary>Takes back the open stroke entirely (e.g. a touch that turned into a pinch).</summary>
    public void CancelStroke()
    {
        if (!_strokeOpen) return;
        _strokeOpen = false;
        if (_undo.Count == 0) return;
        var before = _undo.Last!.Value;
        _undo.RemoveLast();
        if (_strokeChanged)
        {
            Map = Map.FromStates(before.Layout, before.States);
            Dirty = before.Dirty;
        }
        _handPainted = before.HandPainted;
    }

    // ---- Grid ---------------------------------------------------------------------------------

    /// <summary>Moves or resizes the grid; the column and row counts follow so the grid covers the image.</summary>
    public void SetGrid(double size, PixelPoint origin)
    {
        EndStroke();
        if (size == Map.Layout.Size && origin == Map.Layout.Origin) return;
        int w = Map.ImageWidth > 0 ? Map.ImageWidth : (int)Math.Ceiling(Map.Layout.CenterOf(new(Map.Layout.Columns - 1, Map.Layout.Rows - 1)).X);
        int h = Map.ImageHeight > 0 ? Map.ImageHeight : (int)Math.Ceiling(Map.Layout.CenterOf(new(0, Map.Layout.Rows - 1)).Y);
        var layout = HexLayout.CoverImage(size, origin, w, h);
        Checkpoint("grid");
        Map = Map.WithLayout(layout);
        _handPainted.RemoveWhere(c => !layout.Contains(c));
        Dirty = true;
    }

    // ---- Auto-read ----------------------------------------------------------------------------

    /// <summary>
    /// Marks cells darker than the threshold impassable and the rest clear, skipping hand-painted and
    /// challenging cells. Returns how many cells changed.
    /// </summary>
    public int ApplyAutoRead(IReadOnlyDictionary<HexCoord, double> brightness, double threshold, bool newStep = true)
    {
        EndStroke();
        if (newStep) Checkpoint("autoread");
        int changed = 0;
        foreach (var (cell, b) in brightness)
        {
            if (!Map.Layout.Contains(cell) || _handPainted.Contains(cell)) continue;
            if (Map.StateOf(cell) == CellState.Challenging) continue;
            if (Map.SetState(cell, b < threshold ? CellState.Impassable : CellState.Clear)) changed++;
        }
        if (changed > 0) Dirty = true;
        return changed;
    }

    /// <summary>Cells auto-read would decide, whose brightness is within the borderline band of the threshold.</summary>
    public HashSet<HexCoord> Borderline(IReadOnlyDictionary<HexCoord, double> brightness, double threshold) =>
        brightness
            .Where(kv => Math.Abs(kv.Value - threshold) <= BorderlineBand
                && Map.Layout.Contains(kv.Key)
                && !_handPainted.Contains(kv.Key)
                && Map.StateOf(kv.Key) != CellState.Challenging)
            .Select(kv => kv.Key)
            .ToHashSet();

    // ---- Undo ---------------------------------------------------------------------------------

    /// <summary>Records the state before a change. A run of the same kind (null = never merged) is one step.</summary>
    private void Checkpoint(string? kind)
    {
        if (kind is not null && kind == _runKind) return;
        _runKind = kind;
        if (_undoDepth == 0) return;
        _undo.AddLast(new Snapshot(Map.Layout, Map.CopyStates(), new HashSet<HexCoord>(_handPainted), _cellsDirty));
        while (_undo.Count > _undoDepth) _undo.RemoveFirst();
    }

    public bool Undo()
    {
        EndStroke();
        if (_undo.Count == 0) return false;
        var s = _undo.Last!.Value;
        _undo.RemoveLast();
        Map = Map.FromStates(s.Layout, s.States);
        _handPainted = s.HandPainted;
        Dirty = s.Dirty;
        _runKind = null;
        return true;
    }
}

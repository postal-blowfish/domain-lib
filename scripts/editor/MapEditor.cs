using System;
using System.Collections.Generic;
using System.Linq;
using Domain.Map;
using DomainLib.Map;
using Godot;

namespace DomainLib.Editor;

/// <summary>
/// The map editor panel, in three tabs. While open, the map view is in edit mode.
/// <list type="bullet">
/// <item>Paint: a left drag paints the active state, Ctrl + left drag erases back to clear, keys 1/2/3 pick
/// the state. Two brushes, one cell or a cell and its six neighbours (B switches). Fill the whole map
/// with clear or impassable (asks first). Auto-read marks dark cells impassable from a brightness
/// threshold and outlines borderline cells for a person to decide.</item>
/// <item>Grid: fits the grid to the image (hex size and offset).</item>
/// <item>Info: the map's name and lore, and a placeholder for map-wide mechanics.</item>
/// </list>
/// Ctrl+Z undoes, Ctrl+S saves. Navigation is unchanged (right drag, Shift + mouse, WASD, wheel, pinch).
/// Every slider has a number box next to it that can be typed into. Maps save to the player's maps folder
/// (see <see cref="MapLibrary"/>); an edited built-in map is saved there as a copy.
/// </summary>
public partial class MapEditor : PanelContainer
{
    private static readonly string[] StateNames = ["Clear", "Challenging", "Impassable"];
    private static readonly string[] BrushNames = ["Small", "Large"];

    private MapView _view = null!;
    private MapEditSession? _session;
    private string _path = "";              // the map file being edited (res://, user:// or a path on disk)
    private string? _returnPath;            // map to go back to if a new, never-saved map is closed
    private string? _imageSource;           // where the map's image is now, for copying it next to a new save
    private byte[]? _rgb;
    private int _imageWidth, _imageHeight;
    private Dictionary<HexCoord, double> _brightness = new();
    private CellState _active = CellState.Impassable;
    private CellState _strokeState;
    private int _brushRadius;

    private Label _title = null!;
    private Label _message = null!;
    private readonly Button[] _stateButtons = new Button[3];
    private SliderField _size = null!, _offsetX = null!, _offsetY = null!, _threshold = null!;
    private Label _borderlineLabel = null!;
    private Button _undoButton = null!;
    private SpinBox _undoDepth = null!;
    private readonly Button[] _brushButtons = new Button[2];
    private LineEdit _name = null!;
    private TextEdit _lore = null!;
    private Label _mechanics = null!;
    private bool _showingInfo;

    /// <summary>The Done button was pressed; the owner checks for unsaved changes, then calls <see cref="Close"/>.</summary>
    public event Action? DoneRequested;

    public bool IsOpen => _session is not null;
    public bool HasUnsavedChanges => _session?.Dirty == true;
    public MapEditSession? Session => _session;
    public CellState ActiveState => _active;
    public string Path => _path;
    public int BrushRadius => _brushRadius;
    /// <summary>The fill confirmation that's open, if any (for tests).</summary>
    public ConfirmationDialog? PendingFill { get; private set; }

    // ---- Building the panel -------------------------------------------------------------------

    public void Init(MapView view)
    {
        _view = view;
        _view.StrokeStarted += erase =>
        {
            _strokeState = erase ? CellState.Clear : _active;
            _session?.BeginStroke();
        };
        _view.StrokeCell += cell =>
        {
            if (_session?.PaintBrush(cell, _brushRadius, _strokeState) > 0) Refresh();
        };
        _view.StrokeEnded += () => { _session?.EndStroke(); Refresh(); };
        _view.StrokeCancelled += () => { _session?.CancelStroke(); Refresh(); };
        Build();
        Visible = false;
    }

    private void Build()
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        AddChild(box);

        _title = new Label { Text = "Map Editor" };
        _title.AddThemeFontSizeOverride("font_size", 18);
        box.AddChild(_title);

        var tabs = new TabContainer { CustomMinimumSize = new Vector2(340, 0) };
        box.AddChild(tabs);
        tabs.AddChild(BuildPaintTab());
        tabs.AddChild(BuildGridTab());
        tabs.AddChild(BuildInfoTab());

        box.AddChild(Section("History"));
        var undoRow = new HBoxContainer();
        _undoButton = new Button { Text = "Undo", FocusMode = FocusModeEnum.None, TooltipText = "Ctrl+Z" };
        _undoButton.Pressed += Undo;
        undoRow.AddChild(_undoButton);
        undoRow.AddChild(new Label { Text = "  Steps kept", SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right });
        _undoDepth = new SpinBox { MinValue = 0, MaxValue = 20, Step = 1, Value = AppSettings.LoadUndoDepth(), TooltipText = "How many undo steps to keep" };
        _undoDepth.ValueChanged += v =>
        {
            if (_session is not null) _session.UndoDepth = (int)v;
            AppSettings.SaveUndoDepth((int)v);
            Refresh();
        };
        undoRow.AddChild(_undoDepth);
        box.AddChild(undoRow);

        box.AddChild(new HSeparator());
        var actions = new HBoxContainer();
        var save = new Button { Text = "Save", FocusMode = FocusModeEnum.None, TooltipText = "Ctrl+S", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        save.Pressed += () => Save();
        var done = new Button { Text = "Done", FocusMode = FocusModeEnum.None, TooltipText = "Leave the editor", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        done.Pressed += () => DoneRequested?.Invoke();
        actions.AddChild(save);
        actions.AddChild(done);
        box.AddChild(actions);

        _message = Hint("");
        box.AddChild(_message);
        SetActive(_active);
        SetBrush(0);
    }

    private static VBoxContainer Tab(string name)
    {
        var tab = new VBoxContainer { Name = name };
        tab.AddThemeConstantOverride("separation", 6);
        return tab;
    }

    private VBoxContainer BuildPaintTab()
    {
        var tab = Tab("Paint");
        var states = new HBoxContainer();
        var group = new ButtonGroup();
        for (int i = 0; i < 3; i++)
        {
            var state = (CellState)i;
            var button = new Button
            {
                Text = $"{i + 1} {StateNames[i]}",
                ToggleMode = true,
                ButtonGroup = group,
                FocusMode = FocusModeEnum.None,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                TooltipText = $"Paint {StateNames[i].ToLowerInvariant()} (key {i + 1})",
            };
            button.Pressed += () => SetActive(state);
            _stateButtons[i] = button;
            states.AddChild(button);
        }
        tab.AddChild(states);

        var brushes = new HBoxContainer();
        brushes.AddChild(new Label { Text = "Brush" });
        var brushGroup = new ButtonGroup();
        for (int r = 0; r < 2; r++)
        {
            int radius = r;
            var button = new Button
            {
                Text = BrushNames[r],
                ToggleMode = true,
                ButtonGroup = brushGroup,
                FocusMode = FocusModeEnum.None,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                TooltipText = (r == 0 ? "Paint one cell at a time" : "Paint a cell and its six neighbours") + " (B switches)",
            };
            button.Pressed += () => SetBrush(radius);
            _brushButtons[r] = button;
            brushes.AddChild(button);
        }
        tab.AddChild(brushes);
        tab.AddChild(Hint("Left-drag paints. Ctrl + left-drag erases to clear. Right-drag, Shift + mouse or WASD pans."));

        var fills = new HBoxContainer();
        fills.AddChild(new Label { Text = "Fill map" });
        foreach (var state in new[] { CellState.Clear, CellState.Impassable })
        {
            var fill = new Button
            {
                Text = StateNames[(int)state] + "...",
                FocusMode = FocusModeEnum.None,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                TooltipText = $"Make every cell {StateNames[(int)state].ToLowerInvariant()} (asks first)",
            };
            fill.Pressed += () => AskFill(state);
            fills.AddChild(fill);
        }
        tab.AddChild(fills);

        tab.AddChild(Section("Auto-read"));
        _threshold = new SliderField("Threshold %", 0, 100, 1, 0,
            "Cells darker than this become impassable; 0 is off. Hand-painted and challenging cells are kept.");
        _threshold.ValueChanged += _ => OnThresholdChanged();
        tab.AddChild(_threshold);
        _borderlineLabel = Hint("");
        tab.AddChild(_borderlineLabel);
        return tab;
    }

    private VBoxContainer BuildGridTab()
    {
        var tab = Tab("Grid");
        _size = new SliderField("Hex size", 8, 200, 0.1, 48, "Corner-to-centre radius of a hex, in image pixels");
        _offsetX = new SliderField("Offset X", 0, 100, 0.1, 0, "Image x of the centre of cell 0,0");
        _offsetY = new SliderField("Offset Y", 0, 100, 0.1, 0, "Image y of the centre of cell 0,0");
        foreach (var field in new[] { _size, _offsetX, _offsetY })
        {
            field.ValueChanged += _ => OnGridChanged();
            tab.AddChild(field);
        }
        tab.AddChild(Hint("The grid grows or shrinks to cover the whole image. Cells that stay on the map keep their state."));
        return tab;
    }

    private VBoxContainer BuildInfoTab()
    {
        var tab = Tab("Info");
        tab.AddChild(new Label { Text = "Name" });
        _name = new LineEdit { PlaceholderText = "Map name" };
        _name.TextChanged += _ => OnInfoChanged();
        tab.AddChild(_name);
        tab.AddChild(new Label { Text = "Lore" });
        _lore = new TextEdit
        {
            PlaceholderText = "What is this place? Its history, what it's like, hooks for the story...",
            WrapMode = TextEdit.LineWrappingMode.Boundary,
            CustomMinimumSize = new Vector2(0, 140),
        };
        _lore.TextChanged += OnInfoChanged;
        tab.AddChild(_lore);
        tab.AddChild(Section("Map-wide mechanics"));
        _mechanics = Hint("");
        tab.AddChild(_mechanics);
        return tab;
    }

    private static Label Section(string text)
    {
        var label = new Label { Text = text };
        label.AddThemeColorOverride("font_color", new Color(0.75f, 0.8f, 0.95f));
        return label;
    }

    private static Label Hint(string text)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(330, 0) };
        label.AddThemeColorOverride("font_color", new Color(0.7f, 0.7f, 0.72f));
        label.AddThemeFontSizeOverride("font_size", 13);
        return label;
    }

    // ---- Opening and closing ------------------------------------------------------------------

    /// <summary>Opens a map file (res://, user:// or anywhere on disk). Returns an error message, or null.</summary>
    public string? OpenExisting(string path)
    {
        try
        {
            var map = MapLibrary.Read(path);
            string? imagePath = map.Image is { } image ? MapLibrary.FolderOf(path) + image : null;
            var texture = imagePath is not null ? MapView.LoadImage(imagePath) : null;
            Begin(path, map, texture, imagePath, dirty: false);
            return null;
        }
        catch (MapException e)
        {
            return e.Message;
        }
    }

    /// <summary>
    /// Starts a new map from an image anywhere on disk. It goes in the player's maps folder; the image is
    /// copied there when the map is first saved. Returns an error message, or null.
    /// </summary>
    public string? OpenNew(string name, string imageFile)
    {
        try
        {
            string path = MapLibrary.NewUserPath(name);
            string imageName = MapLibrary.UniqueImageName(MapLibrary.SlugOf(path), System.IO.Path.GetExtension(imageFile).ToLowerInvariant());
            var image = Image.LoadFromFile(imageFile);
            if (image is null || image.IsEmpty()) return $"Can't load the image {imageFile}.";
            int w = image.GetWidth(), h = image.GetHeight();
            // Start with about 20 columns across; the Grid sliders fit it properly.
            double size = Math.Clamp(w / (20 * Math.Sqrt(3)), 8, 200);
            var layout = HexLayout.CoverImage(size, new PixelPoint(Math.Sqrt(3) * size / 2, size), w, h);
            var map = new BattleMap(name.Trim(), layout, CellState.Clear, imageName, w, h);
            Begin(path, map, ImageTexture.CreateFromImage(image), imageFile, dirty: true);
            return null;
        }
        catch (MapException e)
        {
            return e.Message;
        }
    }

    private void Begin(string path, BattleMap map, Texture2D? texture, string? imageSource, bool dirty)
    {
        _returnPath = _view.CurrentPath;
        _path = path;
        _imageSource = imageSource;
        _session = new MapEditSession(map, (int)_undoDepth.Value, dirty);
        ReadImage(texture);
        _threshold.Value = 0;
        ShowGridValues();
        ShowInfo();
        _view.EditMode = true;
        _view.BrushRadius = _brushRadius;
        _view.ShowWorkingMap(_session.Map, null, texture);
        _message.Text = MapLibrary.SourceOf(path) == MapSource.BuiltIn
            ? "This is a built-in map: saving keeps it as is and saves your version to your maps folder."
            : "";
        Visible = true;
        Refresh();
    }

    /// <summary>Leaves the editor and shows the saved map (or the previous one if a new map was never saved).</summary>
    public void Close()
    {
        if (_session is null) return;
        _session = null;
        _rgb = null;
        _brightness.Clear();
        Visible = false;
        _view.EditMode = false;
        PendingFill?.QueueFree();
        PendingFill = null;
        string? show = Godot.FileAccess.FileExists(_path) ? _path : _returnPath;
        if (show is not null) _view.LoadMap(show);
    }

    private void ReadImage(Texture2D? texture)
    {
        _rgb = null;
        if (texture?.GetImage() is not { } image || image.IsEmpty()) return;
        if (image.IsCompressed()) image.Decompress();
        image.Convert(Image.Format.Rgb8);
        _imageWidth = image.GetWidth();
        _imageHeight = image.GetHeight();
        _rgb = image.GetData();
    }

    private void SampleBrightness()
    {
        _brightness = _rgb is null || _session is null
            ? new Dictionary<HexCoord, double>()
            : BrightnessSampler.Sample(_rgb, _imageWidth, _imageHeight, _session.Map.Layout);
    }

    // ---- Editing ------------------------------------------------------------------------------

    public void SetActive(CellState state)
    {
        _active = state;
        for (int i = 0; i < 3; i++) _stateButtons[i].SetPressedNoSignal(i == (int)state);
    }

    public void SetBrush(int radius)
    {
        _brushRadius = Math.Clamp(radius, 0, MapEditSession.LargeBrushRadius);
        for (int i = 0; i < 2; i++) _brushButtons[i].SetPressedNoSignal(i == _brushRadius);
        _view.BrushRadius = _brushRadius;
    }

    /// <summary>Asks before filling the whole map with one state.</summary>
    public void AskFill(CellState state)
    {
        if (_session is null || PendingFill is not null) return;
        string what = StateNames[(int)state].ToLowerInvariant();
        var dialog = new ConfirmationDialog
        {
            Title = "Fill map",
            DialogText = $"Make every cell on the map {what}?\n\nThis replaces all painted cells, challenging ground included. " +
                         "Undo (Ctrl+Z) takes it back.",
            OkButtonText = $"Fill {what}",
        };
        dialog.Confirmed += () => { Fill(state); Dismiss(dialog); };
        dialog.Canceled += () => Dismiss(dialog);
        PendingFill = dialog;
        AddChild(dialog);
        dialog.PopupCentered();
    }

    private void Dismiss(ConfirmationDialog dialog)
    {
        if (PendingFill == dialog) PendingFill = null;
        dialog.QueueFree();
    }

    /// <summary>Fills the whole map with one state (no question asked; see <see cref="AskFill"/>).</summary>
    public void Fill(CellState state)
    {
        if (_session is null) return;
        int changed = _session.Fill(state);
        _message.Text = changed == 0
            ? $"Every cell was already {StateNames[(int)state].ToLowerInvariant()}."
            : $"Filled: {changed} cells changed to {StateNames[(int)state].ToLowerInvariant()}.";
        Refresh();
    }

    private void ShowInfo()
    {
        if (_session is null) return;
        _showingInfo = true;
        _name.Text = _session.Map.Name;
        _lore.Text = _session.Map.Lore;
        _showingInfo = false;
        var mechanics = _session.Map.Mechanics;
        _mechanics.Text = mechanics.Count == 0
            ? "None yet. Rules that apply to the whole map (darkness, low gravity...) will be set here later."
            : string.Join("\n", mechanics.Select(m => m.Note is null ? m.Id : $"{m.Id}: {m.Note}")) + "\n(Editing these comes later.)";
    }

    private void OnInfoChanged()
    {
        if (_session is null || _showingInfo) return;
        if (_session.SetInfo(_name.Text, _lore.Text)) Refresh();
    }

    private void ShowGridValues()
    {
        if (_session is null) return;
        var layout = _session.Map.Layout;
        _size.Value = layout.Size;
        // One hex across and three half-rows down cover every distinct position of the grid.
        _offsetX.SetRange(0, Math.Round(layout.HexWidth, 1));
        _offsetY.SetRange(0, Math.Round(layout.RowSpacing * 2, 1));
        _offsetX.Value = layout.Origin.X;
        _offsetY.Value = layout.Origin.Y;
        SampleBrightness();
    }

    private void OnGridChanged()
    {
        if (_session is null) return;
        _session.SetGrid(_size.Value, new PixelPoint(_offsetX.Value, _offsetY.Value));
        var layout = _session.Map.Layout;
        _offsetX.SetRange(0, Math.Round(layout.HexWidth, 1));
        _offsetY.SetRange(0, Math.Round(layout.RowSpacing * 2, 1));
        SampleBrightness();
        // With auto-read on, the new cells are read again as part of the same step.
        if (_threshold.Value > 0) _session.ApplyAutoRead(_brightness, _threshold.Value / 100, newStep: false);
        Refresh();
    }

    private void OnThresholdChanged()
    {
        if (_session is null) return;
        if (_threshold.Value > 0)
        {
            if (_brightness.Count == 0) SampleBrightness();
            _session.ApplyAutoRead(_brightness, _threshold.Value / 100);
        }
        Refresh();
    }

    public void Undo()
    {
        if (_session?.Undo() != true) return;
        _message.Text = "";
        ShowGridValues();
        Refresh();
    }

    /// <summary>
    /// Writes the map file, bringing its image along if it isn't next to the file yet. A built-in map is
    /// saved as a copy in the player's maps folder. Returns an error, or null.
    /// </summary>
    public string? Save()
    {
        if (_session is null) return null;
        try
        {
            string target = MapLibrary.SaveTarget(_path);
            MapLibrary.Write(target, _session.Map, _imageSource);
            bool copied = target != _path;
            _path = target;
            if (_session.Map.Image is { } image) _imageSource = MapLibrary.FolderOf(target) + image;
            _session.MarkSaved();
            _message.Text = copied
                ? $"Saved to your maps folder as {MapLibrary.SlugOf(target)}. The built-in map is unchanged."
                : $"Saved {MapLibrary.SlugOf(target)}.";
            Refresh();
            return null;
        }
        catch (MapException e)
        {
            _message.Text = $"Save failed: {e.Message}";
            return _message.Text;
        }
    }

    private void Refresh()
    {
        if (_session is null) return;
        HashSet<HexCoord>? borderline = null;
        if (_threshold.Value > 0)
        {
            borderline = _session.Borderline(_brightness, _threshold.Value / 100);
            _borderlineLabel.Text = $"{borderline.Count} borderline cells (outlined in yellow): paint them by hand to decide.";
        }
        else
        {
            _borderlineLabel.Text = "Auto-read is off. Raise the threshold to mark dark cells impassable.";
        }
        _view.ShowWorkingMap(_session.Map, borderline);
        _title.Text = $"Editing: {_session.Map.Name}{(_session.Dirty ? "  (unsaved)" : "")}";
        _undoButton.Text = $"Undo ({_session.UndoCount})";
        _undoButton.Disabled = _session.UndoCount == 0;
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (_session is null || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.Key1 or Key.Kp1 when !key.CtrlPressed: SetActive(CellState.Clear); break;
            case Key.Key2 or Key.Kp2 when !key.CtrlPressed: SetActive(CellState.Challenging); break;
            case Key.Key3 or Key.Kp3 when !key.CtrlPressed: SetActive(CellState.Impassable); break;
            case Key.B when !key.CtrlPressed: SetBrush(_brushRadius == 0 ? MapEditSession.LargeBrushRadius : 0); break;
            case Key.Z when key.CtrlPressed: Undo(); break;
            case Key.S when key.CtrlPressed: Save(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }
}

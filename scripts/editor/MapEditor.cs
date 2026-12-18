using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Domain.Map;
using DomainLib.Map;
using Godot;

namespace DomainLib.Editor;

/// <summary>
/// The map editor panel. While open, the map view is in edit mode: a left drag paints the active state,
/// Ctrl + left drag erases back to clear, number keys 1/2/3 pick the state, Ctrl+Z undoes, Ctrl+S saves.
/// Navigation is unchanged (right drag, Shift + mouse, WASD, wheel, pinch).
/// <para>
/// The panel also fits the grid to the image (hex size and offset) and auto-reads dark cells as
/// impassable from a brightness threshold, outlining borderline cells for a person to decide.
/// Every slider has a number box next to it that can be typed into.
/// </para>
/// </summary>
public partial class MapEditor : PanelContainer
{
    public const string MapsFolder = "res://data/maps/";
    private static readonly string[] StateNames = ["Clear", "Challenging", "Impassable"];

    private MapView _view = null!;
    private MapEditSession? _session;
    private string _path = "";              // res:// path of the map file being edited
    private string? _returnPath;            // map to go back to if a new, never-saved map is closed
    private string? _pendingImageSource;    // new map: image to copy into the maps folder on first save
    private byte[]? _rgb;
    private int _imageWidth, _imageHeight;
    private Dictionary<HexCoord, double> _brightness = new();
    private CellState _active = CellState.Impassable;
    private CellState _strokeState;

    private Label _title = null!;
    private Label _message = null!;
    private readonly Button[] _stateButtons = new Button[3];
    private SliderField _size = null!, _offsetX = null!, _offsetY = null!, _threshold = null!;
    private Label _borderlineLabel = null!;
    private Button _undoButton = null!;
    private SpinBox _undoDepth = null!;

    /// <summary>The Done button was pressed; the owner checks for unsaved changes, then calls <see cref="Close"/>.</summary>
    public event Action? DoneRequested;

    public bool IsOpen => _session is not null;
    public bool HasUnsavedChanges => _session?.Dirty == true;
    public MapEditSession? Session => _session;
    public CellState ActiveState => _active;
    public string Path => _path;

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
            if (_session?.Paint(cell, _strokeState) == true) Refresh();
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

        box.AddChild(Section("Paint"));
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
        box.AddChild(states);
        box.AddChild(Hint("Left-drag paints. Ctrl + left-drag erases to clear. Right-drag, Shift + mouse or WASD pans."));

        box.AddChild(Section("Grid"));
        _size = new SliderField("Hex size", 8, 200, 0.1, 48, "Corner-to-centre radius of a hex, in image pixels");
        _offsetX = new SliderField("Offset X", 0, 100, 0.1, 0, "Image x of the centre of cell 0,0");
        _offsetY = new SliderField("Offset Y", 0, 100, 0.1, 0, "Image y of the centre of cell 0,0");
        foreach (var field in new[] { _size, _offsetX, _offsetY })
        {
            field.ValueChanged += _ => OnGridChanged();
            box.AddChild(field);
        }

        box.AddChild(Section("Auto-read"));
        _threshold = new SliderField("Threshold %", 0, 100, 1, 0,
            "Cells darker than this become impassable; 0 is off. Hand-painted and challenging cells are kept.");
        _threshold.ValueChanged += _ => OnThresholdChanged();
        box.AddChild(_threshold);
        _borderlineLabel = Hint("");
        box.AddChild(_borderlineLabel);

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

    /// <summary>Opens the map file at a res:// path. Returns an error message, or null.</summary>
    public string? OpenExisting(string path)
    {
        try
        {
            string json = Godot.FileAccess.GetFileAsString(path);
            if (Godot.FileAccess.GetOpenError() != Error.Ok) return $"Can't read {path}.";
            var map = BattleMap.Load(json);
            var texture = map.Image is { } image ? MapView.LoadImage(path[..(path.LastIndexOf('/') + 1)] + image) : null;
            Begin(path, map, texture, pendingImage: null, dirty: false);
            return null;
        }
        catch (MapException e)
        {
            return e.Message;
        }
    }

    /// <summary>
    /// Starts a new map from an image anywhere on disk. The image is copied into the maps folder when the
    /// map is first saved. Returns an error message, or null.
    /// </summary>
    public string? OpenNew(string name, string imageFile)
    {
        name = name.Trim();
        string slug = Slug(name);
        if (slug.Length == 0) return "Give the map a name with at least one letter or digit.";
        string extension = System.IO.Path.GetExtension(imageFile).ToLowerInvariant();
        string path = MapsFolder + slug + ".map.json";
        string imageName = slug + extension;
        if (Godot.FileAccess.FileExists(path)) return $"A map file named {slug}.map.json already exists.";
        if (Godot.FileAccess.FileExists(MapsFolder + imageName)) return $"An image named {imageName} is already in the maps folder.";

        var image = Image.LoadFromFile(imageFile);
        if (image is null || image.IsEmpty()) return $"Can't load the image {imageFile}.";
        int w = image.GetWidth(), h = image.GetHeight();
        // Start with about 20 columns across; the Grid sliders fit it properly.
        double size = Math.Clamp(w / (20 * Math.Sqrt(3)), 8, 200);
        var layout = HexLayout.CoverImage(size, new PixelPoint(Math.Sqrt(3) * size / 2, size), w, h);
        var map = new BattleMap(name, layout, CellState.Clear, imageName, w, h);
        Begin(path, map, ImageTexture.CreateFromImage(image), pendingImage: imageFile, dirty: true);
        return null;
    }

    public static string Slug(string name) =>
        Regex.Replace(name.Trim().ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_');

    private void Begin(string path, BattleMap map, Texture2D? texture, string? pendingImage, bool dirty)
    {
        _returnPath = _view.CurrentPath;
        _path = path;
        _pendingImageSource = pendingImage;
        _session = new MapEditSession(map, (int)_undoDepth.Value, dirty);
        ReadImage(texture);
        _threshold.Value = 0;
        ShowGridValues();
        _view.EditMode = true;
        _view.ShowWorkingMap(_session.Map, null, texture);
        _message.Text = "";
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
        ShowGridValues();
        Refresh();
    }

    /// <summary>Writes the map file (and, for a new map, copies its image in). Returns an error, or null.</summary>
    public string? Save()
    {
        if (_session is null) return null;
        try
        {
            string folder = ProjectSettings.GlobalizePath(MapsFolder);
            System.IO.Directory.CreateDirectory(folder);
            if (_pendingImageSource is not null)
            {
                string target = ProjectSettings.GlobalizePath(MapsFolder + _session.Map.Image);
                System.IO.File.Copy(_pendingImageSource, target, overwrite: false);
                _pendingImageSource = null;
            }
            System.IO.File.WriteAllText(ProjectSettings.GlobalizePath(_path), _session.Map.ToJson());
            _session.MarkSaved();
            _message.Text = $"Saved {_path.Replace(MapsFolder, "")}.";
            Refresh();
            return null;
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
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
            case Key.Z when key.CtrlPressed: Undo(); break;
            case Key.S when key.CtrlPressed: Save(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }
}

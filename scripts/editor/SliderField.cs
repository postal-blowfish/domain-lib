using System;
using Godot;

namespace DomainLib.Editor;

/// <summary>
/// A labelled slider with its value shown in a number box you can type into. The two stay in step; typed
/// values outside the slider's range are clamped to it.
/// </summary>
public partial class SliderField : HBoxContainer
{
    private readonly HSlider _slider = new();
    private readonly SpinBox _box = new();
    private bool _syncing;

    /// <summary>Raised for every change, from either the slider or the box.</summary>
    public event Action<double>? ValueChanged;

    public SliderField(string label, double min, double max, double step, double value, string? tooltip = null)
    {
        var name = new Label { Text = label, CustomMinimumSize = new Vector2(92, 0), TooltipText = tooltip ?? "" };
        _slider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _slider.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _slider.CustomMinimumSize = new Vector2(140, 0);
        _slider.FocusMode = FocusModeEnum.None;
        _box.CustomMinimumSize = new Vector2(92, 0);
        _box.SelectAllOnFocus = true;
        foreach (var range in new Godot.Range[] { _slider, _box })
        {
            range.MinValue = min;
            range.MaxValue = max;
            range.Step = step;
            range.Value = value;
        }
        if (tooltip is not null) _slider.TooltipText = _box.TooltipText = tooltip;
        AddChild(name);
        AddChild(_slider);
        AddChild(_box);
        _slider.ValueChanged += v => Sync(_box, v);
        _box.ValueChanged += v => Sync(_slider, v);
    }

    // Godot needs a parameterless constructor for scripts.
    public SliderField() : this("", 0, 1, 0.01, 0) { }

    public double Value
    {
        get => _slider.Value;
        set { _syncing = true; _slider.Value = value; _box.Value = value; _syncing = false; }
    }

    /// <summary>Changes the range (e.g. offsets depend on the hex size) without raising ValueChanged.</summary>
    public void SetRange(double min, double max)
    {
        _syncing = true;
        _slider.MinValue = _box.MinValue = min;
        _slider.MaxValue = _box.MaxValue = max;
        _syncing = false;
    }

    /// <summary>The number box, for tests and focus handling.</summary>
    public SpinBox Box => _box;
    public HSlider Slider => _slider;

    private void Sync(Godot.Range other, double v)
    {
        if (_syncing) return;
        _syncing = true;
        other.Value = v;
        _syncing = false;
        ValueChanged?.Invoke(v);
    }
}

using System.Collections.Generic;
using Godot;

namespace DomainLib.Map;

/// <summary>
/// A small readout that follows the mouse over the map: a coloured heading and a few lines of detail.
/// It ignores the mouse itself, so it never gets in the way of clicks.
/// </summary>
public partial class CursorTip : PanelContainer
{
    private static readonly Vector2 Offset = new(20, 22);
    private static readonly Color DetailColor = new(0.86f, 0.88f, 0.92f);

    private VBoxContainer _lines = null!;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        ZIndex = 10;
        AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.07f, 0.08f, 0.1f, 0.86f),
            BorderColor = new Color(1, 1, 1, 0.12f),
            BorderWidthBottom = 1, BorderWidthTop = 1, BorderWidthLeft = 1, BorderWidthRight = 1,
            CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4, CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4,
            ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 5, ContentMarginBottom = 5,
        });
        _lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _lines.AddThemeConstantOverride("separation", 1);
        AddChild(_lines);
    }

    /// <summary>Shows the readout: a heading in the given colour, then plain detail lines.</summary>
    public void ShowText(string heading, Color headingColor, IEnumerable<string> details)
    {
        foreach (var child in _lines.GetChildren()) { _lines.RemoveChild(child); child.QueueFree(); }
        var head = new Label { Text = heading, MouseFilter = MouseFilterEnum.Ignore };
        head.AddThemeColorOverride("font_color", headingColor);
        head.AddThemeFontSizeOverride("font_size", 15);
        _lines.AddChild(head);
        foreach (var line in details)
        {
            var l = new Label { Text = line, MouseFilter = MouseFilterEnum.Ignore };
            l.AddThemeColorOverride("font_color", DetailColor);
            l.AddThemeFontSizeOverride("font_size", 13);
            _lines.AddChild(l);
        }
        ResetSize();
        Visible = true;
        Follow();
    }

    public void HideTip() => Visible = false;

    public IEnumerable<string> Lines()
    {
        foreach (var child in _lines.GetChildren())
            if (child is Label l && !l.IsQueuedForDeletion()) yield return l.Text;
    }

    public override void _Process(double delta)
    {
        if (Visible) Follow();
    }

    private void Follow()
    {
        if (GetParent() is not Control area) return;
        var at = area.GetLocalMousePosition() + Offset;
        var size = GetCombinedMinimumSize();
        // Flip to the other side of the cursor near the right and bottom edges.
        if (at.X + size.X > area.Size.X) at.X -= size.X + Offset.X * 2;
        if (at.Y + size.Y > area.Size.Y) at.Y -= size.Y + Offset.Y * 2;
        Position = at.Max(Vector2.Zero);
    }
}

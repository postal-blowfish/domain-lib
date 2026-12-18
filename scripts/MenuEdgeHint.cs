using Godot;

namespace DomainLib;

/// <summary>
/// The thin strip along the bottom edge while the menu bar is hidden. It draws a faint line across the edge
/// and a small tab with an up-chevron in the middle, so you can tell the bar is tucked away there. It
/// brightens while the cursor is on it, and a tap or click on it brings the bar in (handled by the owner).
/// </summary>
public partial class MenuEdgeHint : Control
{
    private static readonly Color LineColor = new(0.85f, 0.85f, 0.9f, 0.22f);
    private static readonly Color TabColor = new(0.12f, 0.13f, 0.16f, 0.75f);
    private static readonly Color MarkColor = new(0.85f, 0.85f, 0.9f, 0.6f);
    private const float TabWidth = 56f;
    private const float TabHeight = 10f;

    private bool _hover;

    public override void _Ready()
    {
        MouseEntered += () => { _hover = true; QueueRedraw(); };
        MouseExited += () => { _hover = false; QueueRedraw(); };
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        float boost = _hover ? 1.8f : 1f;
        var size = Size;
        DrawRect(new Rect2(0, size.Y - 2, size.X, 2), LineColor with { A = LineColor.A * boost });

        var tab = new Rect2((size.X - TabWidth) / 2, size.Y - TabHeight, TabWidth, TabHeight);
        var box = new StyleBoxFlat { BgColor = TabColor, CornerRadiusTopLeft = 5, CornerRadiusTopRight = 5 };
        DrawStyleBox(box, tab);

        var c = tab.GetCenter() + new Vector2(0, 1);
        var mark = MarkColor with { A = Mathf.Min(1f, MarkColor.A * boost) };
        DrawPolyline([c + new Vector2(-6, 2), c + new Vector2(0, -2), c + new Vector2(6, 2)], mark, 1.5f, true);
    }
}

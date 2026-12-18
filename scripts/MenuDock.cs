using System.Linq;
using Godot;

namespace DomainLib;

/// <summary>
/// A menu bar docked to the bottom of the screen that can hide off the edge. With auto-hide on, holding the
/// cursor at the bottom edge for <see cref="RevealDelay"/> seconds rolls it in, and it rolls out again once the
/// cursor has been away from it (and no menu is open) for <see cref="HideDelay"/>. On a touch screen, a tap on
/// the thin edge strip (<see cref="Reveal"/>) brings it in, since a touch can't hover.
/// </summary>
public partial class MenuDock : PanelContainer
{
    [Export] public float RevealDelay = 0.25f;
    [Export] public float HideDelay = 0.6f;
    [Export] public float SlideTime = 0.15f;
    /// <summary>How close to the bottom edge, in pixels, the cursor must be to count as "at the edge".</summary>
    [Export] public float EdgeSize = 10f;   // matches the edge hint strip in main.tscn

    private bool _autoHide = true;
    private bool _wantShown;
    private float _edgeTimer;
    private float _awayTimer;

    /// <summary>0 = hidden below the screen, 1 = fully in view.</summary>
    public float Shown { get; private set; }

    /// <summary>Height of the part currently on screen, for anything that sits just above the bar.</summary>
    public float VisibleHeight => GetCombinedMinimumSize().Y * Shown;

    public bool AutoHide
    {
        get => _autoHide;
        set { _autoHide = value; if (!value) Reveal(); }
    }

    public void Reveal()
    {
        _wantShown = true;
        _awayTimer = 0;
    }

    public override void _Ready()
    {
        Shown = _autoHide ? 0 : 1;
        _wantShown = !_autoHide;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var screen = GetViewportRect().Size;
        var mouse = GetViewport().GetMousePosition();
        float height = GetCombinedMinimumSize().Y;

        if (!_autoHide)
        {
            _wantShown = true;
        }
        else
        {
            bool inWindow = mouse.X >= 0 && mouse.X <= screen.X && mouse.Y <= screen.Y;
            bool atEdge = inWindow && mouse.Y >= screen.Y - EdgeSize;
            bool overBar = inWindow && Shown > 0 && mouse.Y >= screen.Y - height * Shown;
            if (!_wantShown)
            {
                _edgeTimer = atEdge ? _edgeTimer + dt : 0;
                if (_edgeTimer >= RevealDelay) Reveal();
            }
            else if (atEdge || overBar || MenuOpen())
            {
                _awayTimer = 0;
            }
            else
            {
                _awayTimer += dt;
                if (_awayTimer >= HideDelay) { _wantShown = false; _edgeTimer = 0; }
            }
        }

        Shown = Mathf.MoveToward(Shown, _wantShown ? 1 : 0, dt / SlideTime);
        Visible = Shown > 0;
        Size = new Vector2(screen.X, height);
        Position = new Vector2(0, screen.Y - height * Shown);
    }

    private bool MenuOpen() =>
        FindChildren("*", nameof(PopupMenu), true, false).Cast<PopupMenu>().Any(p => p.Visible);
}

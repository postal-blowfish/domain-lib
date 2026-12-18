using Godot;

namespace DomainLib;

/// <summary>
/// The main screen: the map fills the window and the dice log floats over its lower-right corner.
/// Minimizing the log hides the panel and shows a dice icon in its place; clicking the icon brings it back.
/// The log keeps its history either way, because the panel is only hidden, never freed.
/// </summary>
public partial class MainScreen : Control
{
    private LogWindow _log = null!;
    private Button _icon = null!;

    public override void _Ready()
    {
        _log = GetNode<LogWindow>("LogWindow");
        _icon = GetNode<Button>("LogIcon");
        _log.MinimizeRequested += Minimize;
        _icon.Pressed += Restore;
        _icon.Visible = !_log.Visible;
    }

    public bool LogOpen => _log.Visible;

    public void Minimize()
    {
        _log.Visible = false;
        _icon.Visible = true;
    }

    public void Restore()
    {
        _icon.Visible = false;
        _log.Visible = true;
        _log.FocusInput();
    }
}

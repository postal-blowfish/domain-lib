using System;
using System.Collections.Generic;
using System.Linq;
using Domain.Map;
using DomainLib.Map;
using Godot;

namespace DomainLib.Play;

/// <summary>
/// Selecting and moving tokens in play, with the action bar for the selected token.
/// <list type="bullet">
/// <item>Click a token to select it: it glows, gets light corner brackets, and the action bar appears with
/// Move active (the default action).</item>
/// <item>With Move active the reachable cells are shaded: blue within the token's movement, violet with
/// double movement. Hovering one shows the path and its cost; clicking it walks the token there.</item>
/// <item>Click empty ground out of reach, or press Esc, to deselect.</item>
/// <item>New Round resets everyone's movement (there is no turn tracker yet).</item>
/// </list>
/// Skills, Powers and the hot bar are placeholders for now.
/// </summary>
public partial class TokenPlay : PanelContainer
{
    private MapView _view = null!;
    private Action<string>? _log;
    private string? _selected;
    private Reach? _reach;
    private IReadOnlyDictionary<HexCoord, ReachCell>? _allPaths;
    private bool _moving;
    private bool _moveMode = true;
    private ShaderMaterial _glow = null!;

    private Label _name = null!;
    private Label _moveInfo = null!;
    private Button _moveButton = null!;

    public string? Selected => _selected;
    public Reach? CurrentReach => _reach;
    public bool Animating => _moving;

    public void Init(MapView view, Action<string>? log)
    {
        _view = view;
        _log = log;
        _glow = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/token_selected.gdshader") };
        _view.CellClicked += OnCellClicked;
        _view.CellHovered += OnCellHovered;
        _view.MapShown += () => Select(null);
        Build();
        Visible = false;
    }

    private void Build()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        AddChild(row);

        var who = new VBoxContainer { CustomMinimumSize = new Vector2(150, 0) };
        _name = new Label();
        _name.AddThemeFontSizeOverride("font_size", 17);
        _moveInfo = new Label();
        _moveInfo.AddThemeFontSizeOverride("font_size", 13);
        _moveInfo.AddThemeColorOverride("font_color", new Color(0.75f, 0.78f, 0.85f));
        who.AddChild(_name);
        who.AddChild(_moveInfo);
        row.AddChild(who);
        row.AddChild(new VSeparator());

        // Action categories. Only Move works for now.
        _moveButton = ActionButton("Move", "Show where this token can go; click a shaded cell to move there.\nClear ground costs 1 per cell, challenging ground 1.5 (2, then 1, alternating), impassable blocks.", enabled: true);
        _moveButton.ToggleMode = true;
        _moveButton.ButtonPressed = true;
        _moveButton.Toggled += on => { _moveMode = on; ShowReach(); };
        row.AddChild(_moveButton);
        row.AddChild(ActionButton("Skills", "Not built yet.", enabled: false));
        row.AddChild(ActionButton("Powers", "Not built yet.", enabled: false));
        row.AddChild(new VSeparator());

        // Hot bar for presets (skills and powers), next to the categories: placeholder slots.
        for (int i = 1; i <= 4; i++)
        {
            var slot = ActionButton("", $"Hot bar slot {i}: not built yet.", enabled: false);
            slot.CustomMinimumSize = new Vector2(40, 40);
            row.AddChild(slot);
        }
        row.AddChild(new VSeparator());

        var round = ActionButton("New Round", "Reset every token's movement for a new round", enabled: true);
        round.Pressed += NewRound;
        row.AddChild(round);
    }

    private static Button ActionButton(string text, string tooltip, bool enabled) => new()
    {
        Text = text,
        TooltipText = tooltip,
        Disabled = !enabled,
        FocusMode = FocusModeEnum.None,
        CustomMinimumSize = new Vector2(0, 40),
    };

    // ---- Selection ----------------------------------------------------------------------------

    public void Select(string? tokenId)
    {
        if (_selected is not null && _view.TokenSprite(_selected) is { } old) old.Material = null;
        _selected = tokenId;
        _reach = null;
        if (tokenId is not null && _view.TokenSprite(tokenId) is { } sprite)
        {
            sprite.Material = _glow;
            // Draw the selected token above its neighbours.
            sprite.GetParent().MoveChild(sprite, -1);
        }
        _moveMode = true;
        _moveButton.SetPressedNoSignal(true);
        Visible = tokenId is not null;
        ShowReach();
    }

    private void ShowReach()
    {
        var map = _view.Map;
        _reach = _selected is not null && map is not null && _moveMode ? _view.Movement.ReachOf(map, _selected) : null;
        _allPaths = _reach is not null ? _view.Movement.PathsFrom(map!, _selected!) : null;
        _view.ReachOverlay.Show(map, _reach);
        _view.SelectionOverlay.ShowSelection(map, _selected is not null ? map?.CellOf(_selected) : null);
        _view.SelectionOverlay.ShowPath(null, null, null);
        if (_selected is null || map is null) return;
        var moves = _view.Movement;
        _name.Text = Pretty(_selected);
        int speed = moves.Speed(_selected), spent = moves.Spent(_selected);
        _moveInfo.Text = $"Movement {Math.Max(0, speed - spent)} of {speed} left, double {Math.Max(0, 2 * speed - spent)}";
    }

    private static string Pretty(string id) =>
        string.Join(' ', id.Split('_', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => char.ToUpperInvariant(w[0]) + w[1..]));

    // ---- Clicks and hover ---------------------------------------------------------------------

    private void OnCellClicked(HexCoord? cell)
    {
        var map = _view.Map;
        if (_moving || map is null) return;
        if (cell is { } c && map.InhabitantsOf(c) is { Count: > 0 } here)
        {
            Select(here[^1]);
            return;
        }
        if (cell is { } target && _selected is not null && _reach is not null && _reach.Cells.ContainsKey(target))
        {
            MoveTo(target);
            return;
        }
        Select(null);
    }

    private void MoveTo(HexCoord target)
    {
        var map = _view.Map!;
        string id = _selected!;
        var step = _view.Movement.Move(map, id, target);
        bool dash = _reach!.InDash(target);
        _moving = true;
        _reach = null;
        _view.ReachOverlay.Show(null, null);
        _view.SelectionOverlay.ShowPath(null, null, null);
        _view.SelectionOverlay.ShowSelection(null, null);
        _view.AnimateMove(id, step.Path, () =>
        {
            _moving = false;
            if (_selected == id) ShowReach();
        });
        int left = Math.Max(0, _view.Movement.Speed(id) - _view.Movement.Spent(id));
        _log?.Invoke($"{Pretty(id)} moves to {target} (cost {step.Cost}{(dash ? ", using double movement" : "")}; {left} movement left).");
    }

    private void OnCellHovered(HexCoord? cell)
    {
        var map = _view.Map;
        if (_moving || map is null || _selected is null || _reach is null) return;
        // Guideline: green within movement, yellow within double movement, red anywhere else.
        if (cell is not { } c || c == _reach.From)
        {
            _view.SelectionOverlay.ShowPath(null, null, null);
        }
        else if (_reach.Cells.TryGetValue(c, out var r))
        {
            bool inMove = _reach.InMove(c);
            _view.SelectionOverlay.ShowPath(map, _reach.From, r.Path, inMove ? SelectionLayer.InMoveColor : SelectionLayer.InDashColor);
            _view.SetStatus($"{map.Describe(c)}  |  move cost {r.Cost} ({(inMove ? "within movement" : "double movement")})");
        }
        else if (_allPaths?.TryGetValue(c, out var far) == true)
        {
            // Out of reach this turn: show the way it would take, in red.
            _view.SelectionOverlay.ShowPath(map, _reach.From, far.Path, SelectionLayer.OutOfReachColor);
            _view.SetStatus($"{map.Describe(c)}  |  out of reach: costs {far.Cost}, {_reach.DashBudget} left with double movement");
        }
        else
        {
            // No way there at all (impassable, occupied or walled off): a straight red line.
            _view.SelectionOverlay.ShowPath(map, _reach.From, [c], SelectionLayer.OutOfReachColor);
            _view.SetStatus($"{map.Describe(c)}  |  can't get there");
        }
    }

    public void NewRound()
    {
        _view.Movement.NewRound();
        _log?.Invoke("New round: everyone's movement is reset.");
        ShowReach();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (_selected is not null && e is InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            Select(null);
            GetViewport().SetInputAsHandled();
        }
    }
}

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
/// <item>Click empty ground out of reach, right-click anywhere on the map, or press Esc, to deselect.</item>
/// <item>New Round resets everyone's movement (there is no turn tracker yet).</item>
/// </list>
/// Skills, Powers and the hot bar are placeholders for now. All game state is the view's
/// <see cref="Encounter"/>: this panel only reads it and sends it actions as <see cref="LocalSeat.Identity"/>.
/// </summary>
public partial class TokenPlay : PanelContainer
{
    private MapView _view = null!;
    private Action<string>? _log;
    private string? _selected;
    private Reach? _reach;
    private IReadOnlyDictionary<HexCoord, ReachCell>? _allPaths;
    private HexCoord? _hovered;
    private bool _moving;
    private bool _moveMode = true;
    private ShaderMaterial _glow = null!;

    private Label _name = null!;
    private HBoxContainer _moveInfo = null!;
    private static readonly Color InfoColor = new(0.75f, 0.78f, 0.85f);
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
        _view.RightClicked += () => { if (_selected is not null && !_moving) Select(null); };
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
        _moveInfo = new HBoxContainer { TooltipText = "Movement left of the token's movement, and double movement left" };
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
        var game = _view.Encounter;
        bool canMove = _selected is not null && game is not null && map == game.Map && _moveMode;
        _reach = canMove ? game!.ReachOf(_selected!) : null;
        _allPaths = _reach is not null ? game!.PathsFrom(_selected!) : null;
        _view.ReachOverlay.Show(map, _reach);
        _view.SelectionOverlay.ShowSelection(map, _selected is not null ? map?.CellOf(_selected) : null);
        RefreshHover();
        if (_selected is null || game is null) return;
        _name.Text = game.NameOf(_selected);
        IconText.Set(_moveInfo, $"{{move}} {game.MovementLeft(_selected)} of {game.Speed(_selected)}   {{double}} {game.DoubleMovementLeft(_selected)}", InfoColor, 13);
    }

    private string NameOf(string id) => _view.Encounter?.NameOf(id) ?? id;

    // ---- Clicks and hover ---------------------------------------------------------------------

    private void OnCellClicked(HexCoord? cell)
    {
        var game = _view.Encounter;
        if (_moving || game is null || _view.Map != game.Map) return;
        var seat = LocalSeat.Identity;
        if (cell is { } c && game.TokensAt(c).Where(t => game.CanSee(seat, t)).ToList() is { Count: > 0 } here)
        {
            Select(here[^1].Id);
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
        var game = _view.Encounter!;
        string id = _selected!;
        bool dash = _reach!.InDash(target);
        var result = game.Apply(new MoveToken(id, target), LocalSeat.Identity);
        if (!result.Applied || result.Step is not { } step)
        {
            _log?.Invoke($"Move turned down: {result.Reason}");
            return;
        }
        _moving = true;
        _reach = null;
        _view.ReachOverlay.Show(null, null);
        _view.SelectionOverlay.ShowPath(null, null, null);
        _view.SelectionOverlay.ShowSelection(null, null);
        _view.Tip.HideTip();
        _view.AnimateMove(id, step.Path, () =>
        {
            _moving = false;
            if (_selected == id) ShowReach();
        });
        int left = game.MovementLeft(id);
        _log?.Invoke($"{game.NameOf(id)} moves to {target} (cost {step.Cost}{(dash ? ", using double movement" : "")}; {left} movement left).");
    }

    private void OnCellHovered(HexCoord? cell)
    {
        _hovered = cell;
        if (_moving) return;
        RefreshHover();
    }

    /// <summary>
    /// The guideline (green within movement, yellow within double movement, red anywhere else) and the
    /// planning readout by the cursor, for the cell under the mouse.
    /// </summary>
    private void RefreshHover()
    {
        var map = _view.Map;
        var tip = _view.Tip;
        if (map is null || _selected is null || _reach is null || _hovered is not { } c)
        {
            _view.SelectionOverlay.ShowPath(null, null, null);
            tip.HideTip();
            return;
        }
        string who = NameOf(_selected);
        int moveLeft = _reach.MoveBudget, dashLeft = _reach.DashBudget;
        string budgets = $"Left: {{move}} {moveLeft} of {_view.Encounter!.Speed(_selected)}   {{double}} {dashLeft}";

        if (c == _reach.From)
        {
            _view.SelectionOverlay.ShowPath(null, null, null);
            tip.ShowText($"{{move}} Planning: {who}", Colors.White, [budgets, "Point at a cell to plan a path."]);
            return;
        }
        if (_reach.Cells.TryGetValue(c, out var r))
        {
            bool inMove = _reach.InMove(c);
            var color = inMove ? SelectionLayer.InMoveColor : SelectionLayer.InDashColor;
            _view.SelectionOverlay.ShowPath(map, _reach.From, r.Path, color);
            _view.SetStatus($"{_view.Describe(c)}  |  move cost {r.Cost} ({(inMove ? "within movement" : "double movement")})");
            var lines = new List<string> { PathLine(map, r, inMove ? "move" : "double"), budgets };
            lines.Add(inMove
                ? $"After: {{move}} {moveLeft - r.Cost} left"
                : $"Uses {{double}}: {r.Cost - moveLeft} past {{move}}, {{double}} {dashLeft - r.Cost} left after");
            lines.Add("Click to move.");
            tip.ShowText(inMove ? $"{{move}} Planning: {who}" : $"{{double}} Planning: {who}", color, lines);
            return;
        }
        if (_allPaths?.TryGetValue(c, out var far) == true)
        {
            // Out of reach this turn: show the way it would take, in red.
            _view.SelectionOverlay.ShowPath(map, _reach.From, far.Path, SelectionLayer.OutOfReachColor);
            _view.SetStatus($"{_view.Describe(c)}  |  out of reach: costs {far.Cost}, {dashLeft} left with double movement");
            tip.ShowText($"{{out}} Planning: {who} (out of reach)", SelectionLayer.OutOfReachColor,
                [PathLine(map, far, "out"), budgets, $"{far.Cost - dashLeft} more than {{double}} allows this turn"]);
            return;
        }
        // No way there at all (impassable, occupied or walled off): a straight red line.
        _view.SelectionOverlay.ShowPath(map, _reach.From, [c], SelectionLayer.OutOfReachColor);
        _view.SetStatus($"{_view.Describe(c)}  |  can't get there");
        string why = map.StateOf(c) == CellState.Impassable ? "Impassable"
            : map.InhabitantsOf(c) is { Count: > 0 } there ? $"Occupied by {string.Join(", ", there.Select(NameOf))}"
            : "No way through";
        tip.ShowText($"{{out}} Planning: {who} (can't get there)", SelectionLayer.OutOfReachColor, [why, budgets]);
    }

    /// <summary>The path's cells and cost; the arrow by the cost is in the band's colour ({move}, {double} or {out}).</summary>
    private static string PathLine(BattleMap map, ReachCell r, string band)
    {
        int challenging = r.Path.Count(p => map.StateOf(p) == CellState.Challenging);
        string cells = r.Path.Count == 1 ? "1 cell" : $"{r.Path.Count} cells";
        string rough = challenging == 0 ? "" : $", {challenging} challenging";
        return $"Path: {cells}{rough}, costs {{{band}}} {r.Cost}";
    }

    public void NewRound()
    {
        if (_view.Encounter is not { } game) return;
        var result = game.Apply(new StartNewRound(), LocalSeat.Identity);
        _log?.Invoke(result.Applied ? "New round: everyone's movement is reset." : $"New round turned down: {result.Reason}");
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

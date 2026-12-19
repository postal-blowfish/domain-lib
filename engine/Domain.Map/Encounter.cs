using System;
using System.Collections.Generic;
using System.Linq;

namespace Domain.Map;

/// <summary>
/// The game state of one map in play: the map, the tokens on it (by permanent id), and how much movement
/// each has spent this turn. The UI reads from it and changes it only through <see cref="Apply"/> with an
/// <see cref="EncounterAction"/>, which is checked first; it never edits the map or the movement directly.
/// </summary>
public sealed class Encounter
{
    private readonly Dictionary<string, Token> _tokens = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Token> _order = new();
    private readonly MovementTracker _moves = new();
    private readonly List<EncounterAction> _history = new();

    public Encounter(BattleMap map) => Map = map;

    public BattleMap Map { get; }

    /// <summary>The tokens in the order they were added.</summary>
    public IReadOnlyList<Token> Tokens => _order;

    /// <summary>Every action applied so far, oldest first.</summary>
    public IReadOnlyList<EncounterAction> History => _history;

    // ---- Setup --------------------------------------------------------------------------------

    /// <summary>
    /// Puts a token on the map at the start (setting up, not a move in play). Scenarios will do this later;
    /// for now the demo setup does.
    /// </summary>
    public void AddToken(Token token, HexCoord cell)
    {
        if (string.IsNullOrWhiteSpace(token.Id)) throw new MapException("A token needs an id.");
        if (_tokens.ContainsKey(token.Id)) throw new MapException($"There is already a token with id '{token.Id}'.");
        _moves.Register(token.Id, token.Speed);
        Map.Place(token.Id, cell);
        _tokens[token.Id] = token;
        _order.Add(token);
    }

    // ---- Reading ------------------------------------------------------------------------------

    public Token? Token(string id) => _tokens.GetValueOrDefault(id);

    /// <summary>The name to show for a token id (the id itself if no such token).</summary>
    public string NameOf(string id) => Token(id)?.Name ?? id;

    public HexCoord? CellOf(string id) => Map.CellOf(id);

    /// <summary>The tokens standing in a cell, in the order they arrived.</summary>
    public IReadOnlyList<Token> TokensAt(HexCoord cell) =>
        Map.InhabitantsOf(cell).Select(id => _tokens.GetValueOrDefault(id)).OfType<Token>().ToList();

    public int Speed(string id) => _moves.Speed(id);
    public int Spent(string id) => _moves.Spent(id);
    /// <summary>What's left of the token's normal movement this turn.</summary>
    public int MovementLeft(string id) => Math.Max(0, _moves.Speed(id) - _moves.Spent(id));
    /// <summary>What's left of double movement this turn.</summary>
    public int DoubleMovementLeft(string id) => Math.Max(0, 2 * _moves.Speed(id) - _moves.Spent(id));
    public int ChallengingEntered(string id) => _moves.ChallengingEntered(id);

    public Reach ReachOf(string id) => _moves.ReachOf(Map, id);

    /// <summary>The cheapest way to every cell the token could ever walk to, ignoring this turn's budget.</summary>
    public IReadOnlyDictionary<HexCoord, ReachCell> PathsFrom(string id) => _moves.PathsFrom(Map, id);

    /// <summary>One line about a cell, with tokens by name.</summary>
    public string Describe(HexCoord cell) => Map.Describe(cell, NameOf);

    // ---- Who may see and do what --------------------------------------------------------------

    /// <summary>
    /// Whether someone may see a token. Nothing is hidden yet: there are no rules for it, and the app acts
    /// as the GM. The UI still asks, so the rules can go in here later.
    /// </summary>
    public bool CanSee(Identity who, Token token) => true;

    /// <summary>
    /// Whether someone may take an action. For now only the GM acts; rules for players and observers come
    /// later.
    /// </summary>
    public bool CanDo(Identity who, EncounterAction action) => who.Role == Role.GM;

    // ---- Changing the encounter ---------------------------------------------------------------

    /// <summary>Checks an action without applying it: whether it would be applied, and if not, why.</summary>
    public ActionResult Check(EncounterAction action, Identity by)
    {
        if (!CanDo(by, action)) return ActionResult.Refused($"{by.Role} can't do that.");
        switch (action)
        {
            case MoveToken move:
                if (Token(move.TokenId) is not { } token) return ActionResult.Refused($"There is no token '{move.TokenId}'.");
                if (CellOf(token.Id) is null) return ActionResult.Refused($"{token.Name} is not on the map.");
                return ReachOf(token.Id).Cells.TryGetValue(move.To, out var step)
                    ? new ActionResult(true, Step: step)
                    : ActionResult.Refused($"{token.Name} can't reach {move.To} this turn.");
            case StartNewRound:
                return new ActionResult(true);
            default:
                return ActionResult.Refused($"Unknown action {action.GetType().Name}.");
        }
    }

    /// <summary>Checks an action and, if allowed, applies it and adds it to <see cref="History"/>.</summary>
    public ActionResult Apply(EncounterAction action, Identity by)
    {
        var check = Check(action, by);
        if (!check.Applied) return check;
        switch (action)
        {
            case MoveToken move:
                check = new ActionResult(true, Step: _moves.Move(Map, move.TokenId, move.To));
                break;
            case StartNewRound:
                _moves.NewRound();
                break;
        }
        _history.Add(action);
        return check;
    }
}

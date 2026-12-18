using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Domain.Map;

/// <summary>
/// One map in play: the grid, the ground in each cell, which tokens stand where, and the area effects
/// covering cells. Three tables:
/// <list type="bullet">
/// <item>cell states, fixed by the map file;</item>
/// <item>inhabitants: token id to cell, and cell to the tokens in it;</item>
/// <item>conditions: area effects by id, and cell to the ids of the effects covering it (provisional).</item>
/// </list>
/// </summary>
public sealed class BattleMap
{
    private readonly CellState[,] _states;
    private readonly Dictionary<string, HexCoord> _tokenCells = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<HexCoord, List<string>> _cellTokens = new();
    private readonly Dictionary<string, AreaEffect> _effects = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<HexCoord, List<string>> _cellEffects = new();

    public BattleMap(string name, HexLayout layout, CellState defaultState = CellState.Clear,
        string? image = null, int imageWidth = 0, int imageHeight = 0, double feetPerCell = 5)
    {
        Name = name;
        Layout = layout;
        Image = image;
        ImageWidth = imageWidth;
        ImageHeight = imageHeight;
        FeetPerCell = feetPerCell;
        _states = new CellState[layout.Columns, layout.Rows];
        for (int c = 0; c < layout.Columns; c++)
            for (int r = 0; r < layout.Rows; r++)
                _states[c, r] = defaultState;
    }

    public string Name { get; }
    public HexLayout Layout { get; }
    /// <summary>Background image file name, relative to the map file.</summary>
    public string? Image { get; }
    public int ImageWidth { get; }
    public int ImageHeight { get; }
    public double FeetPerCell { get; }

    // ---- Loading ------------------------------------------------------------------------------

    public static BattleMap Load(string json)
    {
        MapFile? file;
        try
        {
            file = JsonSerializer.Deserialize<MapFile>(json, MapFile.JsonOptions);
        }
        catch (JsonException e)
        {
            throw new MapException($"Map file is not valid JSON: {e.Message}");
        }
        if (file is null) throw new MapException("Map file is empty.");
        if (file.Format != MapFile.ExpectedFormat)
            throw new MapException($"Map format is '{file.Format}', expected '{MapFile.ExpectedFormat}'.");
        if (file.Version != MapFile.SupportedVersion)
            throw new MapException($"Map version {file.Version} is not supported (expected {MapFile.SupportedVersion}).");

        var g = file.Grid ?? throw new MapException("Map has no grid section.");
        if (g.Orientation != "pointy_top")
            throw new MapException($"Grid orientation '{g.Orientation}' is not supported (only pointy_top).");
        if (g.OffsetLayout != "odd_rows_shifted_right")
            throw new MapException($"Grid layout '{g.OffsetLayout}' is not supported (only odd_rows_shifted_right).");
        if (g.OriginPx is not { Length: 2 }) throw new MapException("Grid origin_px needs two numbers.");
        var layout = new HexLayout(g.HexSizePx, new PixelPoint(g.OriginPx[0], g.OriginPx[1]), g.Columns, g.Rows);

        var declared = (file.States ?? []).Select(s => ParseState(s, "states")).ToHashSet();
        var defaultState = ParseState(file.DefaultState ?? "clear", "default_state");
        if (declared.Count > 0 && !declared.Contains(defaultState))
            throw new MapException($"default_state '{file.DefaultState}' is not in the states list.");

        int w = 0, h = 0;
        if (file.ImageSize is { Length: 2 }) { w = file.ImageSize[0]; h = file.ImageSize[1]; }
        else if (file.ImageSize is not null) throw new MapException("image_size needs two numbers.");

        var map = new BattleMap(string.IsNullOrWhiteSpace(file.Name) ? "Untitled map" : file.Name, layout,
            defaultState, file.Image, w, h, g.FeetPerHex > 0 ? g.FeetPerHex : 5);

        var seen = new HashSet<HexCoord>();
        foreach (var entry in file.Cells ?? [])
        {
            var cell = new HexCoord(entry.Col, entry.Row);
            if (!layout.Contains(cell)) throw new MapException($"Cell {cell} is outside the {g.Columns}x{g.Rows} grid.");
            if (!seen.Add(cell)) throw new MapException($"Cell {cell} is listed twice.");
            var state = ParseState(entry.State, $"cell {cell}");
            if (declared.Count > 0 && !declared.Contains(state))
                throw new MapException($"Cell {cell} uses state '{entry.State}', which is not in the states list.");
            map._states[cell.Col, cell.Row] = state;
        }
        return map;
    }

    private static CellState ParseState(string? text, string where) => text?.Trim().ToLowerInvariant() switch
    {
        "clear" => CellState.Clear,
        "challenging" => CellState.Challenging,
        "impassable" => CellState.Impassable,
        _ => throw new MapException($"Unknown cell state '{text}' in {where}."),
    };

    // ---- Cell states --------------------------------------------------------------------------

    public CellState StateOf(HexCoord cell)
    {
        RequireOnMap(cell);
        return _states[cell.Col, cell.Row];
    }

    public IEnumerable<HexCoord> CellsWithState(CellState state) =>
        Layout.AllCells().Where(c => _states[c.Col, c.Row] == state);

    private void RequireOnMap(HexCoord cell)
    {
        if (!Layout.Contains(cell)) throw new MapException($"Cell {cell} is off the map.");
    }

    // ---- Inhabitants --------------------------------------------------------------------------

    /// <summary>Token ids standing in a cell, in the order they arrived. Several tokens may share a cell for now.</summary>
    public IReadOnlyList<string> InhabitantsOf(HexCoord cell) =>
        _cellTokens.TryGetValue(cell, out var list) ? list : [];

    public HexCoord? CellOf(string tokenId) =>
        _tokenCells.TryGetValue(tokenId, out var cell) ? cell : null;

    public IReadOnlyDictionary<string, HexCoord> Tokens => _tokenCells;

    public void Place(string tokenId, HexCoord cell)
    {
        if (string.IsNullOrWhiteSpace(tokenId)) throw new MapException("A token needs an id.");
        if (_tokenCells.ContainsKey(tokenId)) throw new MapException($"Token '{tokenId}' is already on the map.");
        RequireEnterable(cell);
        Add(tokenId, cell);
    }

    public void Move(string tokenId, HexCoord to)
    {
        if (!_tokenCells.TryGetValue(tokenId, out var from)) throw new MapException($"Token '{tokenId}' is not on the map.");
        RequireEnterable(to);
        RemoveFromCell(tokenId, from);
        Add(tokenId, to);
    }

    public bool Remove(string tokenId)
    {
        if (!_tokenCells.TryGetValue(tokenId, out var cell)) return false;
        RemoveFromCell(tokenId, cell);
        return true;
    }

    private void RequireEnterable(HexCoord cell)
    {
        RequireOnMap(cell);
        if (_states[cell.Col, cell.Row] == CellState.Impassable) throw new MapException($"Cell {cell} is impassable.");
    }

    private void Add(string tokenId, HexCoord cell)
    {
        _tokenCells[tokenId] = cell;
        if (!_cellTokens.TryGetValue(cell, out var list)) _cellTokens[cell] = list = [];
        list.Add(tokenId);
    }

    private void RemoveFromCell(string tokenId, HexCoord cell)
    {
        _tokenCells.Remove(tokenId);
        var list = _cellTokens[cell];
        list.RemoveAll(t => string.Equals(t, tokenId, StringComparison.OrdinalIgnoreCase));
        if (list.Count == 0) _cellTokens.Remove(cell);
    }

    // ---- Conditions (provisional: see AreaEffect) ---------------------------------------------

    public IReadOnlyCollection<AreaEffect> Effects => _effects.Values;

    public AreaEffect? Effect(string id) => _effects.GetValueOrDefault(id);

    public void AddEffect(AreaEffect effect)
    {
        if (_effects.ContainsKey(effect.Id)) throw new MapException($"Effect '{effect.Id}' is already on the map.");
        foreach (var cell in effect.Cells) RequireOnMap(cell);
        _effects[effect.Id] = effect;
        foreach (var cell in effect.Cells)
        {
            if (!_cellEffects.TryGetValue(cell, out var list)) _cellEffects[cell] = list = [];
            list.Add(effect.Id);
        }
    }

    public bool RemoveEffect(string id)
    {
        if (!_effects.Remove(id, out var effect)) return false;
        foreach (var cell in effect.Cells)
        {
            var list = _cellEffects[cell];
            list.Remove(effect.Id);
            if (list.Count == 0) _cellEffects.Remove(cell);
        }
        return true;
    }

    /// <summary>Effects covering a cell, oldest first.</summary>
    public IReadOnlyList<AreaEffect> EffectsAt(HexCoord cell) =>
        _cellEffects.TryGetValue(cell, out var ids) ? ids.Select(id => _effects[id]).ToList() : [];

    /// <summary>
    /// The effects that should apply themselves to a token starting its turn: those covering its cell.
    /// What each effect does is up to the effect (rules not built yet).
    /// </summary>
    public IReadOnlyList<AreaEffect> EffectsOnTurnStart(string tokenId) =>
        CellOf(tokenId) is { } cell ? EffectsAt(cell) : [];

    /// <summary>Counts down timed effects at the end of a round and removes the ones that run out.</summary>
    public IReadOnlyList<AreaEffect> EndRound()
    {
        var expired = new List<AreaEffect>();
        foreach (var effect in _effects.Values.ToList())
        {
            if (effect.RemainingRounds is not int left) continue;
            effect.RemainingRounds = left - 1;
            if (left - 1 <= 0) { RemoveEffect(effect.Id); expired.Add(effect); }
        }
        return expired;
    }

    /// <summary>One-line description of a cell: state, inhabitants and effects.</summary>
    public string Describe(HexCoord cell)
    {
        var parts = new List<string> { $"{cell}  {StateOf(cell).ToString().ToLowerInvariant()}" };
        var tokens = InhabitantsOf(cell);
        if (tokens.Count > 0) parts.Add("tokens: " + string.Join(", ", tokens));
        var effects = EffectsAt(cell);
        if (effects.Count > 0)
            parts.Add("effects: " + string.Join(", ", effects.Select(e =>
                e.RemainingRounds is int n ? $"{e.Name} ({n} rd)" : e.Name)));
        return string.Join("  |  ", parts);
    }
}

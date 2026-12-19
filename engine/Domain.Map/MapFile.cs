using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Domain.Map;

/// <summary>The JSON layout of a map file (data/maps/*.map.json). Read through <see cref="BattleMap.Load"/>.</summary>
internal sealed class MapFile
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public const string ExpectedFormat = "domain_rpg_map";
    public const int SupportedVersion = 1;

    public string? Format { get; set; }
    public int Version { get; set; }
    public string? Name { get; set; }
    public string? Lore { get; set; }
    public List<MechanicEntry>? Mechanics { get; set; }
    public string? Image { get; set; }
    public int[]? ImageSize { get; set; }
    public GridSection? Grid { get; set; }
    public string? DefaultState { get; set; }
    public List<string>? States { get; set; }
    public List<CellEntry>? Cells { get; set; }

    internal sealed class GridSection
    {
        public string? Orientation { get; set; }
        public string? OffsetLayout { get; set; }
        public double HexSizePx { get; set; }
        public double[]? OriginPx { get; set; }
        public int Columns { get; set; }
        public int Rows { get; set; }
        public double FeetPerHex { get; set; }
    }

    internal sealed class MechanicEntry
    {
        public string? Id { get; set; }
        public string? Note { get; set; }
    }

    internal sealed class CellEntry
    {
        public int Col { get; set; }
        public int Row { get; set; }
        public string? State { get; set; }
    }
}

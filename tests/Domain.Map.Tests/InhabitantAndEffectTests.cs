using Domain.Map;

namespace Domain.Map.Tests;

public class InhabitantTests
{
    [Fact]
    public void Placing_moving_and_removing_keep_both_tables_in_step()
    {
        var map = TestData.Small();
        map.Place("knight", new(0, 0));
        map.Place("mage", new(1, 1));       // challenging ground can be entered
        Assert.Equal(new HexCoord(0, 0), map.CellOf("knight"));
        Assert.Equal(["knight"], map.InhabitantsOf(new(0, 0)));

        map.Move("knight", new(1, 1));
        Assert.Empty(map.InhabitantsOf(new(0, 0)));
        Assert.Equal(["mage", "knight"], map.InhabitantsOf(new(1, 1)));
        Assert.Equal(new HexCoord(1, 1), map.CellOf("KNIGHT"));    // ids ignore case

        Assert.True(map.Remove("mage"));
        Assert.False(map.Remove("mage"));
        Assert.Null(map.CellOf("mage"));
        Assert.Equal(["knight"], map.InhabitantsOf(new(1, 1)));
        Assert.Single(map.Tokens);
    }

    [Fact]
    public void Tokens_cannot_enter_impassable_or_off_map_cells()
    {
        var map = TestData.Small();
        Assert.Contains("impassable", Assert.Throws<MapException>(() => map.Place("a", new(2, 0))).Message);
        Assert.Contains("off the map", Assert.Throws<MapException>(() => map.Place("a", new(9, 9))).Message);
        map.Place("a", new(0, 0));
        Assert.Throws<MapException>(() => map.Move("a", new(2, 0)));
        Assert.Equal(new HexCoord(0, 0), map.CellOf("a"));   // a refused move leaves the token where it was
    }

    [Fact]
    public void Token_ids_are_unique_and_must_exist_to_move()
    {
        var map = TestData.Small();
        map.Place("a", new(0, 0));
        Assert.Throws<MapException>(() => map.Place("A", new(1, 0)));
        Assert.Throws<MapException>(() => map.Move("ghost", new(1, 0)));
        Assert.Throws<MapException>(() => map.Place(" ", new(1, 0)));
    }
}

public class AreaEffectTests
{
    private static AreaEffect Fire(int? rounds = 2) =>
        new("fire-1", "Fire", [new(0, 0), new(1, 0), new(1, 1)], source: "mage", remainingRounds: rounds);

    [Fact]
    public void The_cell_index_answers_what_covers_a_cell()
    {
        var map = TestData.Small();
        map.AddEffect(Fire());
        map.AddEffect(new AreaEffect("fog", "Fog", [new(1, 1), new(2, 1)]));
        Assert.Equal(["fire-1"], map.EffectsAt(new(0, 0)).Select(e => e.Id));
        Assert.Equal(["fire-1", "fog"], map.EffectsAt(new(1, 1)).Select(e => e.Id));
        Assert.Empty(map.EffectsAt(new(3, 2)));
        Assert.Equal("mage", map.Effect("FIRE-1")!.Source);

        Assert.True(map.RemoveEffect("fire-1"));
        Assert.Empty(map.EffectsAt(new(0, 0)));
        Assert.Equal(["fog"], map.EffectsAt(new(1, 1)).Select(e => e.Id));
    }

    [Fact]
    public void Turn_start_finds_the_effects_on_the_tokens_cell()
    {
        var map = TestData.Small();
        map.AddEffect(Fire());
        map.Place("knight", new(1, 1));
        map.Place("rogue", new(3, 2));
        Assert.Equal(["fire-1"], map.EffectsOnTurnStart("knight").Select(e => e.Id));
        Assert.Empty(map.EffectsOnTurnStart("rogue"));
        Assert.Empty(map.EffectsOnTurnStart("nobody"));
        map.Move("knight", new(3, 1));
        Assert.Empty(map.EffectsOnTurnStart("knight"));
    }

    [Fact]
    public void Timed_effects_count_down_and_expire_at_end_of_round()
    {
        var map = TestData.Small();
        map.AddEffect(Fire(rounds: 2));
        map.AddEffect(new AreaEffect("glyph", "Glyph", [new(3, 2)]));   // no duration: stays
        Assert.Empty(map.EndRound());
        Assert.Equal(1, map.Effect("fire-1")!.RemainingRounds);
        Assert.Equal(["fire-1"], map.EndRound().Select(e => e.Id));
        Assert.Null(map.Effect("fire-1"));
        Assert.Empty(map.EffectsAt(new(0, 0)));
        Assert.NotNull(map.Effect("glyph"));
    }

    [Fact]
    public void Bad_effects_are_refused()
    {
        var map = TestData.Small();
        map.AddEffect(Fire());
        Assert.Throws<MapException>(() => map.AddEffect(Fire()));
        Assert.Throws<MapException>(() => map.AddEffect(new AreaEffect("far", "Far", [new(10, 10)])));
        Assert.Null(map.Effect("far"));
        Assert.Throws<MapException>(() => new AreaEffect("none", "None", []));
        Assert.Throws<MapException>(() => new AreaEffect("zero", "Zero", [new(0, 0)], remainingRounds: 0));
    }

    [Fact]
    public void Describe_reports_state_tokens_and_effects()
    {
        var map = TestData.Small();
        map.AddEffect(Fire());
        map.Place("knight", new(1, 1));
        Assert.Equal("1,1  challenging  |  tokens: knight  |  effects: Fire (2 rd)", map.Describe(new(1, 1)));
        Assert.Equal("3,2  clear", map.Describe(new(3, 2)));
    }
}

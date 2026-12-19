using Domain.Map;

namespace Domain.Map.Tests;

public class EncounterTests
{
    private static Encounter Setup(out Token hero, params (int col, int row, CellState state)[] cells)
    {
        var map = new BattleMap("strip", new HexLayout(10, new PixelPoint(10, 10), 10, 5));
        foreach (var (c, r, s) in cells) map.SetState(new HexCoord(c, r), s);
        var encounter = new Encounter(map);
        hero = new Token(Ids.New("token"), "Hero", 3);
        encounter.AddToken(hero, new HexCoord(0, 2));
        return encounter;
    }

    [Fact]
    public void Ids_are_unique_and_start_with_their_kind()
    {
        var a = Ids.New("token");
        var b = Ids.New("token");
        Assert.NotEqual(a, b);
        Assert.StartsWith("token-", a);
        Assert.Equal("token-".Length + 32, a.Length);
    }

    [Fact]
    public void Tokens_are_kept_by_id_and_shown_by_name()
    {
        var e = Setup(out var hero);
        Assert.Same(hero, e.Token(hero.Id));
        Assert.Equal(new HexCoord(0, 2), e.CellOf(hero.Id));
        Assert.Equal([hero], e.TokensAt(new HexCoord(0, 2)));
        Assert.Equal("Hero", e.NameOf(hero.Id));
        Assert.Contains("tokens: Hero", e.Describe(new HexCoord(0, 2)));
        Assert.DoesNotContain(hero.Id, e.Describe(new HexCoord(0, 2)));
        // Two tokens may share a name but never an id.
        e.AddToken(new Token(Ids.New("token"), "Hero", 3), new HexCoord(5, 2));
        Assert.Throws<MapException>(() => e.AddToken(hero with { Name = "Other" }, new HexCoord(6, 2)));
    }

    [Fact]
    public void A_move_action_is_checked_then_applied()
    {
        var e = Setup(out var hero);
        var result = e.Apply(new MoveToken(hero.Id, new HexCoord(2, 2)), Identity.GM);
        Assert.True(result.Applied);
        Assert.Equal(2, result.Step!.Cost);
        Assert.Equal(new HexCoord(2, 2), e.CellOf(hero.Id));
        Assert.Equal(1, e.MovementLeft(hero.Id));
        Assert.Equal(4, e.DoubleMovementLeft(hero.Id));
        Assert.Single(e.History);
    }

    [Fact]
    public void A_move_out_of_reach_is_turned_down_and_changes_nothing()
    {
        var e = Setup(out var hero);
        var result = e.Apply(new MoveToken(hero.Id, new HexCoord(9, 2)), Identity.GM);
        Assert.False(result.Applied);
        Assert.Contains("can't reach", result.Reason);
        Assert.Equal(new HexCoord(0, 2), e.CellOf(hero.Id));
        Assert.Equal(0, e.Spent(hero.Id));
        Assert.Empty(e.History);
        Assert.False(e.Apply(new MoveToken("token-nobody", new HexCoord(1, 2)), Identity.GM).Applied);
    }

    [Fact]
    public void Check_does_not_apply()
    {
        var e = Setup(out var hero);
        var check = e.Check(new MoveToken(hero.Id, new HexCoord(1, 2)), Identity.GM);
        Assert.True(check.Applied);
        Assert.Equal(new HexCoord(0, 2), e.CellOf(hero.Id));
        Assert.Empty(e.History);
    }

    [Fact]
    public void New_round_action_resets_movement_and_the_challenging_count()
    {
        var e = Setup(out var hero, (1, 2, CellState.Challenging));
        Assert.True(e.Apply(new MoveToken(hero.Id, new HexCoord(1, 2)), Identity.GM).Applied);
        Assert.Equal(2, e.Spent(hero.Id));
        Assert.Equal(1, e.ChallengingEntered(hero.Id));
        Assert.True(e.Apply(new StartNewRound(), Identity.GM).Applied);
        Assert.Equal(0, e.Spent(hero.Id));
        Assert.Equal(0, e.ChallengingEntered(hero.Id));
        Assert.Equal(2, e.History.Count);
    }

    [Fact]
    public void Only_the_gm_acts_for_now()
    {
        var e = Setup(out var hero);
        var player = new Identity(Role.Player, "party");
        Assert.True(e.CanSee(player, hero));
        Assert.False(e.CanDo(player, new StartNewRound()));
        var result = e.Apply(new MoveToken(hero.Id, new HexCoord(1, 2)), player);
        Assert.False(result.Applied);
        Assert.Equal(new HexCoord(0, 2), e.CellOf(hero.Id));
    }
}

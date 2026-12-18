using Domain.Rules;

namespace Domain.Rules.Tests;

public class CharacterTests
{
    private static RulesPack Rules => TestData.Rules();

    [Fact]
    public void Sample_character_is_valid()
    {
        Assert.Empty(Characters.Validate(Rules, TestData.Sample()));
    }

    [Fact]
    public void Sample_sheet_is_calculated()
    {
        var sheet = CharacterSheet.Calculate(Rules, TestData.Sample());
        Assert.Equal(1, sheet.Tier);
        Assert.Equal("0.2.0", sheet.RulesVersion);

        var body = sheet.Domains.Single(d => d.Name == "Body");
        Assert.Equal(new PoolLine("Stamina", 16, 16, 3), body.Pool);   // 12 + 1*3 + 1; recharge (3 + 0) * 1
        Assert.Equal(new TrackLine("Vitality", 6, 6), body.Track);     // 3 + 3
        var mind = sheet.Domains.Single(d => d.Name == "Mind");
        Assert.Equal(15, mind.Pool.Max);
        Assert.Equal(5, mind.Track.Max);
    }

    [Fact]
    public void High_level_pool_and_recharge_match_the_design_numbers()
    {
        var c = TestData.Sample();
        c.Level = 41;
        c.Domains["Body"] = 7;
        var body = CharacterSheet.Calculate(Rules, c).Domains.Single(d => d.Name == "Body");
        Assert.Equal(88, body.Pool.Max);       // 12 + 5*7 + 41
        Assert.Equal(35, body.Pool.Recharge);  // 7 * 5

        c.Species.PoolBase["Stamina"] = 24;
        c.Modifiers.Add(new Modifier { Source = "race:placeholder", Target = "Stamina.recharge", Amount = 1 });
        c.Modifiers.Add(new Modifier { Source = "class:placeholder", Target = "Stamina.recharge", Amount = 1 });
        body = CharacterSheet.Calculate(Rules, c).Domains.Single(d => d.Name == "Body");
        Assert.Equal(100, body.Pool.Max);      // 24 + 35 + 41
        Assert.Equal(45, body.Pool.Recharge);  // (7 + 1 + 1) * 5
    }

    [Fact]
    public void Modifiers_add_to_maxes()
    {
        var c = TestData.Sample();
        c.Modifiers.Add(new Modifier { Source = "class:placeholder", Target = "Stamina.max", Amount = 4 });
        c.Modifiers.Add(new Modifier { Source = "perk:placeholder", Target = "vitality.MAX", Amount = 2 });
        c.Current.Clear(); // missing current values start full
        var body = CharacterSheet.Calculate(Rules, c).Domains.Single(d => d.Name == "Body");
        Assert.Equal(20, body.Pool.Max);
        Assert.Equal(20, body.Pool.Current);
        Assert.Equal(8, body.Track.Max);
    }

    [Fact]
    public void Missing_domains_and_attributes_use_start_values()
    {
        var c = TestData.Sample();
        c.Domains.Clear();
        c.Attributes.Clear();
        c.Current.Clear();
        Assert.Empty(Characters.Validate(Rules, c));
        Assert.All(CharacterSheet.Calculate(Rules, c).Domains, d => Assert.Equal(1, d.Value));
    }

    public static IEnumerable<object[]> BrokenCharacters() => new List<object[]>
    {
        new object[] { (Action<Character>)(c => c.Domains["Body"] = 5), "Domains use" },           // 4+1+0 = 5 points > 3
        new object[] { (Action<Character>)(c => c.Domains["Ego"] = 0), "Ego must be at least" },
        new object[] { (Action<Character>)(c => c.Attributes["Talent"] = 5), "Body attributes cost" },
        new object[] { (Action<Character>)(c => c.Attributes["Cunning"] = 7), "Cunning must be" },
        new object[] { (Action<Character>)(c => c.Attributes["Strength"] = 3), "Unknown attribute" },
        new object[] { (Action<Character>)(c => c.Domains["Soul"] = 1), "Unknown domain" },
        new object[] { (Action<Character>)(c => c.Level = 51), "Level must be" },
        new object[] { (Action<Character>)(c => c.Rules.Version = "0.0.9"), "rules version 0.0.9" },
        new object[] { (Action<Character>)(c => c.Current["Stamina"] = 99), "Stamina must be" },
        new object[] { (Action<Character>)(c => c.Current["Luck"] = 1), "Unknown pool or track" },
        new object[] { (Action<Character>)(c => c.Skills.Add(new SkillEntry { Name = "Athletics", Rank = 5 })), "rank must be" },
        new object[] { (Action<Character>)(c => c.Modifiers.Add(new Modifier { Source = "x", Target = "Vitality.recharge", Amount = 1 })), "unknown target" },
    };

    [Theory]
    [MemberData(nameof(BrokenCharacters))]
    public void Rule_breaks_are_reported(Action<Character> breakIt, string expected)
    {
        var c = TestData.Sample();
        breakIt(c);
        var problems = Characters.Validate(Rules, c);
        Assert.Contains(problems, p => p.Contains(expected));
    }

    [Fact]
    public void Extra_domain_point_arrives_at_level_11()
    {
        var c = TestData.Sample();
        c.Domains["Ego"] = 2; // 4 points
        Assert.NotEmpty(Characters.Validate(Rules, c));
        c.Level = 11;
        c.Current.Clear();
        Assert.Empty(Characters.Validate(Rules, c));
    }

    [Fact]
    public void Character_round_trips_through_json()
    {
        var c = TestData.Sample();
        c.Skills.Add(new SkillEntry { Name = "Athletics", Rank = 2 });
        c.Conditions.Add(new ConditionRef("asleep"));
        c.Classes.Add(new ClassRef("marshall"));
        var back = Character.Load(c.ToJson());
        Assert.Equal(c.ToJson(), back.ToJson());
        Assert.Equal("asleep", back.Conditions.Single().Id);
        Assert.Equal(4, back.Attributes["physique"]); // case-insensitive after load
    }

    [Fact]
    public void Maxes_are_not_stored()
    {
        var json = TestData.Sample().ToJson();
        Assert.DoesNotContain("\"max\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"tier\"", json, StringComparison.OrdinalIgnoreCase);
    }
}

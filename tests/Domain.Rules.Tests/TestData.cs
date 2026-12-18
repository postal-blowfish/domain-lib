using Domain.Rules;

namespace Domain.Rules.Tests;

internal static class TestData
{
    private static string Read(string relative) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", relative));

    public static string RulesJson => Read("rules/core.rules.json");
    public static string SampleJson => Read("characters/sample.character.json");

    public static RulesPack Rules() => RulesPack.Load(RulesJson);
    public static Character Sample() => Character.Load(SampleJson);

    /// <summary>The shipping pack with one formula swapped, to test load-time checks.</summary>
    public static string RulesWithFormula(string key, string text) =>
        System.Text.RegularExpressions.Regex.Replace(RulesJson, $"\"{key}\": \"[^\"]*\"", $"\"{key}\": \"{text}\"");
}

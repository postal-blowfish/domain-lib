using System;
using System.Text.RegularExpressions;

namespace Domain.Map;

/// <summary>File names for maps: a map called "Pillar Arena" is stored as pillar_arena.map.json.</summary>
public static partial class MapFileNames
{
    public const string Extension = ".map.json";

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotSlug();

    /// <summary>Lower case letters and digits, with runs of anything else turned into one underscore.</summary>
    public static string Slug(string name) => NotSlug().Replace(name.Trim().ToLowerInvariant(), "_").Trim('_');

    /// <summary>
    /// A slug for the name that isn't taken: the plain slug, or the slug with _2, _3... appended.
    /// Throws when the name has no letters or digits.
    /// </summary>
    public static string UniqueSlug(string name, Func<string, bool> taken)
    {
        string slug = Slug(name);
        if (slug.Length == 0) throw new MapException("Give the map a name with at least one letter or digit.");
        if (!taken(slug)) return slug;
        for (int n = 2; ; n++)
            if (!taken($"{slug}_{n}")) return $"{slug}_{n}";
    }
}

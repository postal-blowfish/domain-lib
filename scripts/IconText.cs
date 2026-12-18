using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;

namespace DomainLib;

/// <summary>
/// A line of text with small icons in it. Write the icons as markers in the text: {move} for movement,
/// {double} for double movement. Icons are white SVGs tinted to the text colour.
/// </summary>
public static partial class IconText
{
    private static readonly Dictionary<string, string> Icons = new()
    {
        ["move"] = "res://icons/move.svg",
        ["double"] = "res://icons/move_double.svg",
    };

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Marker();

    /// <summary>Builds the line. The text with its markers is kept as the "text" meta, for tests and lookups.</summary>
    public static HBoxContainer Line(string text, Color color, int fontSize)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 2);
        row.SetMeta("text", text);
        int at = 0;
        foreach (Match m in Marker().Matches(text))
        {
            if (!Icons.TryGetValue(m.Groups[1].Value, out var path)) continue;
            AddText(row, text[at..m.Index], color, fontSize);
            row.AddChild(new TextureRect
            {
                Texture = GD.Load<Texture2D>(path),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(fontSize + 2, fontSize + 2),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                Modulate = color,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
            at = m.Index + m.Length;
        }
        AddText(row, text[at..], color, fontSize);
        return row;
    }

    /// <summary>Replaces what a line built by <see cref="Line"/> shows.</summary>
    public static void Set(Container holder, string text, Color color, int fontSize)
    {
        foreach (var child in holder.GetChildren()) { holder.RemoveChild(child); child.QueueFree(); }
        holder.AddChild(Line(text, color, fontSize));
    }

    private static void AddText(HBoxContainer row, string text, Color color, int fontSize)
    {
        if (text.Length == 0) return;
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        row.AddChild(label);
    }
}

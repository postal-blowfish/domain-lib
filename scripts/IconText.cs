using System.Collections.Generic;
using System.Text.RegularExpressions;
using DomainLib.Map;
using Godot;

namespace DomainLib;

/// <summary>
/// A line of text with small icons in it. Write the icons as markers in the text. The movement arrow comes
/// in the guideline's colours, so colour says which band a number belongs to: {move} green (movement),
/// {double} yellow (double movement). {out} is a red X (out of reach, blocked); {x} is the same X in the
/// colour of the text around it, for general use.
/// </summary>
public static partial class IconText
{
    private const string Arrow = "res://icons/move.svg";
    private const string Cross = "res://icons/cross.svg";

    // Tint null: the icon takes the text's colour.
    private static readonly Dictionary<string, (string Path, Color? Tint)> Icons = new()
    {
        ["move"] = (Arrow, SelectionLayer.InMoveColor),
        ["double"] = (Arrow, SelectionLayer.InDashColor),
        ["out"] = (Cross, SelectionLayer.OutOfReachColor),
        ["x"] = (Cross, null),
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
            if (!Icons.TryGetValue(m.Groups[1].Value, out var icon)) continue;
            AddText(row, text[at..m.Index], color, fontSize);
            row.AddChild(new TextureRect
            {
                Texture = GD.Load<Texture2D>(icon.Path),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(fontSize + 2, fontSize + 2),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                Modulate = icon.Tint ?? color,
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

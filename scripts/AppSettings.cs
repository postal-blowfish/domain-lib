using Domain.Dice;
using Godot;

namespace DomainLib;

/// <summary>User-facing settings, saved to user://settings.cfg between runs.</summary>
public sealed class AppSettings
{
    private const string Path = "user://settings.cfg";
    private const string Section = "dice";

    public OutputMode Output { get; set; } = OutputMode.Simple;
    public DivisionMode Division { get; set; } = DivisionMode.Truncate;
    public ValidationMode Validation { get; set; } = ValidationMode.Loose;

    public DiceSettings ToDiceSettings() => new() { Division = Division, Validation = Validation };

    public static AppSettings Load()
    {
        var settings = new AppSettings();
        var config = new ConfigFile();
        if (config.Load(Path) != Error.Ok)
            return settings;

        settings.Output = ReadEnum(config, "output", settings.Output);
        settings.Division = ReadEnum(config, "division", settings.Division);
        settings.Validation = ReadEnum(config, "validation", settings.Validation);
        return settings;
    }

    public void Save()
    {
        // Load first so other sections (such as the editor's) are kept.
        var config = new ConfigFile();
        config.Load(Path);
        config.SetValue(Section, "output", Output.ToString());
        config.SetValue(Section, "division", Division.ToString());
        config.SetValue(Section, "validation", Validation.ToString());
        var err = config.Save(Path);
        if (err != Error.Ok)
            GD.PushWarning($"Could not save settings: {err}");
    }

    // ---- Editor settings, kept apart so the dice log and the editor never overwrite each other ----

    private const string EditorSection = "editor";

    /// <summary>How many undo steps the map editor keeps (default 3).</summary>
    public static int LoadUndoDepth()
    {
        var config = new ConfigFile();
        if (config.Load(Path) != Error.Ok) return Domain.Map.MapEditSession.DefaultUndoDepth;
        return Mathf.Clamp(config.GetValue(EditorSection, "undo_depth", Domain.Map.MapEditSession.DefaultUndoDepth).AsInt32(), 0, 20);
    }

    public static void SaveUndoDepth(int depth)
    {
        var config = new ConfigFile();
        config.Load(Path);
        config.SetValue(EditorSection, "undo_depth", depth);
        var err = config.Save(Path);
        if (err != Error.Ok) GD.PushWarning($"Could not save settings: {err}");
    }

    private static T ReadEnum<T>(ConfigFile config, string key, T fallback) where T : struct, System.Enum
    {
        string text = config.GetValue(Section, key, fallback.ToString()).AsString();
        return System.Enum.TryParse(text, ignoreCase: true, out T value) && System.Enum.IsDefined(value) ? value : fallback;
    }
}

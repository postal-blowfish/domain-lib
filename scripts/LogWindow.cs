using System;
using System.Linq;
using Domain.Dice;
using Godot;

namespace DomainLib;

/// <summary>
/// Scrolling log with an input line. Input starting with "/" is a command; anything else is rolled.
/// </summary>
public partial class LogWindow : Control
{
    private static readonly Color EchoColor = new(0.6f, 0.6f, 0.6f);
    private static readonly Color ResultColor = new(1f, 1f, 1f);
    private static readonly Color SuccessColor = new(0.55f, 0.9f, 0.55f);
    private static readonly Color FailColor = new(1f, 0.6f, 0.45f);
    private static readonly Color InfoColor = new(0.6f, 0.8f, 1f);
    private static readonly Color ErrorColor = new(1f, 0.4f, 0.4f);

    private const string CommandHelp =
        "Commands: /set SYMBOL value, /stats, /clear, /mode simple|full, /seed N, " +
        "/sheet, /level N, /dmg POOL|TRACK amount, /odds ATTRIBUTE RANK [bonus]";

    private RichTextLabel _log = null!;
    private LineEdit _input = null!;
    private AcceptDialog _settingsDialog = null!;
    private OptionButton _outputOption = null!;
    private OptionButton _divisionOption = null!;
    private OptionButton _validationOption = null!;

    private readonly RandomDiceRoller _roller = new();
    private DiceEngine _engine = null!;
    private AppSettings _settings = null!;

    public override void _Ready()
    {
        _log = GetNode<RichTextLabel>("Margin/VBox/Log");
        _input = GetNode<LineEdit>("Margin/VBox/Input");
        _settingsDialog = GetNode<AcceptDialog>("SettingsDialog");
        _outputOption = GetNode<OptionButton>("SettingsDialog/Grid/OutputOption");
        _divisionOption = GetNode<OptionButton>("SettingsDialog/Grid/DivisionOption");
        _validationOption = GetNode<OptionButton>("SettingsDialog/Grid/ValidationOption");

        _settings = AppSettings.Load();
        _engine = new DiceEngine(_roller, _settings.ToDiceSettings());
        LoadRulesAndCharacter();

        SetupOption(_outputOption, _settings.Output, "Simple", "Full");
        SetupOption(_divisionOption, _settings.Division, "Truncate (round down)", "Round (.5 up)");
        SetupOption(_validationOption, _settings.Validation, "Loose (1-99)", "Strict (standard dice)");
        _outputOption.ItemSelected += i => { _settings.Output = (OutputMode)(int)i; ApplySettings(); };
        _divisionOption.ItemSelected += i => { _settings.Division = (DivisionMode)(int)i; ApplySettings(); };
        // Division is switched off in the engine for now; keep the setting but grey it out.
        _divisionOption.Disabled = !_engine.Settings.AllowDivision;
        if (_divisionOption.Disabled) _divisionOption.TooltipText = "Division is turned off.";
        _validationOption.ItemSelected += i => { _settings.Validation = (ValidationMode)(int)i; ApplySettings(); };

        GetNode<Button>("Margin/VBox/TopBar/SettingsButton").Pressed += () => _settingsDialog.PopupCentered();
        _settingsDialog.VisibilityChanged += () => { if (!_settingsDialog.Visible) _input.GrabFocus(); };
        _input.TextSubmitted += OnSubmitted;
        GetNode<Button>("Margin/VBox/TopBar/MinimizeButton").Pressed += () => MinimizeRequested?.Invoke();

        Write("Type a roll such as 2d20+TAL | 34 or 2d20+TAL | 1d20+DEF, or a command.", InfoColor);
        Write(CommandHelp, InfoColor);
        _input.GrabFocus();
    }

    /// <summary>Raised by the minimize button; whoever hosts the log decides how to hide it.</summary>
    public event Action? MinimizeRequested;

    /// <summary>Adds a line from elsewhere in the game (e.g. a token's move) to the log.</summary>
    public void Note(string text) => Write(text, InfoColor);

    /// <summary>Puts the cursor in the roll box.</summary>
    public void FocusInput() => _input.GrabFocus();

    private static void SetupOption<T>(OptionButton option, T current, params string[] labels) where T : Enum
    {
        option.Clear();
        for (int i = 0; i < labels.Length; i++)
            option.AddItem(labels[i], i);
        option.Select(Convert.ToInt32(current));
    }

    private void ApplySettings()
    {
        _engine.Settings = _settings.ToDiceSettings();
        _settings.Save();
    }

    private void OnSubmitted(string text)
    {
        _input.Clear();
        _input.GrabFocus();
        text = text.Trim();
        if (text.Length == 0)
            return;

        Write("> " + text, EchoColor);
        try
        {
            if (text.StartsWith('/'))
                RunCommand(text);
            else
                Roll(text);
        }
        catch (Exception ex) when (ex is DiceException or Domain.Rules.RulesException)
        {
            Write(ex.Message, ErrorColor);
        }
    }

    private void Roll(string text)
    {
        var result = _engine.Roll(text);
        var color = result.Outcome switch
        {
            RollOutcome.Success => SuccessColor,
            RollOutcome.Failure => FailColor,
            _ => ResultColor,
        };
        Write(RollFormatter.Format(result, _settings.Output), color);
    }

    private void RunCommand(string text)
    {
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string command = parts[0].ToLowerInvariant();
        var args = parts.Skip(1).ToArray();

        switch (command)
        {
            case "/set":
                if (args.Length != 2)
                    throw new DiceException("Usage: /set SYMBOL value (value is a whole number, negatives allowed)");
                _engine.Symbols.Set(args[0], args[1]);
                _engine.Symbols.TryGet(args[0], out int value);
                Write($"{args[0].ToUpperInvariant()} = {value}", InfoColor);
                break;

            case "/stats":
                var all = _engine.Symbols.All;
                Write(all.Count == 0 ? "No symbols set. Use /set SYMBOL value." : string.Join(", ", all.Select(kv => $"{kv.Key}={kv.Value}")), InfoColor);
                break;

            case "/clear":
                _log.Clear();
                break;

            case "/mode":
                if (args.Length != 1 || !Enum.TryParse(args[0], ignoreCase: true, out OutputMode mode) || !Enum.IsDefined(mode))
                    throw new DiceException("Usage: /mode simple|full");
                _settings.Output = mode;
                _outputOption.Select((int)mode);
                ApplySettings();
                Write($"Output mode: {mode.ToString().ToLowerInvariant()}", InfoColor);
                break;

            case "/seed":
                if (args.Length != 1 || !int.TryParse(args[0], out int seed))
                    throw new DiceException("Usage: /seed N (a whole number)");
                _roller.Reseed(seed);
                Write($"Seed set to {seed}.", InfoColor);
                break;

            default:
                if (RunCharacterCommand(command, args))
                    break;
                throw new DiceException($"Unknown command '{parts[0]}'. {CommandHelp}");
        }
    }

    private void WriteMono(string text, Color color)
    {
        _log.PushMono();
        Write(text, color);
        _log.Pop();
    }

    private void Write(string text, Color color)
    {
        _log.PushColor(color);
        _log.AddText(text);
        _log.Pop();
        _log.Newline();
    }
}

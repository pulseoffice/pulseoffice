using Avalonia;
using Avalonia.VisualTree;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Highlighting;
using PulseOffice.Document.Forms;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Scripting.Editor;

public sealed class MacroEditorView : UserControl, PulseOffice.UI.Controls.IDialogFooterOwner, PulseOffice.UI.Controls.Services.IDialogContent, PulseOffice.UI.Controls.Text.ITextEditingTarget, PulseOffice.UI.Controls.Services.IUnsavedWork
{
    private readonly IReadOnlyList<IScriptEngine> _engines;
    private readonly Func<IScriptEngine, string, ScriptContext> _contexts;
    private readonly IMacroWriteAccess? _writeAccess;
    private MacroWriteAccessButton? _writeButton;
    private readonly IReadOnlyDictionary<string, string> _texts;
    private readonly ScriptApiCatalog _api;
    private readonly IScriptDocumentation _documentation;
    private readonly IScriptOutput _scriptOutput;

    private readonly ComboBox _language = new();
    private readonly TextEditor _editor = new();
    private readonly TextBox _output = new();
    private readonly TextBlock _status = new();
    private readonly TextBox _search = new();
    private readonly ListBox _topics = new();
    private readonly DocumentationPanel _detail;
    private readonly ListBox _macros = new();
    private readonly TextBox _name = new();
    private readonly TextBlock _empty = new();
    private readonly IMacroLibrary? _library;
    private readonly Func<IDisposable>? _runScope;
    private readonly IUnsavedMacroPrompt? _unsaved;

    private IReadOnlyList<DocumentMacro> _stored = [];
    private string? _open;
    private string? _deleteArmed;
    private ThemedHighlightingColorizer? _colorizer;
    private Button? _deleteButton;
    private IReadOnlyList<Button> _besideDelete = [];
    private bool _switching;
    private bool _asking;
    private bool _abandoned;
    private DocumentMacro? _saved;

    private IReadOnlyList<DocumentationTopic> _shown = [];
    private CompletionWindow? _completion;

    public event EventHandler<object?>? Completed;

    public bool CanClose => !HasUnsavedCode;

    public void CloseRefused() => _ = LeaveCodeAsync(Finish);

    public bool KeepsEscape(object? source) =>
        _completion is not null || source is Visual visual && (ReferenceEquals(visual, _editor) || _editor.IsVisualAncestorOf(visual));

    public Control? Footer { get; private set; }

    public MacroEditorView(
        IEnumerable<IScriptEngine> engines,
        Func<IScriptEngine, string, ScriptContext> contexts,
        ScriptApiCatalog api,
        IScriptDocumentation documentation,
        IScriptOutput scriptOutput,
        IReadOnlyDictionary<string, string> texts,
        IMacroLibrary? library = null,
        Func<IDisposable>? runScope = null,
        IMacroWriteAccess? writeAccess = null,
        IUnsavedMacroPrompt? unsaved = null)
    {
        ArgumentNullException.ThrowIfNull(engines);

        _engines = [.. engines.OrderByDescending(engine => engine.Language == ScriptLanguage.JavaScript)];
        _contexts = contexts ?? throw new ArgumentNullException(nameof(contexts));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _detail = new DocumentationPanel(_texts);
        _documentation = documentation ?? throw new ArgumentNullException(nameof(documentation));
        _scriptOutput = scriptOutput ?? throw new ArgumentNullException(nameof(scriptOutput));
        _library = library;
        _runScope = runScope;
        _writeAccess = writeAccess;
        _unsaved = unsaved;

        Content = Build();

        Reload();
        ReloadMacros();
    }

    public string Source
    {
        get => _editor.Text;
        set => _editor.Text = value;
    }

    public IReadOnlyDictionary<ScriptLanguage, string> Samples { get; init; } = new Dictionary<ScriptLanguage, string>();

    private readonly ModuleKind _module = ModuleKind.Sheets;

    public string? OpenMacro { get; init; }

    public ModuleKind Module
    {
        get => _module;
        init
        {
            _module = value;
            Reload();
        }
    }

    private IScriptEngine Engine => _engines[Math.Max(0, _language.SelectedIndex)];

    private Control Build()
    {
        _language.ItemsSource = _engines
            .Select(engine => engine.Language == ScriptLanguage.JavaScript
                ? $"{engine.DisplayName} — {_texts["default"]}"
                : engine.DisplayName)
            .ToList();

        _language.SelectedIndex = 0;
        _language.SelectionChanged += (_, _) => ApplyLanguage();

        _editor.ShowLineNumbers = true;
        _editor.Options.ShowEndOfLine = false;
        _editor.Options.AllowScrollBelowDocument = false;
        _editor.HoldsCode();
        _editor.FontFamily = new FontFamily("Menlo, Consolas, monospace");
        _editor.Sized(TextEditor.FontSizeProperty, m => m.FontSize);
        _editor.Options.ConvertTabsToSpaces = true;
        _editor.Options.IndentationSize = 2;
        _editor.Options.EnableHyperlinks = false;
        _editor.Options.HighlightCurrentLine = true;
        _editor.TextArea.SelectionForeground = null;
        _editor.TextArea.SelectionBorder = null;
        _editor.TextArea.Themed(AvaloniaEdit.Editing.TextArea.SelectionBrushProperty, AccentService.AccentSubtleKey);
        _editor.TextArea.TextEntered += OnTextEntered;
        _editor.TextArea.KeyDown += OnEditorKeyDown;

        _output.AcceptsReturn = true;
        _output.IsReadOnly = true;
        _output.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        _output.FontFamily = _editor.FontFamily;
        _output.Sized(TextBox.FontSizeProperty, m => m.FontSizeSmall);
        _output.MinHeight = 110;

        _status.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        _status.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        var run = Button(_texts["run"], async () => await RunAsync());
        _runLabel.Text = _texts["run"];
        _stopLabel.Text = _texts["stop"];
        _stopLabel.Opacity = 0;
        run.Content = new Grid { Children = { _runLabel, _stopLabel } };
        _run = run;
        Avalonia.Automation.AutomationProperties.SetName(run, _texts["run"]);
        var check = Button(_texts["check"], Analyze);
        var guide = Button(_texts["guide"], ShowGuide);
        guide.HorizontalAlignment = HorizontalAlignment.Stretch;
        guide.HorizontalContentAlignment = HorizontalAlignment.Center;
        Footer = new PulseOffice.UI.Controls.DialogFooter()
            .WithCancel(_texts["close"], () => _ = LeaveCodeAsync(Finish));

        _language.MinWidth = 0;
        _language.ItemTemplate = new PulseOffice.UI.Controls.Text.FittedTextTemplates().Trimmed;
        _language.HorizontalAlignment = HorizontalAlignment.Stretch;

        var source = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto") }
            .Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall).Sized(Grid.RowSpacingProperty, m => m.SpacingSmall);
        Grid.SetRow(_language, _library is null ? 0 : 1);
        Grid.SetColumnSpan(_language, 2);
        source.Children.Add(_language);
        if (_library is not null)
        {
            _name.PlaceholderText = _texts["name"];
            _name.MinWidth = 0;
            var save = Button(_texts["save"], () => Save());
            Grid.SetColumn(save, 1);
            source.Children.Add(_name);
            source.Children.Add(save);
        }

        var tools = new WrapPanel { Children = { run, check } }.Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingSmall).Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall);
        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { tools } };
        if (_writeAccess is not null)
        {
            _writeButton = new MacroWriteAccessButton(_writeAccess, _texts, () => Engine.Language, () => _editor.Text, () => _name.Text,
                m => new Thickness(m.SpacingMedium, m.SpacingSmall), () => Engine.IsSandboxed)
            {
                VerticalAlignment = VerticalAlignment.Top,
            };
            _editor.TextChanged += (_, _) => _writeButton.Refresh();
            Grid.SetColumn(_writeButton, 1);
            actions.Children.Add(_writeButton);
        }

        var header = new StackPanel { Children = { source, actions } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        var left = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto,Auto") };

        var editorFrame = new Border
        {
            Child = _editor,
            BorderThickness = new Thickness(1),
        }
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight))
            .Sized(Border.MarginProperty, m => new Thickness(0, m.SpacingSmall));

        var outputLabel = new TextBlock
        {
            Text = _texts["output"],
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);

        Grid.SetRow(header, 0);
        Grid.SetRow(editorFrame, 1);
        Grid.SetRow(outputLabel, 2);
        Grid.SetRow(_output, 3);
        Grid.SetRow(_status, 4);

        left.Children.Add(header);
        left.Children.Add(editorFrame);
        left.Children.Add(outputLabel);
        left.Children.Add(_output);
        left.Children.Add(_status);

        var right = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,2*,3*"),
        }.Sized(Grid.MarginProperty, m => new Thickness(m.SpacingMedium, 0, 0, 0));

        _search.PlaceholderText = _texts["search"];
        _search.TextChanged += (_, _) => Reload();

        _topics.SelectionChanged += (_, _) => ShowDetail();
        _topics.DoubleTapped += (_, _) => InsertTopic();
        _topics.Classes.Add("compact");

        _detail.MinHeight = 240;

        Grid.SetRow(guide, 0);
        Grid.SetRow(_search, 1);
        Grid.SetRow(_topics, 2);
        Grid.SetRow(_detail, 3);

        right.Children.Add(guide);
        right.Children.Add(_search);
        right.Children.Add(_topics);
        right.Children.Add(_detail);

        _search.Sized(TextBox.MarginProperty, m => new Thickness(0, m.SpacingSmall));
        _topics.Sized(ListBox.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall));

        var layout = _library is null
            ? new Grid().SizedColumns("*,320")
            : new Grid().SizedColumns("240,*,320");

        if (_library is not null)
        {
            var library = BuildLibrary();
            Grid.SetColumn(library, 0);
            layout.Children.Add(library);
        }

        Grid.SetColumn(left, _library is null ? 0 : 1);
        Grid.SetColumn(right, _library is null ? 1 : 2);

        layout.Children.Add(left);
        layout.Children.Add(right);

        ApplyLanguage();

        return layout;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        if (_library is null || _open is not null || _stored.Count == 0) return;

        var wanted = OpenMacro is null ? -1 : _stored.ToList().FindIndex(macro => string.Equals(macro.Name, OpenMacro, StringComparison.OrdinalIgnoreCase));

        _macros.SelectedIndex = Math.Max(0, wanted);
    }

    private Control BuildLibrary()
    {
        var caption = new TextBlock
        {
            Text = _texts["macros"].ToUpperInvariant(),
            LetterSpacing = 0.6,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSizeTiny)
            .Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall / 2))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        _macros.Classes.Add("compact");
        _macros.Sized(ListBox.FontSizeProperty, m => m.FontSizeSmall);
        _macros.SelectionChanged += (_, _) =>
        {
            DisarmDelete();
            SwitchToSelected();
        };

        var actions = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*,*"),
        }.Sized(Grid.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));

        var buttons = new[]
        {
            Button(_texts["newMacro"], () => _ = LeaveCodeAsync(NewMacro)),
            Button(_texts["duplicate"], () => _ = LeaveCodeAsync(Duplicate)),
            Button(_texts["delete"], Delete),
        };
        _deleteButton = buttons[2];
        _besideDelete = buttons[..2];

        for (var index = 0; index < buttons.Length; index++)
        {
            buttons[index].Sized(Avalonia.Controls.Button.PaddingProperty, m => new Thickness(m.SpacingSmall, m.SpacingSmall / 2));
            buttons[index].Sized(Avalonia.Controls.Button.FontSizeProperty, m => m.FontSizeSmall);
            buttons[index].HorizontalAlignment = HorizontalAlignment.Stretch;
            buttons[index].HorizontalContentAlignment = HorizontalAlignment.Center;
            buttons[index].Sized(Avalonia.Controls.Button.MarginProperty, m => new Thickness(index == 0 ? 0 : m.SpacingSmall / 2, 0, 0, 0));
            Grid.SetColumn(buttons[index], index);
            actions.Children.Add(buttons[index]);
        }

        var column = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
        }.Sized(Grid.MarginProperty, m => new Thickness(0, 0, m.SpacingMedium, 0));

        _empty.Text = _texts["empty"];
        _empty.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _empty.TextWrapping = TextWrapping.Wrap;
        _empty.Sized(TextBlock.MarginProperty, m => new Thickness(m.SpacingMedium));
        _empty.VerticalAlignment = VerticalAlignment.Top;
        _empty.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        Grid.SetRow(caption, 0);
        Grid.SetRow(_macros, 1);
        Grid.SetRow(_empty, 1);
        Grid.SetRow(actions, 2);

        column.Children.Add(caption);
        column.Children.Add(_macros);
        column.Children.Add(_empty);
        column.Children.Add(actions);

        return column;
    }

    private void ReloadMacros()
    {
        if (_library is null) return;

        _stored = _library.All;

        _switching = true;
        _macros.ItemsSource = _stored.Select(macro => macro.Name).ToList();
        _macros.SelectedIndex = _open is null
            ? -1
            : _stored.Select((macro, index) => (macro, index))
                .Where(pair => string.Equals(pair.macro.Name, _open, StringComparison.OrdinalIgnoreCase))
                .Select(pair => pair.index)
                .DefaultIfEmpty(-1)
                .First();
        _switching = false;

        _empty.IsVisible = _stored.Count == 0;
    }

    public bool HasUnsavedCode
    {
        get
        {
            if (_library is null || _unsaved is null || _abandoned) return false;
            if (_saved is { } saved) return saved != Edited();
            return !string.IsNullOrWhiteSpace(_editor.Text) && !Samples.Values.Contains(_editor.Text);
        }
    }

    private DocumentMacro Edited() => new((_name.Text ?? string.Empty).Trim(), Language(), _editor.Text);

    public bool HasUnsavedWork => HasUnsavedCode;

    public Task<bool> ResolveUnsavedWorkAsync() => ResolvedAsync(abandon: true);

    private async Task LeaveCodeAsync(Action leave)
    {
        if (_asking) return;
        if (await ResolvedAsync(abandon: false).ConfigureAwait(true)) leave();
        else ReloadMacros();
    }

    private async Task<bool> ResolvedAsync(bool abandon)
    {
        if (!HasUnsavedCode || _unsaved is null) return true;
        if (_asking) return false;
        _asking = true;
        try
        {
            var name = Edited().Name is { Length: > 0 } typed ? typed : _open ?? _texts["untitled"];
            var decision = await _unsaved.AskAsync(name).ConfigureAwait(true);
            if (decision == UnsavedMacroDecision.Discard) _abandoned |= abandon;
            return decision == UnsavedMacroDecision.Discard || decision == UnsavedMacroDecision.Save && Save();
        }
        finally
        {
            _asking = false;
        }
    }

    private void Finish()
    {
        _abandoned = true;
        Completed?.Invoke(this, null);
    }

    private void SwitchToSelected()
    {
        if (_switching || _library is null) return;
        if (_macros.SelectedIndex < 0 || _macros.SelectedIndex >= _stored.Count) return;

        var wanted = _stored[_macros.SelectedIndex].Name;
        _ = LeaveCodeAsync(() =>
        {
            _open = wanted;
            ReloadMacros();
            OpenSelected();
        });
    }

    private void OpenSelected()
    {
        if (_library is null || _macros.SelectedIndex < 0 || _macros.SelectedIndex >= _stored.Count) return;

        var macro = _stored[_macros.SelectedIndex];

        _open = macro.Name;
        _name.Text = macro.Name;
        _editor.Text = macro.Source;
        _language.SelectedIndex = IndexOf(macro.Language);
        _saved = Edited();
    }

    private int IndexOf(MacroLanguage language)
    {
        var wanted = language == MacroLanguage.Python ? ScriptLanguage.Python : ScriptLanguage.JavaScript;

        var index = _engines.Select((engine, position) => (engine, position))
            .Where(pair => pair.engine.Language == wanted)
            .Select(pair => pair.position)
            .DefaultIfEmpty(0)
            .First();

        return index;
    }

    private MacroLanguage Language() =>
        Engine.Language == ScriptLanguage.Python ? MacroLanguage.Python : MacroLanguage.JavaScript;

    private bool Save()
    {
        if (_library is null) return false;

        var name = (_name.Text ?? string.Empty).Trim();

        if (name.Length == 0)
        {
            _status.Text = _texts["unnamed"];
            return false;
        }

        var macro = Edited();
        if (_open is not null && !string.Equals(_open, name, StringComparison.OrdinalIgnoreCase)) _library.Rename(_open, macro);
        else _library.Store(macro);

        _open = name;
        _saved = macro;

        ReloadMacros();

        _status.Text = string.Format(
            System.Globalization.CultureInfo.CurrentCulture, _texts["saved"], name);
        return true;
    }

    private void NewMacro()
    {
        if (_library is null) return;

        _open = null;
        _saved = null;
        _name.Text = Available(_texts["untitled"]);
        _editor.Text = string.Empty;

        _switching = true;
        _macros.SelectedIndex = -1;
        _switching = false;

        _name.Focus();
    }

    private void Duplicate()
    {
        if (_library is null || _macros.SelectedIndex < 0 || _macros.SelectedIndex >= _stored.Count) return;

        var source = _stored[_macros.SelectedIndex];
        var copy = Available(source.Name);

        _library.Store(source with { Name = copy });

        _open = copy;

        ReloadMacros();
        OpenSelected();
    }

    private void Delete()
    {
        if (_library is null || _macros.SelectedIndex < 0 || _macros.SelectedIndex >= _stored.Count) return;

        var gone = _stored[_macros.SelectedIndex].Name;
        if (!string.Equals(_deleteArmed, gone, StringComparison.Ordinal))
        {
            _deleteArmed = gone;
            ShowDelete(_texts["deleteConfirm"], alone: true);
            _status.Text = string.Format(System.Globalization.CultureInfo.CurrentCulture, _texts["deleteQuestion"], gone);
            return;
        }

        DisarmDelete();
        _library.Remove(gone);

        _open = null;
        _saved = null;
        _name.Text = string.Empty;
        _editor.Text = string.Empty;

        ReloadMacros();

        _status.Text = string.Format(
            System.Globalization.CultureInfo.CurrentCulture, _texts["deleted"], gone);
    }

    private void DisarmDelete()
    {
        _deleteArmed = null;
        ShowDelete(_texts["delete"], alone: false);
    }

    private void ShowDelete(string label, bool alone)
    {
        if (_deleteButton is null) return;
        _deleteButton.Content = label;
        Grid.SetColumn(_deleteButton, alone ? 0 : 2);
        Grid.SetColumnSpan(_deleteButton, alone ? 3 : 1);
        foreach (var button in _besideDelete) button.IsVisible = !alone;
    }

    private string Available(string wanted)
    {
        if (_library is null) return wanted;

        if (_library.Find(wanted) is null) return wanted;

        for (var index = 2; ; index++)
        {
            var candidate = $"{wanted} {index}";
            if (_library.Find(candidate) is null) return candidate;
        }
    }

    private Button Button(string label, Action run)
    {
        var button = new Button
        {
            Content = label,
        }.Sized(Avalonia.Controls.Button.PaddingProperty, m => new Thickness(m.SpacingLarge, m.SpacingSmall));

        button.Click += (_, _) => run();

        return button;
    }

    private void ApplyLanguage()
    {
        if (Samples.Values.Contains(_editor.Text) && Samples.TryGetValue(Engine.Language, out var sample))
            _editor.Text = sample;

        _editor.SyntaxHighlighting = null;
        if (_colorizer is not null) _editor.TextArea.TextView.LineTransformers.Remove(_colorizer);
        _colorizer = new ThemedHighlightingColorizer(
            HighlightingManager.Instance.GetDefinition(Engine.Language == ScriptLanguage.Python ? "Python" : "JavaScript"),
            SyntaxBrush);
        _editor.TextArea.TextView.LineTransformers.Insert(0, _colorizer);

        _status.Text = string.Format(
            System.Globalization.CultureInfo.CurrentCulture,
            Engine.IsSandboxed ? _texts["runtime"] : _texts["runtimeUnsandboxed"], Engine.DisplayName, Engine.RuntimeVersion);

        _writeButton?.Refresh();
    }

    private IBrush? SyntaxBrush(string role) => this.FindResource(role switch
    {
        "comment" => Palette.Keys.TextSecondary,
        "text" => Palette.Keys.Danger,
        "number" => Palette.Keys.Success,
        "function" => Palette.Keys.Info,
        _ => "PulseAccentText",
    }) as IBrush;

    private void OnTextEntered(object? sender, TextInputEventArgs e)
    {
        if (e.Text is "." or "(") ShowCompletion();
        else if (_completion is not null && e.Text is " " or ";" or ")") _completion.Close();
    }

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space || !e.KeyModifiers.HasFlag(KeyModifiers.Control)) return;

        ShowCompletion();
        e.Handled = true;
    }

    private void ShowCompletion()
    {
        var caret = _editor.TextArea.Caret;

        var items = Engine.Complete(
            _editor.Text,
            new ScriptPosition(caret.Line, caret.Column),
            _api,
            Module);

        if (items.Count == 0) return;

        _completion?.Close();

        var window = new CompletionWindow(_editor.TextArea)
        {
            CloseAutomatically = true,
            MaxHeight = 260,
            StartOffset = WordStart(_editor.Text, _editor.CaretOffset),
        };

        foreach (var item in items.OrderByDescending(item => item.IsApiSymbol).ThenBy(item => item.Label, StringComparer.Ordinal))
            window.CompletionList.CompletionData.Add(new ScriptCompletionData(item, _texts.GetValueOrDefault("diagnostic") ?? string.Empty));

        window.Closed += (_, _) => _completion = null;

        _completion = window;

        window.Show();
    }

    private int WordStart(string text, int offset)
    {
        var start = Math.Clamp(offset, 0, text.Length);
        while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '_' or '$')) start--;
        return start;
    }

    private void Reload()
    {
        _shown = _documentation.Search(Module, _search.Text ?? string.Empty);

        _topics.ItemsSource = _shown.Select((topic, index) => _detail.TopicItem(_shown, index)).ToList();
        _topics.Sized(ListBox.FontSizeProperty, m => m.FontSizeSmall);

        if (_shown.Count > 0) _topics.SelectedIndex = 0;
        else _detail.ShowEmpty(_texts["noTopic"]);
    }

    private void ShowDetail()
    {
        if (_topics.SelectedIndex < 0 || _topics.SelectedIndex >= _shown.Count) return;

        _detail.Show(_shown[_topics.SelectedIndex]);
    }

    private void ShowGuide()
    {
        _topics.SelectedIndex = -1;
        _detail.ShowGuide();
    }

    private void InsertTopic()
    {
        if (_topics.SelectedIndex < 0 || _topics.SelectedIndex >= _shown.Count) return;

        var topic = _shown[_topics.SelectedIndex];

        _editor.Document.Insert(_editor.CaretOffset, topic.Insert);
        _editor.Focus();
    }

    private void Analyze()
    {
        var problems = Engine.Analyze(_editor.Text);

        _output.Text = problems.Count == 0
            ? _texts["noProblems"]
            : string.Join('\n', problems.Select(Describe));
    }

    private string Describe(ScriptDiagnostic diagnostic)
    {
        var message = diagnostic.Describe(_texts.GetValueOrDefault);

        return diagnostic.Start.Line > 0 ? $"{diagnostic.Start.Line}:{diagnostic.Start.Column}  {message}" : message;
    }

    private bool _running;

    private Button? _run;

    private readonly TextBlock _runLabel = new() { HorizontalAlignment = HorizontalAlignment.Center };

    private readonly TextBlock _stopLabel = new() { HorizontalAlignment = HorizontalAlignment.Center };

    private CancellationTokenSource? _stop;

    private async Task RunAsync()
    {
        if (_running)
        {
            _stop?.Cancel();
            return;
        }

        _running = true;
        using var stop = new CancellationTokenSource();
        _stop = stop;
        ShowStop(true);

        try
        {
            await RunOnceAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _output.Text = ex.Message;
        }
        finally
        {
            _running = false;
            _stop = null;
            ShowStop(false);
        }
    }

    private void ShowStop(bool stopping)
    {
        _runLabel.Opacity = stopping ? 0 : 1;
        _stopLabel.Opacity = stopping ? 1 : 0;
        if (_run is not null) Avalonia.Automation.AutomationProperties.SetName(_run, stopping ? _texts["stop"] : _texts["run"]);
    }

    private async Task RunOnceAsync()
    {
        var engine = Engine;
        var transcript = new ScriptTranscript();
        var context = _contexts(engine, _editor.Text) with { OnOutput = transcript.Add };

        _output.Text = _texts["running"];
        _status.Text = _texts["running"];

        ScriptResult result;

        using (_scriptOutput.Capture(transcript.Add))
        using (_runScope?.Invoke())
            result = await engine.ExecuteAsync(_editor.Text, context, _stop?.Token ?? CancellationToken.None).ConfigureAwait(true);

        List<string> shown = [.. transcript.Lines];
        if (transcript.Truncated) shown.Add(_texts["outputTruncated"]);

        shown.AddRange(result.Diagnostics.Select(Describe));

        if (result.Value is { } value) shown.Add(value.ToString() ?? string.Empty);

        _output.Text = shown.Count == 0 ? _texts["noOutput"] : string.Join('\n', shown);

        _status.Text = string.Format(
            System.Globalization.CultureInfo.CurrentCulture,
            result.Succeeded ? _texts["done"] : _texts["failed"],
            result.Elapsed.TotalMilliseconds);
    }

    public void Perform(PulseOffice.UI.Controls.Text.TextEditingAction action)
    {
        switch (action)
        {
            case PulseOffice.UI.Controls.Text.TextEditingAction.SelectAll: _editor.SelectAll(); break;
            case PulseOffice.UI.Controls.Text.TextEditingAction.Copy: _editor.Copy(); break;
            case PulseOffice.UI.Controls.Text.TextEditingAction.Cut: _editor.Cut(); break;
            case PulseOffice.UI.Controls.Text.TextEditingAction.Paste: _editor.Paste(); break;
            case PulseOffice.UI.Controls.Text.TextEditingAction.Undo: _editor.Undo(); break;
            case PulseOffice.UI.Controls.Text.TextEditingAction.Redo: _editor.Redo(); break;
        }
    }
}

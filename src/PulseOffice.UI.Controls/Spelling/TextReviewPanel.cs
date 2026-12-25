using PulseOffice.Foundation.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Text;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Spelling;

public sealed class TextReviewPanel : UserControl
{
    private readonly SearchFolding _folding = new();

    private readonly ITextReviewSession _session;
    private readonly ITextDecorationFactory _decorations;
    private readonly ITextCatalog _texts;
    private readonly IIconCatalog _icons;
    private readonly ContentControl _body = new();

    private readonly Action? _openDictionaries;

    public TextReviewPanel(ITextReviewSession session, ITextCatalog texts, IIconCatalog icons, Action? openDictionaries = null, ITextDecorationFactory? decorations = null)
    {
        _decorations = decorations ?? new TextDecorationFactory();
        _openDictionaries = openDictionaries;
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _icons = icons ?? throw new ArgumentNullException(nameof(icons));
        Content = new ScrollViewer { Content = _body, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Rebuild();
    }

    public ListBox? Suggestions { get; private set; }

    public TextBox? Custom { get; private set; }

    public ListBox? Languages { get; private set; }

    public PanelSearchBox? LanguageSearch { get; private set; }

    public IReadOnlyDictionary<string, Button> Actions => _actions;

    private readonly Dictionary<string, Button> _actions = [];

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _session.IsDisplayed = true;
        _session.Changed -= OnChanged;
        _session.Changed += OnChanged;
        Rebuild();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _session.Changed -= OnChanged;
        _session.IsDisplayed = false;
        _session.Dismiss();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && _session.Pending is not null)
        {
            _session.Dismiss();
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        var answered = _shown is not null && _session.Pending is null && IsKeyboardFocusWithin;
        Rebuild();
        if (answered) Avalonia.Threading.Dispatcher.UIThread.Post(ReturnFocusToDocument, Avalonia.Threading.DispatcherPriority.Background);
    }

    private void ReturnFocusToDocument()
    {
        if (TopLevel.GetTopLevel(this) is not { } top || _session.Pending is not null) return;
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(top)
            .OfType<PulseOffice.UI.Controls.Services.IDocumentFocusTarget>()
            .FirstOrDefault(candidate => candidate is Visual { IsEffectivelyVisible: true })
            ?.FocusDocument();
    }

    private TextReviewRequest? _shown;

    private void Rebuild()
    {
        _actions.Clear();
        Suggestions = null;
        Notice = null;
        Custom = null;
        Languages = null;
        LanguageSearch = null;

        _shown = _session.Pending;
        Control content = _session.Pending switch
        {
            SpellingReviewRequest spelling => Spelling(spelling),
            ThesaurusReviewRequest thesaurus => Thesaurus(thesaurus),
            LanguageReviewRequest language => Language(language),
            MissingDictionariesRequest => MissingDictionaries(),
            _ => Idle(),
        };
        if (!_session.Invalidated)
        {
            _body.Content = content;
            return;
        }

        Notice = new TextBlock
        {
            Text = _texts[_session.Pending is null ? "textReview.changed.cancelled" : "textReview.changed.recheck"],
            TextWrapping = TextWrapping.Wrap,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Sized(TextBlock.MarginProperty, m => new Thickness(m.SpacingMedium, m.SpacingMedium, m.SpacingMedium, 0))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.Warning);
        var stack = new StackPanel();
        stack.Children.Add(Notice);
        stack.Children.Add(content);
        _body.Content = stack;
    }

    public TextBlock? Notice { get; private set; }

    private Control MissingDictionaries()
    {
        var parts = new List<Control> { Heading(_texts["textReview.noDictionaries.title"]), Secondary(_texts["textReview.noDictionaries"]) };
        if (_openDictionaries is { } open)
        {
            var button = new Button { Content = _texts["command.shell.tools.dictionaries.title"], HorizontalAlignment = HorizontalAlignment.Left };
            button.Classes.Add("dialogPrimary");
            button.Click += (_, _) =>
            {
                _session.Dismiss();
                open();
            };
            _actions["dictionaries"] = button;
            parts.Add(button);
        }

        return Stack([.. parts]);
    }

    private Control Idle() => Stack(
        Heading(_texts["textReview.idle.title"]),
        Secondary(_texts["textReview.idle"]));

    private Control Spelling(SpellingReviewRequest request)
    {
        var finding = request.Finding;
        var grammar = finding.Rule is not null;

        var word = new TextBlock
        {
            Text = finding.Word.Trim(),
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            TextDecorations = _decorations.Underline(),
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 4);
        word.Themed(TextBlock.ForegroundProperty, grammar ? Palette.Keys.Info : Palette.Keys.Danger);
        AutomationProperties.SetName(word, finding.Word);

        var card = new Border
        {
            BorderThickness = new Thickness(1),
            Child = Stack(
                Secondary(grammar ? _texts[$"grammar.rule.{finding.Rule}"] : _texts["textReview.notInDictionary"]),
                word,
                Secondary(finding.Where)),
        }
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft)).Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken)
            .Themed(Border.BorderBrushProperty, Palette.Keys.Border);

        var suggestions = new ListBox
        {
            ItemsSource = finding.Suggestions,
            MaxHeight = 220,
            SelectedIndex = finding.Suggestions.Count > 0 ? 0 : -1,
        };
        AutomationProperties.SetName(suggestions, _texts["spelling.prompt.suggestions"]);
        suggestions.DoubleTapped += (_, _) => Spell(SpellingDecision.Replace, grammar);
        suggestions.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            Spell(SpellingDecision.Replace, grammar);
            e.Handled = true;
        };
        Suggestions = suggestions;

        Custom = new TextBox { PlaceholderText = _texts["spelling.prompt.custom.placeholder"] };
        AutomationProperties.SetName(Custom, _texts["spelling.prompt.custom"]);
        Custom.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            Spell(SpellingDecision.Replace, grammar);
            e.Handled = true;
        };

        var pairs = new List<(Button Left, Button? Right)>
        {
            (Action("replace", "spelling.prompt.replace", () => Spell(SpellingDecision.Replace, grammar), primary: true),
                Action("ignore", "spelling.prompt.ignore", () => Spell(SpellingDecision.Ignore, grammar))),
            (Action("replaceAll", "spelling.prompt.replaceall", () => Spell(SpellingDecision.ReplaceAll, grammar)),
                Action("ignoreAll", "spelling.prompt.ignoreall", () => Spell(SpellingDecision.IgnoreAll, grammar))),
        };
        var learn = grammar ? null : Action("learn", "spelling.prompt.learn", () => Spell(SpellingDecision.Learn, grammar));
        var language = finding.OffersLanguage
            ? Action("language", "spelling.prompt.language", () => _session.Answer(new SpellingAnswer(SpellingDecision.Language)))
            : null;
        if ((language ?? learn) is { } lead) pairs.Add((lead, language is null ? null : learn));
        var buttons = Paired(pairs);

        var list = finding.Suggestions.Count > 0
            ? (Control)new PanelListFrame(suggestions)
            : Secondary(_texts["spelling.prompt.noSuggestions"]);

        var focus = finding.Suggestions.Count > 0 ? (Control)suggestions : Custom;
        focus.AttachedToVisualTree += (_, _) => focus.Focus();

        return Stack(
            Heading(_texts[request.TitleKey]),
            card,
            Caption(_texts["spelling.prompt.suggestions"]),
            list,
            Custom,
            buttons,
            Action("stop", "textReview.stop", () => _session.Answer(new SpellingAnswer(SpellingDecision.Stop))));
    }

    private void Spell(SpellingDecision decision, bool grammar)
    {
        if (_session.Pending is not SpellingReviewRequest request) return;

        var typed = Custom?.Text?.Trim() ?? string.Empty;
        var suggestion = Suggestions?.SelectedItem as string ?? string.Empty;
        var replacement = typed.Length > 0 ? typed : suggestion;

        if (decision is SpellingDecision.Replace or SpellingDecision.ReplaceAll && replacement.Length == 0 && !grammar)
            decision = SpellingDecision.Ignore;

        _ = request;
        _session.Answer(new SpellingAnswer(decision, replacement));
    }

    private Control Thesaurus(ThesaurusReviewRequest request)
    {
        var list = new ListBox { MaxHeight = 360 };
        AutomationProperties.SetName(list, _texts["thesaurus.synonyms"]);
        var entries = new List<ThesaurusChoice?>();

        foreach (var group in request.Choices.GroupBy(choice => choice.PartOfSpeech))
        {
            if (group.Key.Length > 0)
            {
                list.Items.Add(new ListBoxItem
                {
                    Content = Caption(group.Key),
                    IsEnabled = false,
                    Focusable = false,
                });
                entries.Add(null);
            }

            foreach (var choice in group)
            {
                list.Items.Add(new ListBoxItem { Content = ThesaurusEntry(choice) });
                entries.Add(choice);
            }
        }

        list.SelectedIndex = entries.FindIndex(entry => entry is not null);
        Suggestions = list;

        void Choose()
        {
            if (list.SelectedIndex >= 0 && entries[list.SelectedIndex] is { } chosen) _session.Answer(chosen.Synonym);
        }

        list.DoubleTapped += (_, _) => Choose();
        list.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            Choose();
            e.Handled = true;
        };
        list.AttachedToVisualTree += (_, _) => list.Focus();

        var word = new TextBlock { Text = request.Word, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 4);

        return Stack(
            Heading(_texts[request.TitleKey]),
            word,
            Caption(_texts["thesaurus.synonyms"]),
            new PanelListFrame(list),
            Row(Action("apply", "textReview.replace", Choose, primary: true), Action("cancel", "prompt.cancel", _session.Dismiss)));
    }

    private Control ThesaurusEntry(ThesaurusChoice choice)
    {
        if (choice.Note.Length == 0) return new TextBlock { Text = choice.Synonym };
        var note = Secondary(choice.Note);
        note.TextWrapping = TextWrapping.NoWrap;
        note.VerticalAlignment = VerticalAlignment.Center;
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { new TextBlock { Text = choice.Synonym, VerticalAlignment = VerticalAlignment.Center }, note },
        };
    }

    private Control Language(LanguageReviewRequest request)
    {
        var list = new ListBox { MaxHeight = 360 };
        AutomationProperties.SetName(list, _texts["spelling.language"]);
        var search = new PanelSearchBox(_icons, _texts["textReview.language.search"]);
        var shown = new List<int>();

        void Fill()
        {
            var query = search.Text.Trim();
            var wanted = _folding.Query(query);
            list.Items.Clear();
            shown.Clear();
            for (var index = 0; index < request.Choices.Count; index++)
            {
                var choice = request.Choices[index];
                if (query.Length > 0
                    && !wanted.Finds(choice.Name)
                    && !choice.Code.Contains(query, StringComparison.OrdinalIgnoreCase)) continue;

                shown.Add(index);
                list.Items.Add(new ListBoxItem { Content = LanguageRow(choice) });
            }

            list.SelectedIndex = Math.Max(shown.IndexOf(request.Current), shown.Count > 0 ? 0 : -1);
        }

        void Choose()
        {
            if (list.SelectedIndex >= 0 && list.SelectedIndex < shown.Count) _session.Answer(shown[list.SelectedIndex]);
        }

        search.TextChanged += (_, _) => Fill();
        search.Descend += (_, _) => list.Focus();
        search.Submitted += (_, _) => Choose();
        list.DoubleTapped += (_, _) => Choose();
        list.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            Choose();
            e.Handled = true;
        };
        Fill();
        Languages = list;
        LanguageSearch = search;
        search.Loaded += (_, _) => search.FocusQuery();

        return Stack(
            Heading(_texts[request.TitleKey]),
            search,
            new PanelListFrame(list),
            Row(Action("apply", "textReview.apply", Choose, primary: true), Action("cancel", "prompt.cancel", _session.Dismiss)));
    }

    private Control LanguageRow(DictionaryLanguage choice)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(new TextBlock { Text = choice.Name, TextTrimming = TextTrimming.CharacterEllipsis });
        var code = new Border
        {
            Padding = new Thickness(5, 0),
            CornerRadius = new CornerRadius(4),
            Child = new TextBlock { Text = choice.Code }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
        }.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);
        Grid.SetColumn(code, 1);
        grid.Children.Add(code);
        ToolTip.SetTip(grid, choice.Name);
        AutomationProperties.SetName(grid, $"{choice.Name} ({choice.Code})");
        return grid;
    }

    private Grid Paired(IReadOnlyList<(Button Left, Button? Right)> pairs)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = [.. pairs.Select(_ => new RowDefinition(GridLength.Auto))],
        }
            .Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium)
            .Sized(Grid.RowSpacingProperty, m => m.SpacingMedium);
        for (var row = 0; row < pairs.Count; row++)
        {
            var (left, right) = pairs[row];
            Grid.SetRow(left, row);
            grid.Children.Add(left);
            if (right is null)
            {
                Grid.SetColumnSpan(left, 2);
                continue;
            }

            Grid.SetRow(right, row);
            Grid.SetColumn(right, 1);
            grid.Children.Add(right);
        }

        return grid;
    }

    private Button Action(string key, string textKey, Action run, bool primary = false)
    {
        var button = new Button
        {
            Content = new TextBlock { Text = _texts[textKey], TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        }.Sized(Button.MinHeightProperty, m => m.ControlHeight);
        AutomationProperties.SetName(button, _texts[textKey]);
        button.Classes.Add(primary ? "dialogPrimary" : "dialogQuiet");
        button.Click += (_, _) => run();
        _actions[key] = button;
        return button;
    }

    private Control Row(Control left, Control right)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,8,*") };
        Grid.SetColumn(right, 2);
        grid.Children.Add(left);
        grid.Children.Add(right);
        return grid;
    }

    private StackPanel Stack(params Control[] children)
    {
        var stack = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
        foreach (var child in children) stack.Children.Add(child);
        return stack;
    }

    private TextBlock Heading(string text) =>
        new TextBlock { Text = text.TrimEnd('…'), FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1);

    private TextBlock Caption(string text) =>
        new TextBlock { Text = HeadingCase.Capitals(text), FontWeight = FontWeight.SemiBold, LetterSpacing = 0.5 }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    private TextBlock Secondary(string text) =>
        new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
}

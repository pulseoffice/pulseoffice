using PulseOffice.Foundation.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using AvaloniaEdit;
using PulseOffice.Formulas;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Formulas.Editor;

public sealed class FormulaEditorView : UserControl, IDialogContent, IDialogFooterOwner, IDialogInitialFocus, PulseOffice.UI.Controls.Text.ITextEditingTarget
{
    private readonly SearchFolding _folding = new();

    private readonly IFormulaParser _parser;
    private readonly IFormulaDiagnostics _diagnostics;
    private readonly IFormulaCatalog _catalog;
    private readonly IFormulaVocabulary _vocabulary = FormulaVocabulary.Default;
    private readonly IReadOnlyDictionary<string, string> _texts;

    private readonly TextEditor _editor = new();
    private readonly FormulaPreview _preview = new();
    private readonly TextBlock _status = new();
    private readonly TextBox _search = new();
    private readonly ListBox _entries = new();
    private readonly FormulaDocumentationPanel _detail;
    private readonly WrapPanel _palette = new();
    private readonly WrapPanel _categories = new() { ItemSpacing = 2, LineSpacing = 2 };

    private IReadOnlyList<FormulaEntry> _shown = [];
    private ParsedFormula _parsed;
    private string _category;
    private bool _syncing;

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; private set; }

    public Avalonia.Input.InputElement? InitialFocus => _editor.TextArea;

    public FormulaEditorView(
        string expression,
        IReadOnlyDictionary<string, string> texts,
        IFormulaCatalog? catalog = null,
        IFormulaDiagnostics? diagnostics = null,
        IFormulaParser? parser = null)
    {
        _parser = parser ?? new FormulaParser();
        _diagnostics = diagnostics ?? new FormulaDiagnostics();
        _catalog = catalog ?? new FormulaCatalog();
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _detail = new FormulaDocumentationPanel(_texts);
        _parsed = _parser.ParseWithSpans(expression ?? string.Empty);
        _category = _catalog.Categories[0];

        Content = Build(expression ?? string.Empty);

        ShowCategory(_category);
        Reload();
        Refresh();
    }

    private Control Build(string expression)
    {
        _editor.Text = expression;
        _editor.ShowLineNumbers = true;
        _editor.WordWrap = true;
        _editor.HoldsCode();
        _editor.FontFamily = new FontFamily("Menlo, Consolas, monospace");
        _editor.Sized(TextEditor.FontSizeProperty, m => m.FontSize + 1);
        _editor.Options.AllowScrollBelowDocument = false;
        _editor.Options.HighlightCurrentLine = true;
        _editor.TextArea.TextView.LineTransformers.Add(new FormulaColorizer(_vocabulary, BrushFor));
        _editor.TextArea.AddHandler(KeyDownEvent, OnEditorKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _editor.TextChanged += (_, _) => Refresh();
        _editor.TextArea.Caret.PositionChanged += (_, _) => SyncFromCaret();

        _preview.NodePicked += (_, node) => SyncFromPreview(node);
        _preview.MinHeight = 170;

        _status.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Sized(TextBlock.MarginProperty, m => new Thickness(2, m.SpacingSmall, 0, 0));

        Footer = new DialogFooter()
            .WithCancel(_texts["cancel"], () => Completed?.Invoke(this, null))
            .WithAction(_texts["guide"], ShowGuide)
            .WithAction(_texts["confirm"], () => Completed?.Invoke(this, _editor.Text ?? string.Empty), primary: true);

        var left = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,*,Auto") };

        var paletteFrame = Surface(new ScrollViewer
        {
            Content = _palette,
            MaxHeight = 92,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        });

        _palette.ItemSpacing = 4;
        _palette.LineSpacing = 4;

        var editorFrame = Surface(_editor);
        editorFrame.MinHeight = 96;
        editorFrame.MaxHeight = 170;

        var previewFrame = Surface(_preview);

        var sourceLabel = Caption(_texts["source"]);
        Avalonia.Automation.AutomationProperties.SetName(_editor.TextArea, _texts["source"]);
        Avalonia.Automation.AutomationProperties.SetControlTypeOverride(_editor.TextArea, Avalonia.Automation.Peers.AutomationControlType.Edit);
        var previewLabel = Caption(_texts["preview"]);

        Grid.SetRow(_categories, 0);
        Grid.SetRow(paletteFrame, 1);
        Grid.SetRow(sourceLabel, 2);
        Grid.SetRow(editorFrame, 3);
        Grid.SetRow(previewLabel, 4);
        Grid.SetRow(previewFrame, 5);
        Grid.SetRow(_status, 6);

        left.Children.Add(_categories);
        left.Children.Add(paletteFrame);
        left.Children.Add(sourceLabel);
        left.Children.Add(editorFrame);
        left.Children.Add(previewLabel);
        left.Children.Add(previewFrame);
        left.Children.Add(_status);

        foreach (var category in _catalog.Categories)
        {
            var name = category;

            var tab = new ToggleButton
            {
                Content = _texts[$"category.{category}"],
            }
                .Sized(ToggleButton.FontSizeProperty, m => m.FontSizeSmall)
                .Sized(ToggleButton.PaddingProperty, m => new Thickness(m.SpacingMedium, 3));

            tab.Click += (_, _) => ShowCategory(name);
            tab.Tag = name;

            _categories.Children.Add(tab);
        }

        var right = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,2*,3*"),
        }.Sized(Grid.MarginProperty, m => new Thickness(m.SpacingMedium, 0, 0, 0));

        _search.PlaceholderText = _texts["search"];
        Avalonia.Automation.AutomationProperties.SetName(_search, _texts["search"]);
        _search.TextChanged += (_, _) => Reload();
        _search.Sized(TextBox.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall));

        _entries.Classes.Add("compact");
        _entries.SelectionChanged += (_, _) => ShowDetail();
        _entries.DoubleTapped += (_, _) => InsertSelected();
        _entries.ItemTemplate = new FuncDataTemplate<FormulaEntry>((entry, _) => entry is null ? null : EntryRow(entry));
        var entries = new PanelListFrame(_entries).Sized(PanelListFrame.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall));

        Grid.SetRow(_search, 0);
        Grid.SetRow(entries, 1);
        Grid.SetRow(_detail, 2);

        right.Children.Add(_search);
        right.Children.Add(entries);
        right.Children.Add(_detail);

        var layout = new Grid().SizedColumns("*,300");

        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 1);

        layout.Children.Add(left);
        layout.Children.Add(right);

        _detail.ShowGuide();

        return layout;
    }

    private void OnEditorKeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key != Avalonia.Input.Key.Tab) return;
        e.Handled = true;
        if (e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control))
        {
            _editor.TextArea.PerformTextInput(_editor.Options.IndentationString);
            return;
        }
        var stops = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(this).OfType<Avalonia.Input.InputElement>()
            .Where(element => ReferenceEquals(element, _editor.TextArea) || element.Focusable && element.IsTabStop && element.IsEffectivelyVisible && element.IsEffectivelyEnabled
                && !_editor.IsVisualAncestorOf(element) && element is not ScrollViewer)
            .ToList();
        var index = stops.IndexOf(_editor.TextArea);
        if (index < 0 || stops.Count < 2) return;
        var step = e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Shift) ? -1 : 1;
        stops[(index + step + stops.Count) % stops.Count].Focus(Avalonia.Input.NavigationMethod.Tab);
    }

    private Border Surface(Control child)
    {
        var frame = new Border
        {
            Child = child,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(2),
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));

        frame.Themed(Border.BackgroundProperty, Palette.Keys.Surface);
        frame.Themed(Border.BorderBrushProperty, Palette.Keys.Border);

        return frame;
    }

    private Control Caption(string text) => new TextBlock
    {
        Text = text,
    }
        .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
        .Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 2))
        .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    private IBrush BrushFor(string role)
    {
        var key = role switch
        {
            "construct" or "large" => "PulseAccentText",
            "function" => Palette.Keys.Info,
            "symbol" => Palette.Keys.Warning,
            "number" => Palette.Keys.Success,
            "text" => Palette.Keys.Danger,

            _ => Palette.Keys.TextSecondary,
        };

        return this.FindResource(key) as IBrush ?? Brushes.Gray;
    }

    private void ShowCategory(string category)
    {
        _category = category;
        _palette.Children.Clear();

        foreach (var child in _categories.Children.OfType<ToggleButton>())
            child.IsChecked = (child.Tag as string) == category;

        foreach (var entry in _catalog.InCategory(category))
        {
            var snippet = entry.Snippet;

            var button = new Button
            {
                Content = new TextBlock
                {
                    Text = entry.Label,
                    HorizontalAlignment = HorizontalAlignment.Center,
                }.Sized(TextBlock.FontSizeProperty, m => entry.Label.Length > 3 ? m.FontSizeSmall : m.FontSize + 2),
                Padding = new Thickness(7, 3),
            }.Sized(Button.MinWidthProperty, m => m.Scaled(38)).Sized(Button.MinHeightProperty, m => m.ControlHeight + 2);

            ToolTip.SetTip(button, snippet);

            button.Click += (_, _) => Insert(snippet, entry.CaretOffset);

            _palette.Children.Add(button);
        }
    }

    private string ItemName(FormulaEntry entry) =>
        _texts.TryGetValue($"item.{entry.Id}", out var named) ? named : entry.Id;

    private void Reload()
    {
        var query = _search.Text ?? string.Empty;
        var wanted = _folding.Query(query);
        var matched = _catalog.Search(query).ToHashSet();
        _shown = [.. _catalog.All.Where(entry => matched.Contains(entry)
            || (query.Length > 0 && wanted.Finds(ItemName(entry))))];

        _entries.ItemsSource = _shown;

        if (_shown.Count > 0) _entries.SelectedIndex = 0;
        else _detail.ShowEmpty(_texts["noEntry"]);
    }

    private Control EntryRow(FormulaEntry entry)
    {
        var name = new TextBlock { Text = ItemName(entry), TextTrimming = TextTrimming.CharacterEllipsis }.Sized(TextBlock.FontSizeProperty, m => m.FontSize);
        Grid.SetColumn(name, 1);
        var row = new Grid().SizedColumns("52,*");
        row.Children.Add(new TextBlock { Text = entry.Label, TextTrimming = TextTrimming.CharacterEllipsis }.Sized(TextBlock.FontSizeProperty, m => m.FontSize));
        row.Children.Add(name);
        Avalonia.Automation.AutomationProperties.SetName(row, ItemName(entry));
        return row;
    }

    private void ShowDetail()
    {
        if (_entries.SelectedIndex < 0 || _entries.SelectedIndex >= _shown.Count) return;

        var entry = _shown[_entries.SelectedIndex];

        var title = ItemName(entry);
        var summary = entry.HasSummary && _texts.TryGetValue($"summary.{entry.Id}", out var text) ? text : null;

        _detail.Show(entry, title, summary);
    }

    private void InsertSelected()
    {
        if (_entries.SelectedIndex < 0 || _entries.SelectedIndex >= _shown.Count) return;

        var entry = _shown[_entries.SelectedIndex];

        Insert(entry.Snippet, entry.CaretOffset);
    }

    private void Insert(string snippet, int caretOffset)
    {
        using var update = _editor.Document.RunUpdate();

        if (_editor.SelectionLength > 0)
        {
            var selectionStart = _editor.SelectionStart;
            _editor.Document.Remove(selectionStart, _editor.SelectionLength);
            _editor.CaretOffset = selectionStart;
        }

        var separator = _editor.CaretOffset > 0
            && !char.IsWhiteSpace(_editor.Text[_editor.CaretOffset - 1])
                ? " "
                : string.Empty;

        var offset = _editor.CaretOffset;

        _editor.Document.Insert(offset, separator + snippet);

        _editor.CaretOffset = caretOffset >= 0
            ? offset + separator.Length + caretOffset
            : offset + separator.Length + snippet.Length;

        _editor.Focus();
    }

    private void ShowGuide()
    {
        _entries.SelectedIndex = -1;
        _detail.ShowGuide();
    }

    private void Refresh()
    {
        var source = _editor.Text ?? string.Empty;

        _parsed = _parser.ParseWithSpans(source);
        _preview.Show(_parsed.Formula);

        var problems = _diagnostics.Check(source);

        if (problems.Count == 0)
        {
            _status.Text = source.Length == 0 ? _texts["empty"] : _texts["valid"];
            _status.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        }
        else
        {
            var first = problems[0];
            var structural = problems.Any(problem => problem.Key != "unknownWord");

            _status.Text = string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                _texts[$"problem.{first.Key}"],
                first.Detail,
                first.Position + 1);

            _status.Themed(
                TextBlock.ForegroundProperty,
                structural ? Palette.Keys.Danger : Palette.Keys.Warning);
        }

        SyncFromCaret();
    }

    private void SyncFromCaret()
    {
        if (_syncing) return;

        var node = _parsed.Spans.DeepestAt(_parsed.Formula.Root, _editor.CaretOffset);

        _preview.Highlight(node);
    }

    private void SyncFromPreview(MathNode node)
    {
        if (!_parsed.Spans.TryGet(node, out var span)) return;

        _syncing = true;

        try
        {
            var length = _editor.Document.TextLength;
            var start = System.Math.Clamp(span.Start, 0, length);
            _editor.Select(start, System.Math.Clamp(span.Length, 0, length - start));
            _editor.Focus();
        }
        finally
        {
            _syncing = false;
        }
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

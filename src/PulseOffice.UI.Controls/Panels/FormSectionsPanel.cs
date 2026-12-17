using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Panels;

public interface IFormSectionsPanels
{
    FormSectionsPanel Create(string title, IReadOnlyList<FormTab> sections);
}

public sealed class FormSectionsPanels(ITextCatalog texts) : IFormSectionsPanels
{
    public FormSectionsPanel Create(string title, IReadOnlyList<FormTab> sections) => new(title, sections, texts);
}

public sealed class FormSectionsPanel : UserControl, ILivePreviewContent, IDialogFooterOwner
{
    private readonly List<FormPromptView> _panels = [];
    private readonly List<Expander> _sections = [];
    private readonly ExpanderAccordion _accordion = new();
    private readonly FormValuesFeed _feed = new();
    private bool _confirming;

    public FormSectionsPanel(string title, IReadOnlyList<FormTab> sections, ITextCatalog texts, InterfaceDensity density = InterfaceDensity.Compact)
    {
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(texts);
        var metrics = DesignTokens.For(density);
        var stack = new StackPanel { Spacing = metrics.SpacingSmall };
        var heading = new TextBlock
        {
            Text = title,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, metrics.SpacingSmall),
        }.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);
        stack.Children.Add(heading);
        foreach (var section in sections)
        {
            var panel = new FormPromptView(section.Explanation, section.Fields, texts, density) { ShowButtons = false };
            _feed.Attach(panel);
            _panels.Add(panel);
            var expander = new Expander
            {
                Header = section.Title,
                Content = panel,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                IsExpanded = _sections.Count == 0,
            };
            AutomationProperties.SetName(expander, section.Title);
            _sections.Add(_accordion.Add(expander));
            stack.Children.Add(expander);
        }
        _feed.Changed += (_, _) => PreviewChanged?.Invoke(this, EventArgs.Empty);
        AutomationProperties.SetName(this, title);
        Footer = new DialogFooter(density)
            .WithCancel(texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(texts["prompt.confirm"], () => _ = ConfirmAsync(), primary: true);
        Content = stack;
    }

    public event EventHandler<object?>? Completed;

    public event EventHandler? PreviewChanged;

    public Control? Footer { get; }

    public IReadOnlyList<string> SectionTitles => [.. _sections.Select(section => section.Header as string ?? string.Empty)];

    public IReadOnlyDictionary<string, object> Values => _feed.Current;

    public object? PreviewResult() => new Dictionary<string, object>(_feed.Current);

    public void Expand(int index)
    {
        if (index >= 0 && index < _sections.Count) _sections[index].IsExpanded = true;
    }

    public async Task ConfirmAsync()
    {
        if (_confirming) return;
        _confirming = true;
        try
        {
            for (var index = 0; index < _panels.Count; index++)
            {
                if (await _panels[index].ValidateAsync().ConfigureAwait(true)) continue;
                Expand(index);
                return;
            }
            Completed?.Invoke(this, new Dictionary<string, object>(_feed.Current));
        }
        finally
        {
            _confirming = false;
        }
    }
}

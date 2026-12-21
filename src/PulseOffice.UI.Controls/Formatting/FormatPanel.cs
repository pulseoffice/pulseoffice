using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Formatting;

public interface IFormatPanelRequests
{
    string? Requested { get; }

    void Request(string? section);

    event EventHandler? Changed;
}

public sealed class FormatPanelRequests : IFormatPanelRequests
{
    public string? Requested { get; private set; }

    public void Request(string? section)
    {
        Requested = section;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Changed;
}

public sealed record FormatPanelServices(
    IFormatSelection Selection,
    IReadOnlyList<IFormatSectionProvider> Providers,
    IFormatEditRounds Rounds,
    IFormatPanelRequests Requests,
    ITextCatalog Texts);

public sealed class FormatPanel : UserControl
{
    public const string PageKey = "format";

    private readonly FormatPanelServices _services;
    private readonly StackPanel _sections;
    private readonly HashSet<string> _expanded = [];
    private readonly Dictionary<string, Expander> _shown = [];
    private PulseOffice.UI.Controls.Panels.ExpanderAccordion _accordion = new();

    private string? _identity;
    private object? _state;
    private bool _stale;

    public FormatPanel(FormatPanelServices services)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _sections = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        Content = new ScrollViewer
        {
            Content = _sections,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        }.Sized(ScrollViewer.PaddingProperty, m => new Thickness(0, 0, m.SpacingSmall, 0));
        Avalonia.Automation.AutomationProperties.SetName(this, services.Texts["panel.format.title"]);

        AddHandler(LostFocusEvent, (_, _) => Dispatch(LeaveIfOutside), Avalonia.Interactivity.RoutingStrategies.Bubble);
        AttachedToVisualTree += (_, _) =>
        {
            _services.Selection.Changed += OnSelectionChanged;
            _services.Requests.Changed += OnRequested;
            _services.Texts.LanguageChanged += OnLanguageChanged;
            Take(_services.Requests.Requested);
            Rebuild();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            _services.Selection.Changed -= OnSelectionChanged;
            _services.Requests.Changed -= OnRequested;
            _services.Texts.LanguageChanged -= OnLanguageChanged;
            _services.Rounds.Close();
        };
    }

    public IReadOnlyList<string> Sections => [.. _shown.Keys];

    public bool IsExpanded(string key) => _shown.TryGetValue(key, out var expander) && expander.IsExpanded;

    private static void Dispatch(Action action) => Avalonia.Threading.Dispatcher.UIThread.Post(action, Avalonia.Threading.DispatcherPriority.Input);

    private void OnLanguageChanged(object? sender, EventArgs e) => Rebuild();

    private void OnRequested(object? sender, EventArgs e)
    {
        Take(_services.Requests.Requested);
        if (_services.Requests.Requested is { } key && _shown.TryGetValue(key, out var expander))
        {
            foreach (var (other, shown) in _shown)
                if (other != key) shown.IsExpanded = false;
            expander.IsExpanded = true;
            expander.BringIntoView();
        }
    }

    private void Take(string? requested)
    {
        if (requested is null) return;
        _expanded.Clear();
        _expanded.Add(requested);
    }

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        var target = _services.Selection.Current;
        if (target?.Identity != _identity)
        {
            _services.Rounds.Close();
            Rebuild();
            return;
        }
        if (target is null || Equals(target.State, _state)) return;
        if (FocusInside() && ProtectedNow(target) == (ProtectionNotice is not null)) _stale = true;
        else Rebuild();
    }

    private void LeaveIfOutside()
    {
        if (FocusInside()) return;
        _services.Rounds.Close();
        if (_stale) Rebuild();
    }

    private static bool ProtectedNow(IFormatTarget target) => target is IProtectedFormatTarget { Protected: true };

    private bool FocusInside() =>
        TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Visual focused && (ReferenceEquals(focused, this) || this.IsVisualAncestorOf(focused));

    public TextBlock? ProtectionNotice { get; private set; }

    private void Rebuild()
    {
        _stale = false;
        ProtectionNotice = null;
        _sections.Children.Clear();
        _shown.Clear();
        _accordion = new();
        var target = _services.Selection.Current;
        _identity = target?.Identity;
        _state = target?.State;

        if (target is null)
        {
            _sections.Children.Add(new TextBlock
            {
                Text = _services.Texts["format.empty"],
                TextWrapping = TextWrapping.Wrap,
            }
                .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                .Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingMedium))
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
            return;
        }

        var sections = _services.Providers.SelectMany(provider => provider.Sections(target)).ToList();
        if (sections.Count > 0 && !sections.Any(section => _expanded.Contains(section.Key))) _expanded.Add(sections[0].Key);
        var protectedTarget = target is IProtectedFormatTarget { Protected: true };
        if (protectedTarget)
        {
            ProtectionNotice = new TextBlock
            {
                Text = _services.Texts[((IProtectedFormatTarget)target).ProtectedNoticeKey],
                TextWrapping = TextWrapping.Wrap,
            }
                .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                .Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingSmall))
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.Warning);
            _sections.Children.Add(ProtectionNotice);
        }
        foreach (var section in sections) _sections.Children.Add(Expander(section, !_services.Selection.ReadOnly && (!protectedTarget || section.OpenUnderProtection)));
    }

    private Expander Expander(FormatSection section, bool editable)
    {
        var expander = new Expander
        {
            Header = _services.Texts[$"format.section.{section.Key}"],
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            IsExpanded = _expanded.Contains(section.Key),
        };
        Avalonia.Automation.AutomationProperties.SetName(expander, _services.Texts[$"format.section.{section.Key}"]);
        void Fill()
        {
            if (expander.IsExpanded && expander.Content is null)
            {
                var content = section.Build();
                content.IsEnabled = editable;
                expander.Content = content;
            }
        }
        expander.PropertyChanged += (_, change) =>
        {
            if (change.Property != Avalonia.Controls.Expander.IsExpandedProperty) return;
            if (expander.IsExpanded) _expanded.Add(section.Key);
            else _expanded.Remove(section.Key);
            Fill();
        };
        _accordion.Add(expander);
        Fill();
        _shown[section.Key] = expander;
        return expander;
    }
}

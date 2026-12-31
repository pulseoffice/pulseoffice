using PulseOffice.UI.Controls.Services;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Runtime.CompilerServices;

namespace PulseOffice.UI.Controls.Accessibility;

public interface IContentAutomationNames
{
    IDisposable Attach();

    void Name(Button control);

    void Name(ListBoxItem item);

    void Label(Control field);
}

public sealed class ContentAutomationNames(IFieldLabels? labels = null) : IContentAutomationNames
{
    private const int LongestList = 4;

    private readonly IFieldLabels _labels = labels ?? new FieldLabels();

    private readonly ConditionalWeakTable<Control, string> _given = [];
    private ClassHandlerSubscription? _subscription;

    public IDisposable Attach()
    {
        if (_subscription is { IsActive: true }) return _subscription;
        return _subscription = new ClassHandlerSubscription(() => _subscription = null,
            Control.LoadedEvent.AddClassHandler<Button>((control, _) => Name(control), RoutingStrategies.Direct),
            Labelled<TextBox>(),
            TextBox.PlaceholderTextProperty.Changed.AddClassHandler<TextBox>((field, _) =>
            {
                if (Given(field)) Label(field);
            }),
            Labelled<ComboBox>(),
            Labelled<NumericUpDown>(),
            Labelled<ListBox>(),
            Labelled<Slider>(),
            Control.LoadedEvent.AddClassHandler<ListBoxItem>((item, _) => Name(item), RoutingStrategies.Direct),
            ContentControl.ContentProperty.Changed.AddClassHandler<ListBoxItem>((item, _) =>
            {
                if (item.IsLoaded) Dispatcher.UIThread.Post(() => Name(item), DispatcherPriority.Background);
            }));
    }

    public void Name(Button control)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Content is not (null or Control)) return;
        if (!string.IsNullOrEmpty(AutomationProperties.GetName(control))) return;
        var name = (control.Content is Control content ? TextOf(content) : null) ?? ToolTip.GetTip(control) as string;
        if (!string.IsNullOrWhiteSpace(name)) AutomationProperties.SetName(control, name);
    }

    public void Name(ListBoxItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Content is null or string) return;
        var present = AutomationProperties.GetName(item);
        if (!string.IsNullOrEmpty(present) && !Given(item)) return;
        var name = WordsOf(item);
        if (string.IsNullOrWhiteSpace(name) || name == present) return;
        _given.AddOrUpdate(item, name);
        AutomationProperties.SetName(item, name);
    }

    public void Label(Control field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (field.TemplatedParent is not null || AutomationProperties.GetLabeledBy(field) is not null || !string.IsNullOrEmpty(AutomationProperties.GetName(field)) && !Given(field)) return;
        if (_labels.LabelOf(field) is { } label) AutomationProperties.SetLabeledBy(field, label);
        else if (field is TextBox { PlaceholderText: { Length: > 0 } placeholder })
        {
            _given.AddOrUpdate(field, placeholder);
            AutomationProperties.SetName(field, placeholder);
        }
    }

    private bool Given(Control control) => _given.TryGetValue(control, out var given) && given == AutomationProperties.GetName(control);

    private IDisposable Labelled<TField>() where TField : Control =>
        Control.LoadedEvent.AddClassHandler<TField>((field, _) => Label(field), RoutingStrategies.Direct);

    private static string? WordsOf(ListBoxItem item)
    {
        var content = item.Content as Control ?? item.Presenter?.Child;
        if (content is null) return null;
        var own = AutomationProperties.GetName(content);
        if (!string.IsNullOrWhiteSpace(own)) return own;
        var words = content.GetSelfAndVisualDescendants().OfType<TextBlock>()
            .Where(block => block.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(block.Text))
            .Select(block => block.Text!.Trim())
            .Take(LongestList)
            .ToList();
        return words.Count == 0 ? ToolTip.GetTip(content) as string : string.Join(", ", words);
    }

    private static string? TextOf(Control content)
    {
        var own = AutomationProperties.GetName(content);
        if (!string.IsNullOrWhiteSpace(own)) return own;
        return content.GetSelfAndLogicalDescendants().OfType<TextBlock>()
            .Select(block => block.Text).FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
    }
}

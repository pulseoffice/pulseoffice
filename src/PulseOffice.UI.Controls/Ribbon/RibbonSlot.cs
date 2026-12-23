using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using PulseOffice.UI.Commands;

namespace PulseOffice.UI.Controls.Ribbon;

public enum RibbonShape { Large, Small, Icon, Tile, Wide }

public abstract class RibbonSlot : ContentControl
{
    protected const double NarrowTile = 52;

    protected static readonly Thickness LargeInset = new(0, 6, 0, 0);

    protected RibbonSlot(RibbonItem item, RibbonForm form, RibbonBuildContext context)
    {
        Item = item ?? throw new ArgumentNullException(nameof(item));
        Form = form;
        Context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public RibbonItem Item { get; private set; }

    public string CommandId => Item.Command.Id.Value;

    protected RibbonForm Form { get; }

    protected RibbonBuildContext Context { get; }

    protected StackPanel LargeContent(double spacing, params IEnumerable<Control?> parts)
    {
        var content = new StackPanel
        {
            Orientation = Context.IsLow ? Avalonia.Layout.Orientation.Horizontal : Avalonia.Layout.Orientation.Vertical,
            Spacing = Context.IsLow ? Context.Metrics.SpacingSmall : spacing,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalAlignment = Context.IsLow ? Avalonia.Layout.VerticalAlignment.Center : Avalonia.Layout.VerticalAlignment.Top,
            Margin = Context.IsLow ? default : LargeInset,
        };

        foreach (var part in parts.OfType<Control>())
        {
            part.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
            part.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
            content.Children.Add(part);
        }

        return content;
    }

    public void Refresh(RibbonItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        Item = item;
        IsEnabled = item.IsEnabled;
        Opacity = item.IsEnabled ? 1 : PulseOffice.UI.Theming.DesignTokens.DisabledRibbonOpacity;
        Update();
        Announce();
    }

    protected void Initialise()
    {
        IsEnabled = Item.IsEnabled;
        Opacity = Item.IsEnabled ? 1 : PulseOffice.UI.Theming.DesignTokens.DisabledRibbonOpacity;
        Content = Build();
        Update();
        Announce();
    }

    private readonly List<Control> _announced = [];

    private void Announce()
    {
        if (Content is not Control root) return;
        foreach (var control in root.GetSelfAndLogicalDescendants().OfType<Control>().Where(Speaks))
        {
            if (!_announced.Contains(control) && !string.IsNullOrEmpty(AutomationProperties.GetName(control))) continue;
            if (!_announced.Contains(control)) _announced.Add(control);
            AutomationProperties.SetName(control, Item.Title);
            AutomationProperties.SetHelpText(control, Item.Tooltip);
        }
    }

    public KeyTipTarget KeyTip() => new(Item.Title, this, new Avalonia.Rect(Bounds.Size), ActivateFromKeyTip) { SitsOnEdge = HoldsField };

    private bool HoldsField =>
        Content is Control root && root.GetSelfAndLogicalDescendants().OfType<Control>()
            .Any(control => control is TextBox or ComboBox or NumericUpDown or Fonts.FontPicker || control.Classes.Contains("field"));

    protected Button? Opener { get; set; }

    public IEnumerable<KeyTipTarget> KeyTips()
    {
        yield return KeyTip();
        if (Opener is not { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } opener) yield break;
        var options = opener;
        yield return new KeyTipTarget(Context.Texts.Format("ribbon.keyTip.options", Item.Title), options, new Avalonia.Rect(options.Bounds.Size),
            () => options.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)));
    }

    private void ActivateFromKeyTip()
    {
        if (Content is not Control root) return;
        var controls = root.GetSelfAndLogicalDescendants().OfType<Control>().Where(control => control.IsEffectivelyEnabled).ToList();
        if (controls.FirstOrDefault(control => control is TextBox or ComboBox or NumericUpDown) is { } field)
        {
            field.Focus(Avalonia.Input.NavigationMethod.Tab);
            if (field is ComboBox combo) combo.IsDropDownOpen = true;
            return;
        }
        if (controls.OfType<Button>().FirstOrDefault() is { } button)
            button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
    }

    private bool Speaks(Control control) => control is Fonts.FontPicker or Button or ToggleButton or ComboBox or TextBox or NumericUpDown;

    protected abstract Control Build();

    protected abstract void Update();
}

public interface IRibbonSlotFactory
{
    bool Accepts(RibbonItem item);

    RibbonSlot Create(RibbonItem item, RibbonShape shape, RibbonForm form, RibbonBuildContext context);
}

public interface IRibbonSlotCatalog
{
    RibbonSlot Create(RibbonItem item, RibbonShape shape, RibbonForm form, RibbonBuildContext context);
}

public sealed class RibbonSlotCatalog(IReadOnlyList<IRibbonSlotFactory> factories) : IRibbonSlotCatalog
{
    public RibbonSlot Create(RibbonItem item, RibbonShape shape, RibbonForm form, RibbonBuildContext context) =>
        factories.First(factory => factory.Accepts(item)).Create(item, shape, form, context);
}

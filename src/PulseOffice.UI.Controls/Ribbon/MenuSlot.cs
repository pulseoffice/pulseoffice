using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Ribbon;

public sealed class MenuSlotFactory : IRibbonSlotFactory
{
    public bool Accepts(RibbonItem item) => item.Menu is not null;

    public RibbonSlot Create(RibbonItem item, RibbonShape shape, RibbonForm form, RibbonBuildContext context) =>
        new MenuSlot(item, shape, form, context);
}

public sealed class MenuSlot : RibbonSlot
{
    private readonly RibbonShape _shape;
    private Button? _button;

    public MenuSlot(RibbonItem item, RibbonShape shape, RibbonForm form, RibbonBuildContext context)
        : base(item, form, context)
    {
        _shape = shape;
        Initialise();
    }

    private IReadOnlyList<RibbonItem> Entries => Item.Menu ?? [];

    protected override Control Build()
    {
        _button = _shape == RibbonShape.Large && Form != RibbonForm.Popover ? Large() : Small();

        Flyout? flyout = null;
        flyout = Context.Popover(() => List(flyout));
        _button.Click += (_, _) => Context.Dismissal.Toggle(flyout!, _button);

        return _button;
    }

    protected override void Update()
    {
        if (_button is null) return;
        ToolTip.SetTip(_button, MenuTip(Item.Title, Entries.Select(entry => entry.Title)));
    }

    private Button Large()
    {
        var label = new RibbonLargeLabel(Item.Title, Context.Metrics.FontSize, uniform: false);
        var content = Context.IsLow
            ? LargeContent(Context.Metrics.SpacingSmall / 2, Context.Icon(Item.Command.Id.Value, Context.Metrics.IconSize * 1.5), label, Context.Chevron(0.6))
            : LargeContent(Context.Metrics.SpacingSmall / 2, Context.Icon(Item.Command.Id.Value, Context.Metrics.IconSize * 1.5), LabelWithChevron(label));

        var button = Context.Flat(content, height: double.NaN);
        button.MinWidth = Context.Metrics.Scaled(56);
        button.VerticalAlignment = VerticalAlignment.Stretch;
        button.Padding = new Thickness(Context.Metrics.SpacingSmall, 0);
        button.VerticalContentAlignment = VerticalAlignment.Stretch;
        button.Classes.Add("large");
        return button;
    }

    private StackPanel LabelWithChevron(RibbonLargeLabel label)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        line.Children.Add(label);
        if (Context.Chevron(0.6) is { } chevron)
        {
            chevron.VerticalAlignment = VerticalAlignment.Bottom;
            line.Children.Add(chevron);
        }
        return line;
    }

    private Button Small()
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Context.Metrics.SpacingSmall };

        if (Context.Icon(Item.Command.Id.Value) is { } icon)
        {
            icon.VerticalAlignment = VerticalAlignment.Center;
            content.Children.Add(icon);
        }

        content.Children.Add(new TextBlock
        {
            Text = Item.Title,
            FontSize = Context.Metrics.FontSize,
            VerticalAlignment = VerticalAlignment.Center,
        });

        if (Context.Chevron(0.6) is { } chevron)
        {
            chevron.VerticalAlignment = VerticalAlignment.Center;
            content.Children.Add(chevron);
        }

        var button = Context.Flat(content);
        button.Padding = new Thickness(Context.Metrics.SpacingSmall, 0);
        button.HorizontalContentAlignment = HorizontalAlignment.Left;
        return button;
    }

    private Control List(Flyout? flyout)
    {
        var layout = new StackPanel { Spacing = 1 }.Sized(StackPanel.MinWidthProperty, m => m.Scaled(220));
        layout.Children.Add(Context.Caption(Item.Title));

        foreach (var entry in Entries)
        {
            if (entry.Control is ChoiceSpec { FillsHeight: true } gallery)
            {
                layout.Children.Add(new ChoiceGrid(Context).Build(gallery, entry.Title,
                    choice =>
                    {
                        flyout?.Hide();
                        Context.Invoke(entry.Command, choice.Key);
                    },
                    gallery.MoreCommandId is { } more ? () =>
                    {
                        flyout?.Hide();
                        Context.Invoke(more);
                    } : null));
                continue;
            }

            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };

            if (Context.Icon(entry.Command.Id.Value) is { } icon)
            {
                icon.Margin = new Thickness(0, 0, Context.Metrics.SpacingMedium, 0);
                icon.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(icon);
            }

            var label = new TextBlock
            {
                Text = entry.Title,
                FontSize = Context.Metrics.FontSize,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(label, 1);
            row.Children.Add(label);

            var button = Context.Flat(row);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.Padding = new Thickness(Context.Metrics.SpacingSmall, 0);
            button.IsEnabled = entry.IsEnabled;
            ToolTip.SetTip(button, Context.Tooltip(entry));
            button.Click += (_, _) =>
            {
                flyout?.Hide();
                Context.Invoke(entry.Command);
            };

            layout.Children.Add(button);
        }

        return layout;
    }

    public static string MenuTip(string title, IEnumerable<string> entries) =>
        string.Join("\n", entries.Where(entry => !string.Equals(entry, title, StringComparison.CurrentCulture)).Distinct(StringComparer.CurrentCulture).Prepend(title));
}

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Dialogs;

public sealed class ChoiceOptionCard : Button
{
    public ChoiceOptionCard(PromptChoice choice, IIconCatalog? icons)
    {
        ArgumentNullException.ThrowIfNull(choice);

        Choice = choice;
        IsDefault = choice.IsDefault;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        this.Sized(ChoiceOptionCard.PaddingProperty, m => new Thickness(m.SpacingMedium));
        this.Sized(ChoiceOptionCard.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight + 2));
        BorderThickness = new Thickness(choice.IsDefault ? 2 : 1);
        Classes.Add("choice-card");
        if (choice.IsDefault) Classes.Add("default");

        this.Themed(BackgroundProperty, Palette.Keys.SurfaceRaised);
        if (choice.IsDefault) this.Bind(BorderBrushProperty, this.GetResourceObservable("PulseAccent"));
        else this.Themed(BorderBrushProperty, Palette.Keys.Border);


        var title = new TextBlock
        {
            Text = choice.Label,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize);

        var names = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(title);
        if (!string.IsNullOrEmpty(choice.Description))
            names.Children.Add(new TextBlock
            {
                Text = choice.Description,
                TextWrapping = TextWrapping.Wrap,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        if (choice.Icon is { } key && icons?.Find(key) is { } geometry)
        {
            var badge = new Border
            {
                VerticalAlignment = VerticalAlignment.Top,
                Child = new IconView(geometry, m => m.IconSize) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
            badge.Sized(Border.WidthProperty, m => m.IconSize * 2)
                .Sized(Border.HeightProperty, m => m.IconSize * 2)
                .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.IconSize));
            badge.Bind(Border.BackgroundProperty, badge.GetResourceObservable("PulseAccentSubtle"));
            var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium);
            Grid.SetColumn(names, 1);
            layout.Children.Add(badge);
            layout.Children.Add(names);
            Content = layout;
        }
        else
        {
            Content = names;
        }

        AutomationProperties.SetName(this, choice.Label);
        if (!string.IsNullOrEmpty(choice.Description)) AutomationProperties.SetHelpText(this, choice.Description);
    }

    public PromptChoice Choice { get; }
}

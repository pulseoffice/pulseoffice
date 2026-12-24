using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Text.Editing;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI;

public sealed class DeckNotesPane : UserControl
{
    private const double NotesFontSize = 14;

    private readonly TextBlock _title;
    private readonly ITextCatalog _texts;

    public DeckNotesPane(ITextCatalog texts, RichTextFieldServices services, double shortest, double tallest)
    {
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _title = new TextBlock { FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        Field = new RichTextField(services, NotesFontSize / PulseOffice.Presentations.NotesMaster.DefaultFontSize) { MinHeight = shortest };
        Field.Box.FontSize = NotesFontSize;
        var scroller = new ScrollViewer { Content = Field, MaxHeight = tallest, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled }
            .Themed(ScrollViewer.BackgroundProperty, Palette.Keys.Surface);
        Heading = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { _title } };
        Content = new StackPanel { Children = { Heading, scroller } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        Retitle();
        Box.GotFocus += (_, _) => Engaged?.Invoke(this, EventArgs.Empty);
        Box.LostFocus += (_, _) => Engaged?.Invoke(this, EventArgs.Empty);
        Box.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.SelectionStartProperty || e.Property == TextBox.SelectionEndProperty) Engaged?.Invoke(this, EventArgs.Empty);
        };
    }

    public event EventHandler? Engaged;

    public RichTextField Field { get; }

    public TextBox Box => Field.Box;

    public bool IsActive => IsVisible && Field.IsActive;

    public void Load(Slide slide, ITextTheme theme) => Field.Load(slide.NotesText, theme);

    public Grid Heading { get; }

    public void Retitle()
    {
        _title.Text = _texts["deck.presenter.notes"];
        Field.Placeholder = _texts["deck.notes.placeholder"];
        AutomationProperties.SetName(Box, _texts["deck.presenter.notes"]);
    }

    public DeckNotesPane WithNavigation(int index, int count, Action<int> goTo)
    {
        var position = new TextBlock
        {
            Text = _texts.Format("deck.status.slide", index + 1, count),
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                Step(InterfaceGlyphs.ChevronLeft, "command.deck.navigate.previous.title", index > 0, () => goTo(index - 1)),
                position,
                Step(InterfaceGlyphs.ChevronRight, "command.deck.navigate.next.title", index < count - 1, () => goTo(index + 1)),
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        Grid.SetColumn(row, 1);
        Heading.Children.Add(row);
        return this;
    }

    private Button Step(IconGeometry glyph, string key, bool enabled, Action run)
    {
        var button = new Button
        {
            Content = new IconView(glyph, m => m.IconSize - 2).Themed(IconView.ForegroundProperty, Palette.Keys.TextPrimary),
            IsEnabled = enabled,
        }.Sized(Button.PaddingProperty, m => new Thickness(m.SpacingSmall));
        new PulseOffice.UI.Controls.LiveLanguage.LiveTexts(_texts).NameAndTip(button, catalog => catalog[key]);
        button.Click += (_, _) => run();
        return button;
    }
}

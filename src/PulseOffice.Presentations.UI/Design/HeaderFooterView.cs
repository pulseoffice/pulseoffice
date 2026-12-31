using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Document.Pages;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI.Motion;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Galleries;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Preview;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Tabs;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI.Design;

public sealed record HeaderFooterResult(HeaderFooterSettings Slides, NotesMaster Notes, HandoutMaster Handout)
{
    public bool CurrentSlideOnly { get; init; }
}

public sealed record HeaderFooterServices(
    IDeckSlidePictures Pictures, IPageSketchLayout Pages, IIconCatalog Icons, ITextCatalog Texts,
    IGalleryNavigator Navigator, IHeaderFooterDateFormats DateFormats, PulseOffice.Text.Rich.ITextCultures Cultures, ISlideChromePlaces Places);

public sealed class HeaderFooterView : UserControl, ILivePreviewContent, IDialogFooterOwner, IDialogSizeHint
{
    private const double PreviewWidth = 320;

    private readonly HeaderFooterServices _services;
    private readonly Presentation _deck;
    private readonly Slide _slide;
    private readonly CheckBox _date = new();
    private readonly IconChoiceGroup _dateMode;
    private readonly TextBox _fixedDate = new() { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _dateFormat = new() { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly IReadOnlyList<HeaderFooterDateFormat> _formats;
    private DialogRow[] _dateRows = [];
    private DialogRow? _formatRow;
    private DialogRow? _fixedRow;
    private DialogRow? _footerRow;
    private readonly CheckBox _number = new();
    private readonly CheckBox _footer = new();
    private readonly TextBox _footerText = new() { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly CheckBox _skipTitle = new();
    private readonly CheckBox _notesHeader = new();
    private readonly TextBox _notesHeaderText = new() { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly CheckBox _notesFooter = new();
    private readonly TextBox _notesFooterText = new() { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly CheckBox _notesNumber = new();
    private readonly Panel _slidePreview = new();
    private readonly PagePreview _notesPreview;
    private readonly ContentControl _page = new();
    private readonly Control _slidesPage;
    private readonly Control _notesPage;


    public HeaderFooterView(Presentation deck, Slide slide, HeaderFooterServices services, bool forOneSlide = true)
    {
        _deck = deck ?? throw new ArgumentNullException(nameof(deck));
        _slide = slide ?? throw new ArgumentNullException(nameof(slide));
        _services = services ?? throw new ArgumentNullException(nameof(services));
        var current = slide.HeaderFooter ?? deck.HeaderFooter;

        Check(_date, "deck.headerFooter.showDate", current.ShowDate);
        _dateMode = new IconChoiceGroup(
            [
                new IconChoice("auto", "deck.motion.advance.afterTime", Texts["deck.headerFooter.dateAuto"]),
                new IconChoice("fixed", "deck.headerFooter.fixed", Texts["deck.headerFooter.dateFixedShort"]),
            ],
            services.Icons, Texts["deck.headerFooter.showDate"], current.DateIsFixed ? 1 : 0, showLabels: true);
        _dateMode.SelectionChanged += (_, _) => Refresh();
        _formats = [.. services.DateFormats.All.Select(info => info.Format)];
        _dateFormat.ItemsSource = services.DateFormats.All
            .Select(info => $"{services.DateFormats.Render(info.Format, DateTime.Now, Culture)} · {Texts[$"deck.headerFooter.format.{info.Key}"]}").ToList();
        _dateFormat.SelectedIndex = Math.Max(0, _formats.ToList().IndexOf(current.DateFormat));
        _dateFormat.SelectionChanged += (_, _) => Refresh();
        AutomationProperties.SetName(_dateFormat, Texts["deck.headerFooter.dateFormat"]);
        _fixedDate.Text = current.DateIsFixed && current.FixedDate.Length > 0 ? current.FixedDate : DateTime.Now.ToString("d", Culture);
        Edit(_fixedDate, "deck.headerFooter.fixedDate");
        Check(_number, "deck.headerFooter.showNumber", current.ShowSlideNumber);
        Check(_footer, "deck.headerFooter.showFooter", current.ShowFooter);
        _footerText.Text = current.FooterText;
        Edit(_footerText, "deck.headerFooter.footerText");
        Check(_skipTitle, "deck.headerFooter.skipTitle", !current.ShowOnTitleSlide);

        Check(_notesHeader, "deck.headerFooter.notesHeader", deck.NotesMaster.Header.Length > 0);
        _notesHeaderText.Text = deck.NotesMaster.Header;
        Edit(_notesHeaderText, "deck.headerFooter.notesHeader");
        Check(_notesFooter, "deck.headerFooter.notesFooter", deck.NotesMaster.Footer.Length > 0);
        _notesFooterText.Text = deck.NotesMaster.Footer;
        Edit(_notesFooterText, "deck.headerFooter.notesFooter");
        Check(_notesNumber, "deck.headerFooter.pageNumber", deck.NotesMaster.PageNumber);
        _notesPreview = new PagePreview(services.Pages).Sized(PagePreview.HeightProperty, m => m.Scaled(260)).Sized(PagePreview.WidthProperty, m => m.Scaled(200));

        _slidesPage = SlidesPage();
        _notesPage = NotesPage();
        var tabs = new PageTabStrip([Texts["deck.headerFooter.slidesTab"], Texts["deck.headerFooter.notesTab"]]) { ListName = Texts["a11y.sections"] };
        var footer = new DialogFooter()
            .WithCancel(Texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithNote(Texts["deck.headerFooter.explanation"], out var note);
        if (forOneSlide) footer.WithAction(Texts["deck.headerFooter.apply"], () => Completed?.Invoke(this, Result() with { CurrentSlideOnly = true }));
        Footer = footer.WithAction(Texts["deck.motion.applyAll"], () => Completed?.Invoke(this, Result()), primary: true);
        tabs.SelectionChanged += (_, index) =>
        {
            _page.Content = index == 1 ? _notesPage : _slidesPage;
            note.Text = Texts[index == 1 ? "deck.headerFooter.notesExplanation" : "deck.headerFooter.explanation"];
        };
        Tabs = tabs;
        _page.Content = _slidesPage;

        Content = new StackPanel { Children = { tabs, _page } }.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
        Refresh();
    }

    public event EventHandler<object?>? Completed;

    public event EventHandler? PreviewChanged;

    public object? PreviewResult() => Result();

    public Control? Footer { get; }

    public double? PreferredWidth => 780;

    public PageTabStrip Tabs { get; }

    public CheckBox Date => _date;

    public IconChoiceGroup DateMode => _dateMode;

    public ComboBox DateFormat => _dateFormat;

    public TextBox FixedDate => _fixedDate;

    public CheckBox Number => _number;

    public CheckBox FooterBox => _footer;

    public TextBox FooterText => _footerText;

    public PagePreview NotesPreview => _notesPreview;

    public IReadOnlyList<FooterPlaceholderBox> Placeholders { get; private set; } = [];

    private ITextCatalog Texts => _services.Texts;

    public HeaderFooterSettings Settings() => new()
    {
        ShowDate = _date.IsChecked == true,
        DateIsFixed = _dateMode.SelectedIndex == 1,
        FixedDate = _dateMode.SelectedIndex == 1 ? _fixedDate.Text ?? string.Empty : string.Empty,
        DateFormat = _dateFormat.SelectedIndex >= 0 ? _formats[_dateFormat.SelectedIndex] : HeaderFooterDateFormat.ShortDate,
        ShowFooter = _footer.IsChecked == true,
        FooterText = _footerText.Text ?? string.Empty,
        ShowSlideNumber = _number.IsChecked == true,
        ShowOnTitleSlide = _skipTitle.IsChecked != true,
    };

    public HeaderFooterResult Result()
    {
        var header = _notesHeader.IsChecked == true ? _notesHeaderText.Text ?? string.Empty : string.Empty;
        var footer = _notesFooter.IsChecked == true ? _notesFooterText.Text ?? string.Empty : string.Empty;
        var number = _notesNumber.IsChecked == true;
        return new HeaderFooterResult(
            Settings(),
            _deck.NotesMaster with { Header = header, Footer = footer, PageNumber = number },
            _deck.Handout with { Header = header, Footer = footer, PageNumber = number });
    }

    private Control SlidesPage()
    {
        var section = new DialogSection(Texts["deck.headerFooter.include"]);
        section.Add(null, _date, DialogRowKind.Wide);
        var mode = section.Add(null, _dateMode, DialogRowKind.Wide);
        _formatRow = section.Add(Texts["deck.headerFooter.dateFormat"], _dateFormat);
        _fixedRow = section.Add(Texts["deck.headerFooter.fixedDate"], _fixedDate);
        _dateRows = [mode, _formatRow, _fixedRow];
        section.Add(null, _number, DialogRowKind.Wide);
        section.Add(null, _footer, DialogRowKind.Wide);
        _footerRow = section.Add(Texts["deck.headerFooter.footerText"], _footerText);
        var options = new DialogSection(Texts["form.section.options"]);
        options.Add(null, _skipTitle, DialogRowKind.Wide);
        var settings = new StackPanel { Children = { section, options } }.Sized(StackPanel.SpacingProperty, m => m.SpacingLarge);
        Grid.SetIsSharedSizeScope(settings, true);
        return TwoColumns(settings, _slidePreview);
    }

    private Control NotesPage()
    {
        var section = new DialogSection(Texts["deck.headerFooter.includeNotes"]);
        section.Add(null, _notesHeader, DialogRowKind.Wide);
        section.Add(Texts["deck.headerFooter.headerText"], _notesHeaderText);
        section.Add(null, _notesFooter, DialogRowKind.Wide);
        section.Add(Texts["deck.headerFooter.footerText"], _notesFooterText);
        section.Add(null, _notesNumber, DialogRowKind.Wide);
        Grid.SetIsSharedSizeScope(section, true);
        return TwoColumns(section, _notesPreview);
    }

    private Control TwoColumns(Control settings, Control preview)
    {
        var frame = new Border
        {
            Child = preview,
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Top,
        }
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight)).Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken)
            .Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingLarge);
        Grid.SetColumn(frame, 1);
        grid.Children.Add(settings);
        grid.Children.Add(frame);
        return grid;
    }

    private void Check(CheckBox box, string key, bool value)
    {
        box.Content = Texts[key];
        box.IsChecked = value;
        box.IsCheckedChanged += (_, _) => Refresh();
    }

    private void Edit(TextBox box, string key)
    {
        AutomationProperties.SetName(box, Texts[key]);
        box.TextChanged += (_, _) => Refresh();
    }

    private void Refresh()
    {
        if (_dateMode is null || _formats is null || _formatRow is null || _fixedRow is null || _footerRow is null) return;
        var settings = Settings();
        foreach (var row in _dateRows) row.IsVisible = settings.ShowDate;
        _formatRow.IsVisible = settings is { ShowDate: true, DateIsFixed: false };
        _fixedRow.IsVisible = settings is { ShowDate: true, DateIsFixed: true };
        _footerRow.IsVisible = settings.ShowFooter;
        _notesHeaderText.IsEnabled = _notesHeader.IsChecked == true;
        _notesFooterText.IsEnabled = _notesFooter.IsChecked == true;
        PreviewChanged?.Invoke(this, EventArgs.Empty);

        ShowSlide(settings);

        var header = _notesHeader.IsChecked == true ? _notesHeaderText.Text : null;
        var footer = _notesFooter.IsChecked == true ? _notesFooterText.Text : null;
        _notesPreview.Sketch = new PageSketch(210, 297)
        {
            Margins = new PageSketchMargins(15, 15, 15, 15),
            Header = new PageSketchBand(8, 4, header, null, settings.ShowDate ? DateText(settings) : null),
            Footer = new PageSketchBand(8, 4, footer, null, _notesNumber.IsChecked == true ? "1" : null),
            Body = PageSketchBody.TextLines,
        };
    }

    private void ShowSlide(HeaderFooterSettings settings)
    {
        var ratio = _deck.Size.Width.Value > 0 ? (double)_deck.Size.Height.Value / _deck.Size.Width.Value : 9.0 / 16.0;
        var height = PreviewWidth * ratio;
        var picture = _services.Pictures.Create(_deck, _slide, PreviewWidth, height, new SlidePictureOptions { HeaderFooter = settings });
        var master = _deck.MasterOf(_slide);
        var overlay = new FooterPlaceholderOverlay(_services.Places,
            new FooterPlaceholderScene(master, master.Template(_slide), _deck.Size, new MasterElements(settings.ShowDate, settings.ShowFooter, settings.ShowSlideNumber)) { Slide = _slide }, PreviewWidth, height);
        Placeholders = overlay.Boxes;
        _slidePreview.Children.Clear();
        _slidePreview.Sized(Avalonia.Layout.Layoutable.WidthProperty, m => m.Scaled(PreviewWidth));
        _slidePreview.Height = height;
        _slidePreview.Children.Add(picture);
        _slidePreview.Children.Add(overlay);
    }

    private string DateText(HeaderFooterSettings settings) =>
        settings.DateIsFixed ? settings.FixedDate : _services.DateFormats.Render(settings.DateFormat, DateTime.Now, Culture);

    private CultureInfo Culture => _services.Cultures.For(_deck.TextLanguage);
}

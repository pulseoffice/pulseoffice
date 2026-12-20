using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using PulseOffice.Charts;
using PulseOffice.Document.Tables;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Charts;
using PulseOffice.UI.Controls.Printing;
using PulseOffice.UI.Controls.Tables;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round208DialogKeyboardWalkTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    private readonly TextCatalog _texts = new(UiLanguage.English);

    private Task Walk(Func<Control> build, string titleKey) => Session.Dispatch(() =>
    {
        var walk = new DialogKeyboardWalk(_texts);
        try
        {
            walk.WalkAndCancel(build(), titleKey);
        }
        finally
        {
            walk.Close();
        }
        return Task.CompletedTask;
    }, CancellationToken.None);

    private Task Confirm(Func<Control> build, string titleKey, Func<IInputElement?, bool>? from = null) => Session.Dispatch(() =>
    {
        var walk = new DialogKeyboardWalk(_texts);
        try
        {
            walk.ConfirmWithEnter(build(), titleKey, from);
        }
        finally
        {
            walk.Close();
        }
        return Task.CompletedTask;
    }, CancellationToken.None);

    private Control ChartGallery()
    {
        var mapper = new ChartSettingsMapper();
        var chart = new ChartDefinition { Id = "c", Type = ChartType.Column, SourceSheet = "Data", SourceRange = "A1:C3", ChartTitle = "Sales" };
        var data = new ChartData(["North", "South"], [new ChartSeries("Units", [4, 7])]);
        var request = new ChartPickerRequest
        {
            Settings = mapper.From(chart),
            Culture = CultureInfo.InvariantCulture,
            Data = _ => data,
        };
        return new ChartPickerView(request, new ChartPickerServices(
            new ChartFamilyCatalog(), new ChartRecommender(), new ChartSampleData(_texts), new ChartRenderer(_texts), mapper, new IconCatalog(), _texts,
            new ChartTypeTiles(new ChartRenderer(_texts), new ChartSampleData(_texts), new ChartFamilyCatalog(), _texts)));
    }

    private Control TableLook() => new TableLookOptionsView(_texts, headerRow: true, TableBanding.Standard);

    private Control PdfExport() => new PdfExportView(new PdfExportDefaults("t", "a", "s", "k", 3),
        new PulseOffice.Printing.PageRangeParser(), _texts, new AvaloniaPageCanvasFactory(new PlainDisplayFonts()));

    private Control MediaOptions() => new FormPromptView(
        _texts["deck.media.options.explanation"],
        [
            new CheckField("autoPlay", _texts["deck.media.options.autoPlay"], true),
            new CheckField("loop", _texts["deck.media.options.loop"]),
            new NumberField("volume", _texts["deck.media.options.volume"], 80, 0, 100, 1) { Unit = "%", Integer = true, ShowSlider = true },
            new NumberField("fadeIn", _texts["deck.media.options.fadeIn"], 0, 0, 86400, 0.25),
        ],
        _texts);

    [Fact]
    public Task The_chart_gallery_tabs_walk_with_tab_and_cancel_with_escape() => Walk(ChartGallery, "dialog.chartGallery.title");

    [Fact]
    public Task The_table_look_options_walk_with_tab_and_cancel_with_escape() => Walk(TableLook, "command.deck.table.styleOptions.title");

    [Fact]
    public Task Enter_on_a_table_look_check_box_confirms_instead_of_toggling() => Confirm(TableLook, "command.deck.table.styleOptions.title",
        focused => focused is CheckBox);

    [Fact]
    public Task The_pdf_export_walks_with_tab_and_cancel_with_escape() => Walk(PdfExport, "dialog.exportPdf.title");

    [Fact]
    public Task Enter_in_the_pdf_export_runs_the_export() => Confirm(PdfExport, "dialog.exportPdf.title");

    [Fact]
    public Task The_media_options_walk_with_tab_and_cancel_with_escape() => Walk(MediaOptions, "command.deck.object.mediaOptions.title");

    [Fact]
    public Task Enter_on_a_media_option_check_box_confirms() => Confirm(MediaOptions, "command.deck.object.mediaOptions.title",
        focused => focused is CheckBox);

    [Fact]
    public Task Enter_on_a_closed_combo_box_confirms_instead_of_opening_the_list() => Confirm(
        () => new FormPromptView(string.Empty, [new ChoiceField("order", "Order", ["A", "B"]), new CheckField("case", "Case")], _texts),
        "command.deck.object.mediaOptions.title", focused => focused is ComboBox);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task A_pointer_release_without_a_press_inside_the_dialog_does_not_open_a_combo_box(bool pressFirst) => Session.Dispatch(() =>
    {
        var walk = new DialogKeyboardWalk(_texts);
        try
        {
            var view = new FormPromptView(string.Empty, [new ChoiceField("value", "Value", ["Alfa", "Beta"])], _texts);
            _ = walk.Open(view, "command.folio.contentControl.choose.title");
            var combo = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(view).OfType<ComboBox>().Single();

            walk.Release(combo, pressFirst);

            Assert.Equal(pressFirst, combo.IsDropDownOpen);
        }
        finally
        {
            walk.Close();
        }
        return Task.CompletedTask;
    }, CancellationToken.None);

    private sealed class PlainDisplayFonts : PulseOffice.UI.Controls.Fonts.IDisplayFonts
    {
        public Avalonia.Media.FontFamily Resolve(string? family) => Avalonia.Media.FontFamily.Default;

        public string? Effective(string? family) => family;
    }
}

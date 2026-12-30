using Avalonia.LogicalTree;
using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Printing;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class PdfExportPromptTests
{
    [Fact]
    public Task The_page_range_field_and_the_example_of_its_hint_run_left_to_right() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var view = new PdfExportView(new PdfExportDefaults("t", "a", "s", "k", 4), new PulseOffice.Printing.PageRangeParser(), new TextCatalog(UiLanguage.Of("ar")), new AvaloniaPageCanvasFactory(new DefaultDisplayFonts()));
        var window = new Window { Content = view, Width = 900, Height = 600, FlowDirection = Avalonia.Media.FlowDirection.RightToLeft };
        window.Show();
        var field = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(view).OfType<TextBox>().Single(box => box.PlaceholderText?.Contains("1-3", StringComparison.Ordinal) == true);

        Assert.Equal(Avalonia.Media.FlowDirection.LeftToRight, field.FlowDirection);
        Assert.Contains("\u20661-3, 5, 8-", field.PlaceholderText, StringComparison.Ordinal);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Un_intervallo_senza_pagine_blocca_l_esportazione_sotto_il_campo() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var view = new PdfExportView(new PdfExportDefaults("t", "a", "s", "k", 4), new PulseOffice.Printing.PageRangeParser(), new TextCatalog(UiLanguage.Italian), new AvaloniaPageCanvasFactory(new DefaultDisplayFonts()));
        var window = new Window { Content = view, Width = 900, Height = 600 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        view.RangeText = "tdf-noi";
        Assert.False(view.CanExport);

        object? result = null;
        view.Completed += (_, value) => result = value;
        view.RangeText = "2-3";
        Assert.True(view.CanExport);
        Assert.Equal([1, 2], view.ExportedPages);
        view.Confirm();
        Assert.Equal([1, 2], Assert.IsType<PdfExportChoice>(result).Options.Pages);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Immagini_e_sicurezza_arrivano_nelle_opzioni_dell_esportatore() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var view = new PdfExportView(new PdfExportDefaults("t", "a", "s", "k", 2), new PulseOffice.Printing.PageRangeParser(), new TextCatalog(UiLanguage.Italian), new AvaloniaPageCanvasFactory(new DefaultDisplayFonts()));
        var window = new Window { Content = view, Width = 900, Height = 700 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.False(view.QualityEnabled);
        view.SetImages(jpeg: true, quality: 60, maxResolution: 150);
        Assert.True(view.QualityEnabled);

        view.SetPasswords("apri", "apr", "", "");
        Assert.False(view.CanExport);
        view.SetPasswords("apri", "apri", "capo", "capo");
        Assert.True(view.CanExport);
        view.SetPermissions(PulseOffice.Formats.Pdf.PdfPrintPermission.LowResolution, copy: false, changes: true, comments: true);

        object? result = null;
        view.Completed += (_, value) => result = value;
        view.Confirm();
        var options = Assert.IsType<PdfExportChoice>(result).Options;
        Assert.Equal(PulseOffice.Formats.Pdf.PdfImageCompression.Jpeg, options.Images.Compression);
        Assert.Equal(60, options.Images.JpegQuality);
        Assert.Equal(150, options.Images.MaxResolution);
        var security = Assert.IsType<PulseOffice.Formats.Pdf.PdfSecurityOptions>(options.Security);
        Assert.Equal("apri", security.OpenPassword);
        Assert.Equal("capo", security.PermissionsPassword);
        Assert.Equal(PulseOffice.Formats.Pdf.PdfPrintPermission.LowResolution, security.Printing);
        Assert.False(security.AllowCopy);

        view.ArchiveChecked = true;
        Assert.False(view.SecurityEnabled);
        view.SetPasswords("x", "y", "", "");
        Assert.True(view.CanExport);
        view.Confirm();
        Assert.Null(Assert.IsType<PdfExportChoice>(result).Options.Security);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Round248FormsAndTaggingSwitchesReachTheExporterOptions() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var view = new PdfExportView(new PdfExportDefaults("t", "a", "s", "k", 1), new PulseOffice.Printing.PageRangeParser(), new TextCatalog(UiLanguage.English), new AvaloniaPageCanvasFactory(new DefaultDisplayFonts()));
        object? result = null;
        view.Completed += (_, value) => result = value;
        Assert.True(view.FormsChecked);
        Assert.True(view.TaggedChecked);
        view.FormsChecked = false;
        view.TaggedChecked = false;
        view.Confirm();
        var options = Assert.IsType<PdfExportChoice>(result).Options;
        Assert.False(options.Forms);
        Assert.False(options.Tagged);
    }, CancellationToken.None);

    [Fact]
    public Task Each_password_mismatch_message_sits_under_its_own_repeat_field() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var texts = new TextCatalog(UiLanguage.English);
        var view = new PdfExportView(new PdfExportDefaults("t", "a", "s", "k", 1), new PulseOffice.Printing.PageRangeParser(), texts, new AvaloniaPageCanvasFactory(new DefaultDisplayFonts()));
        view.SetPasswords("open", "opne", "", "");
        var mismatch = texts["pdf.security.mismatch"];
        var controls = view.GetLogicalDescendants().OfType<Control>().ToList();
        var passwords = controls.OfType<TextBox>().Where(box => box.PasswordChar == '\u2022').ToList();
        var shown = controls.OfType<TextBlock>().Where(block => block.IsVisible && block.Text == mismatch).ToList();
        var message = Assert.Single(shown);
        var at = controls.IndexOf(message);
        Assert.True(controls.IndexOf(passwords[1]) < at && at < controls.IndexOf(passwords[2]));

        view.SetPasswords("open", "open", "perm", "prem");
        controls = view.GetLogicalDescendants().OfType<Control>().ToList();
        message = Assert.Single(controls.OfType<TextBlock>(), block => block.IsVisible && block.Text == mismatch);
        Assert.True(controls.IndexOf(message) > controls.IndexOf(passwords[3]));
    }, CancellationToken.None);

    private sealed class DefaultDisplayFonts : PulseOffice.UI.Controls.Fonts.IDisplayFonts
    {
        public Avalonia.Media.FontFamily Resolve(string? family) => Avalonia.Media.FontFamily.Default;

        public string? Effective(string? family) => family;
    }
}

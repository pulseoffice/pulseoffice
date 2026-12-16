using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using PulseOffice.Document.Embedding;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Formatting;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class FormatPanelProtectionTests
{
    private sealed class Target : IProtectedFormatTarget
    {
        public bool Protected { get; set; }

        public string Identity => "shape";

        public object State => Protected;

        public EmbeddedObject? Content => null;

        public void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change)
        {
        }
    }

    private sealed class Selection(IFormatTarget target) : IFormatSelection
    {
        public IFormatTarget? Current => target;

        public bool ReadOnly => false;

        public event EventHandler? Changed;

        public void Raise() => Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Fill : IFormatSectionProvider
    {
        public IEnumerable<FormatSection> Sections(IFormatTarget target) => [new FormatSection("fill", () => new TextBox())];
    }

    [Fact]
    public Task Protecting_the_sheet_disables_the_open_panel_and_says_why() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var target = new Target();
        var selection = new Selection(target);
        var panel = new FormatPanel(new FormatPanelServices(selection, [new Fill()], new FormatEditRounds(), new FormatPanelRequests(), new TextCatalog(UiLanguage.English)));
        var window = new Window { Content = panel };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Null(panel.ProtectionNotice);

        target.Protected = true;
        selection.Raise();

        var texts = new TextCatalog(UiLanguage.English);
        Assert.Equal(texts["format.protectedObject"], panel.ProtectionNotice!.Text);
        Assert.DoesNotContain("sheet", texts["format.protectedObject"], StringComparison.OrdinalIgnoreCase);
        var expander = Assert.Single(panel.GetLogicalDescendants().OfType<Expander>());
        Assert.False(((Control)expander.Content!).IsEnabled);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Protection_takes_effect_even_while_a_field_of_the_panel_has_focus() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var target = new Target();
        var selection = new Selection(target);
        var panel = new FormatPanel(new FormatPanelServices(selection, [new Fill()], new FormatEditRounds(), new FormatPanelRequests(), new TextCatalog(UiLanguage.English)));
        var window = new Window { Content = panel };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var expander = Assert.Single(panel.GetLogicalDescendants().OfType<Expander>());
        expander.IsExpanded = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(panel.GetLogicalDescendants().OfType<TextBox>().Single().Focus());

        target.Protected = true;
        selection.Raise();

        Assert.NotNull(panel.ProtectionNotice);
        Assert.False(((Control)Assert.Single(panel.GetLogicalDescendants().OfType<Expander>()).Content!).IsEnabled);
        window.Close();
    }, CancellationToken.None);
}

using PulseOffice.Testing;
using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Templates;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round370TemplateAccentTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task The_dialog_accent_follows_the_selected_template_module() => headless.Session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var texts = provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>();
        TemplateCard[] cards =
        [
            new("deck", "Pitch", ModuleKind.Presentations.ToString(), "Deck", "#DC2626", null, () => null),
            new("budget", "Budget", ModuleKind.Sheets.ToString(), "Ledger", "#16A34A", null, () => null),
        ];
        var view = new TemplateGalleryView(cards, texts, new PulseOffice.UI.Controls.Galleries.GalleryNavigator(),
            provider.GetRequiredService<PulseOffice.UI.Controls.Printing.IPageCanvasFactory>(), initialModule: ModuleKind.Presentations.ToString());
        Dispatcher.UIThread.RunJobs();
        var changes = 0;
        view.AccentModuleChanged += (_, _) => changes++;

        Assert.Equal(ModuleKind.Presentations, view.AccentModule);
        view.Filter.SelectKey(ModuleKind.Sheets.ToString());
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(ModuleKind.Sheets, view.AccentModule);
        Assert.Equal(1, changes);
    }, CancellationToken.None);
}

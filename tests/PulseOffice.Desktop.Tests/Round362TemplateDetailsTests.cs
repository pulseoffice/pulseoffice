using PulseOffice.Testing;
using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Templates;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round362TemplateDetailsTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task A_built_in_template_shows_no_modification_date() => headless.Session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var texts = provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>();
        var card = new TemplateCard("budget", "Budget", "Sheets", "Ledger", "#16A34A", null, () => null);

        var view = new TemplateGalleryView([card], texts, new PulseOffice.UI.Controls.Galleries.GalleryNavigator(),
            provider.GetRequiredService<PulseOffice.UI.Controls.Printing.IPageCanvasFactory>());
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(texts["template.builtIn"], view.Details);
    }, CancellationToken.None);
}

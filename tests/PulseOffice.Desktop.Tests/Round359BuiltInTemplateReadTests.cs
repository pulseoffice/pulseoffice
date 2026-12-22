using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round359BuiltInTemplateReadTests(HeadlessDesktopSession headless)
{
    private readonly UiThreadSession _session = headless.Session;

    [Fact]
    public Task Every_built_in_template_opens_with_its_module_and_has_a_first_page() => _session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var library = provider.GetRequiredService<ITemplateLibrary>();

        var builtIn = library.Entries().Where(entry => entry.BuiltIn).ToList();

        Assert.Equal(5, builtIn.Count);
        Assert.All(builtIn, entry => Assert.True(library.ModuleFor(entry.Path)?.Module == entry.Module, entry.Name));
        Assert.All(builtIn, entry => Assert.True(library.FirstPages(entry)?.PageCount > 0, entry.Name));
    }, CancellationToken.None);
}

using PulseOffice.Documents.UI;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioRibbonOptionTests
{
    private static readonly CommandContext Context = new(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen);

    private static void Run(IEnumerable<CommandDefinition> commands, string id, object? argument = null) =>
        commands.Single(command => command.Id.Value == id).Execute(Context with { Argument = argument }, CancellationToken.None).GetAwaiter().GetResult();

    [Fact]
    public void Title_page_options_live_on_the_ribbon_and_set_what_the_next_title_page_uses()
    {
        var options = new FolioToolOptions();
        var commands = new FolioTitlePageCommands(new ActiveFolioContext(), null!, options, null!, null!, null!, null!).GetCommands().ToList();

        Run(commands, "folio.format.titlePage.count", 3.0);
        Run(commands, "folio.format.titlePage.restart");
        Run(commands, "folio.format.titlePage.start", 5.0);
        Run(commands, "folio.format.titlePage.style", "Index");

        Assert.Equal((3, true, 5, "Index"), (options.TitlePageCount, options.TitlePageRestart, options.TitlePageStart, options.TitlePageStyle));
        Assert.All(commands.Where(command => command.Id.Value.StartsWith("folio.format.titlePage.", StringComparison.Ordinal) && command.Id.Value != "folio.format.titlePage.convert"),
            command => Assert.Equal(CommandSurface.Ribbon, command.Surface));
    }

    [Fact]
    public void AutoAbstract_levels_and_paragraphs_are_ribbon_numbers_within_their_limits()
    {
        var options = new FolioToolOptions();
        var commands = new FolioSendCommands(new ActiveFolioContext(), new FolioSendServices(null!, null!, null!, null!, null!, options, null!, null!)).GetCommands().ToList();

        Run(commands, "folio.file.abstract.levels", 12.0);
        Run(commands, "folio.file.abstract.paragraphs", 2.0);

        Assert.Equal((10, 2), (options.AbstractLevels, options.AbstractParagraphs));
    }
}

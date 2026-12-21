using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Commands.Shortcuts;
using Xunit;

namespace PulseOffice.UI.Commands.Tests;

public sealed class PaletteSearchTests
{
    private readonly FakeTextCatalog _texts = new();

    private CommandDefinition Command(string id, string title, string? keywords = null, string? menuPath = null)
    {
        _texts.Add($"command.{id}.title", title);
        if (keywords is not null) _texts.Add($"command.{id}.keywords", keywords);

        return new CommandDefinition
        {
            Id = new CommandId(id),
            MenuPath = menuPath,
            Surface = CommandSurface.Palette,
            Module = ModuleKind.Presentations,
            Execute = (_, _) => Task.CompletedTask,
        };
    }

    private CommandRegistry Registry(params CommandDefinition[] commands)
    {
        var registry = new CommandRegistry(_texts);
        registry.RegisterRange(commands);
        return registry;
    }

    private static CommandContext Deck() => new(ModuleKind.Presentations, SelectionKind.None, DocumentState.DocumentOpen);

    [Fact]
    public void Un_sinonimo_di_piu_parole_trova_il_comando_anche_con_le_preposizioni()
    {
        var registry = Registry(
            Command("deck.slideSize", "Formato diapositiva…", "misura della diapositiva, proporzioni"),
            Command("deck.slide.add", "Nuova diapositiva"));

        var results = registry.Search("Misura della diapositiva", Deck()).ToList();

        Assert.Equal("deck.slideSize", results[0].Id.Value);
    }

    [Fact]
    public void A_word_in_the_menu_trail_outranks_the_same_letters_inside_a_keyword()
    {
        _texts.Add("menu.insert", "Inserisci");
        _texts.Add("menu.insert.chart", "Grafico");
        var registry = Registry(
            Command("ledger.spelling.check", "Ortografia…", "correttore, controllo ortografico"),
            Command("ledger.chart.column", "Istogramma", menuPath: "insert/chart"));

        var results = registry.Search("grafico", Deck()).ToList();

        Assert.Equal("ledger.chart.column", results[0].Id.Value);
        Assert.Equal(2, results.Count);
    }

    [Fact]
    public void An_exact_title_ranks_first_even_when_its_command_is_disabled()
    {
        var registry = Registry(
            Command("deck.data", "Data") with { RequiredSelection = SelectionKind.TextRange },
            Command("deck.dataFormat", "Data format"));

        var results = registry.Search("data", Deck()).ToList();

        Assert.Equal(["deck.data", "deck.dataFormat"], results.Select(command => command.Id.Value));
    }

    [Fact]
    public void La_ricerca_ignora_maiuscole_e_accenti()
    {
        var registry = Registry(Command("deck.present", "Présentation à l'écran"));

        Assert.Single(registry.Search("presentation a l'ecran", Deck()));
        Assert.Single(registry.Search("ÉCRAN", Deck()));
    }

    [Fact]
    public void La_categoria_e_la_radice_del_menu_tradotta()
    {
        _texts.Add("menu.format", "Formato");
        var registry = Registry(Command("deck.slideSize", "Formato diapositiva…", menuPath: "format/slide"));

        var presented = registry.Present(registry.Find(new CommandId("deck.slideSize"))!);

        Assert.Equal("Formato", presented.Category);
        Assert.Equal("format", registry.CategoryKeyOf(presented.Command));
    }

    [Theory]
    [InlineData(true, "Ctrl+Shift+P", new[] { "⇧", "⌘", "P" })]
    [InlineData(false, "Ctrl+Shift+P", new[] { "Ctrl", "Shift", "P" })]
    [InlineData(false, "Ctrl+Plus", new[] { "Ctrl", "+" })]
    public void La_scorciatoia_si_scompone_in_tasti(bool macOS, string gesture, string[] keys) =>
        Assert.Equal(keys, GestureNotation.ForSystem(macOS).Keys(gesture));

    [Fact]
    public void A_disabled_command_is_found_after_the_enabled_ones_with_the_reason()
    {
        _texts.Add("palette.unavailable.readOnly", "read-only");
        var registry = Registry(
            Command("deck.bold", "Grassetto", "neretto") with { ForbiddenState = DocumentState.ReadOnly },
            Command("deck.boldFont", "Neretto del carattere"));
        var readOnly = new CommandContext(ModuleKind.Presentations, SelectionKind.None, DocumentState.DocumentOpen | DocumentState.ReadOnly);

        var results = registry.Search("neretto", readOnly).ToList();

        Assert.Equal(["deck.boldFont", "deck.bold"], results.Select(command => command.Id.Value));
        Assert.Equal("read-only", registry.Present(results[1], readOnly).Unavailable);
        Assert.True(registry.Present(results[0], readOnly).IsAvailable);
    }

    [Theory]
    [InlineData("validita")]
    [InlineData("VALIDITÀ")]
    public void Accents_do_not_matter_in_a_synonym(string query) =>
        Assert.Single(Registry(Command("data.validation", "Convalida dei dati…", "validazione, validità")).Search(query, Deck()));

    [Fact]
    public void The_palette_shows_the_title_of_the_moment()
    {
        _texts.Add("stop", "Stop recording");
        var command = Command("record", "Record a macro") with { TitleKeyWhen = _ => "stop" };

        Assert.Equal("Stop recording", Registry(command).Present(command, Deck()).Title);
    }
}

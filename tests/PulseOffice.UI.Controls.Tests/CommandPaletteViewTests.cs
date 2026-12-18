using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Commands.Shortcuts;
using PulseOffice.UI.Controls.Shortcuts;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class CommandPaletteViewTests
{
    private static CommandPresentation Item(string id, string title, string? gesture = null, string? category = null) =>
        new(new CommandDefinition { Id = new CommandId(id), Execute = (_, _) => Task.CompletedTask }, title, null, null, gesture)
        {
            Category = category,
        };

    private static readonly IGestureNotation Notation = GestureNotation.ForSystem(macOS: false);

    private static (CommandPaletteView Palette, Window Window) Open(Func<string, IReadOnlyList<CommandPaletteSection>> sections)
    {
        var palette = new CommandPaletteView(sections, new IconCatalog(), Notation, "Cerca", "Nessun comando corrisponde");
        var window = new Window { Content = palette, Width = 700, Height = 520 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (palette, window);
    }

    [Fact]
    public Task Senza_risultati_la_tavolozza_lo_dice() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var (palette, window) = Open(_ => []);

        Assert.True(palette.ShowsNoMatches);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task A_tavolozza_vuota_i_recenti_stanno_in_testa_e_le_frecce_saltano_le_intestazioni() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var (palette, window) = Open(query => query.Length > 0
            ? [new CommandPaletteSection(null, [Item("b", "Bordi")])]
            :
            [
                new CommandPaletteSection("Recenti", [Item("a", "Apri")]),
                new CommandPaletteSection("Formato", [Item("b", "Bordi"), Item("c", "Colore")]),
            ]);

        Assert.IsType<CommandPaletteHeader>(palette.Entries[0]);
        Assert.Equal("a", palette.Selected?.Command.Id.Value);

        palette.Move(1);
        Assert.Equal("b", palette.Selected?.Command.Id.Value);

        palette.Move(-1);
        Assert.Equal("a", palette.Selected?.Command.Id.Value);

        palette.Query = "bor";
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotContain(palette.Entries, entry => entry is CommandPaletteHeader);
        Assert.Equal("b", palette.Selected?.Command.Id.Value);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task La_scorciatoia_e_disegnata_in_tasti_e_Invio_sceglie() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var (palette, window) = Open(_ => [new CommandPaletteSection(null, [Item("p", "Stampa…", "Ctrl+P", "File")])]);
        object? chosen = null;
        palette.Completed += (_, value) => chosen = value;

        var caps = window.GetVisualDescendants().OfType<KeyCapsView>().Single();
        Assert.Equal(["Ctrl", "P"], caps.Keys);

        palette.Commit();
        Assert.Equal("p", Assert.IsType<CommandDefinition>(chosen).Id.Value);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Invio_su_una_voce_disattivata_non_esegue_un_altro_comando() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var disabled = Item("shape", "Modifica forma") with { Unavailable = "Nessuna forma selezionata" };
        var (palette, window) = Open(_ => [new CommandPaletteSection(null, [disabled, Item("painter", "Copia formato")])]);
        object? chosen = null;
        palette.Completed += (_, value) => chosen = value;

        Assert.Equal("shape", palette.Selected?.Command.Id.Value);
        palette.Commit();
        Assert.Null(chosen);
        Assert.Contains("Nessuna forma selezionata", palette.Reason);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Enter_runs_the_first_match_even_when_the_list_lost_its_selection() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var (palette, window) = Open(_ => [new CommandPaletteSection(null, [Item("g", "Griglia")])]);
        object? chosen = null;
        palette.Completed += (_, command) => chosen = command;

        palette.GetVisualDescendants().OfType<ListBox>().Single().SelectedIndex = -1;
        palette.Commit();

        Assert.Equal("g", (chosen as CommandDefinition)?.Id.Value);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Enter_commits_even_when_the_search_box_swallows_the_key() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var (palette, window) = Open(_ => [new CommandPaletteSection(null, [Item("import", "Importa dati esterni")])]);
        CommandDefinition? chosen = null;
        palette.Completed += (_, command) => chosen = command as CommandDefinition;
        var box = palette.GetVisualDescendants().OfType<TextBox>().First();
        box.AddHandler(Avalonia.Input.InputElement.KeyDownEvent, (_, e) => e.Handled = true, Avalonia.Interactivity.RoutingStrategies.Tunnel);

        box.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Enter, Source = box });

        Assert.Equal("import", chosen?.Id.Value);
        window.Close();
    }, CancellationToken.None);
}

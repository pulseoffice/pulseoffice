using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Formulas;
using PulseOffice.Formulas.Editor;
using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FormulaEditorListTests
{
    [Fact]
    public Task The_list_shows_and_finds_symbols_by_their_localized_name() => FolioScene.Session.Dispatch(() =>
    {
        var catalog = new FormulaCatalog();
        var texts = new FormulaEditorTexts(catalog).Build(new TextCatalog(UiLanguage.Italian));
        var (entry, name) = catalog.All
            .Select(candidate => (candidate, name: texts.TryGetValue("item." + candidate.Id, out var named) ? named : null))
            .First(pair => pair.name is { Length: > 0 } named && !pair.candidate.Id.Contains(named, StringComparison.OrdinalIgnoreCase)
                && !catalog.Search(named).Contains(pair.candidate));
        var view = new FormulaEditorView(string.Empty, texts, catalog: catalog);
        var window = new Window { Content = view, Width = 900, Height = 700 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var list = view.GetVisualDescendants().OfType<ListBox>().First(box => box.ItemsSource is IEnumerable<FormulaEntry>);

        view.GetVisualDescendants().OfType<TextBox>().First(box => box.PlaceholderText == texts["search"]).Text = name;
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.Contains(entry, list.ItemsSource!.Cast<FormulaEntry>());
        Assert.Contains(list.GetVisualDescendants().OfType<TextBlock>(), block => block.Text == name);
        window.Close();
    }, CancellationToken.None);
}

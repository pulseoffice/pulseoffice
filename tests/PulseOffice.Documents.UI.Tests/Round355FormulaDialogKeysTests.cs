using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Formulas;
using PulseOffice.Formulas.Editor;
using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round355FormulaDialogKeysTests
{
    [Fact]
    public Task The_formula_field_takes_the_first_focus_and_tab_leaves_it() => FolioScene.Session.Dispatch(() =>
    {
        var catalog = new FormulaCatalog();
        var view = new FormulaEditorView("x", new FormulaEditorTexts(catalog).Build(new TextCatalog(UiLanguage.Italian)), catalog: catalog);
        var window = new Window { Content = view, Width = 900, Height = 700 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.NotNull(view.InitialFocus);
        view.InitialFocus!.Focus();

        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(view.InitialFocus.IsFocused);
        Assert.Equal("x", view.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().Single().Text);
        window.Close();
    }, CancellationToken.None);
}

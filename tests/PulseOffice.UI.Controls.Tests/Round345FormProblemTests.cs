using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round345FormProblemTests
{
    [Fact]
    public Task A_field_problem_shows_beside_the_field_and_keeps_the_form_open() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var texts = new TextCatalog(UiLanguage.English);
        var form = new FormPromptView("Intro",
        [
            new TextField("password", "Password"),
            new TextField("confirm", "Confirm") { Problem = values => Equals(values["password"], values["confirm"]) ? null : "Different" },
        ], texts);
        var window = new Window { Content = form };
        window.Show();
        var boxes = form.GetVisualDescendants().OfType<TextBox>().ToList();
        boxes[0].Text = "a";
        boxes[1].Text = "b";

        Assert.False(await form.ValidateAsync());
        Assert.Contains(form.GetVisualDescendants().OfType<TextBlock>(), block => block.Text == "Different" && block.IsVisible);
        window.Close();
    }, CancellationToken.None);
}

using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.UI.Commands.Tests;

public sealed class LettersInSearchTests
{
    [Theory]
    [InlineData("Satır ekle", "satir")]
    [InlineData("Wyłącz", "wylacz")]
    [InlineData("Største", "storste")]
    [InlineData("Perché", "perche")]
    public void Commands_are_found_without_the_letters_of_the_language(string title, string typed)
    {
        var texts = new FakeTextCatalog();
        texts.Add("command.test.a.title", title);
        var registry = new CommandRegistry(texts);
        registry.Register(new CommandDefinition { Id = new CommandId("test.a"), Module = ModuleKind.Shell, Surface = CommandSurface.Palette, Execute = (_, _) => Task.CompletedTask });

        Assert.Single(registry.Search(typed, new CommandContext(ModuleKind.Shell, SelectionKind.None, DocumentState.None)));
    }

    [Fact]
    public void Key_tips_use_the_latin_letter_of_a_dotless_i()
    {
        var assigner = new KeyTipAssigner();

        Assert.Equal(["I"], assigner.Assign(["Işık"]));
        Assert.Equal('I', assigner.Typed("ı"));
    }
}

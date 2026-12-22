using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Shell;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round339DeckTextEscapeTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task Esc_in_shape_text_leaves_the_shape_selected() => headless.Session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        try
        {
            var workspace = provider.GetRequiredService<IDocumentWorkspace>();
            await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId("shell.file.new.presentations"))!, workspace.Context);
            Dispatcher.UIThread.RunJobs();
            var target = provider.GetRequiredService<IActiveDeckContext>().Target!;
            var box = new TextElement
            {
                Id = "titolo",
                Bounds = new DocumentRect(Twip.FromCentimeters(2), Twip.FromCentimeters(2), Twip.FromCentimeters(8), Twip.FromCentimeters(3)),
                Text = new RichText(PlaceholderRole.Free, [new TextParagraph("Titolo")]),
            };
            target.Actions.InsertElement(target.CurrentSlide()!, box);
            target.Select([box]);
            target.EditText(box.Id);
            Dispatcher.UIThread.RunJobs();
            var editor = Assert.IsAssignableFrom<TextBox>(TopLevel.GetTopLevel(window)!.FocusManager!.GetFocusedElement());

            editor.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = editor });
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(box.Id, target.Selected()?.Id);
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);
}

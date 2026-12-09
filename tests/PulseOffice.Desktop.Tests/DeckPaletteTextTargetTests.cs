using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Shell;
using PulseOffice.Text.Redaction;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Prompts;
using PulseOffice.UI.Controls.Text;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class DeckPaletteTextTargetTests(HeadlessDesktopSession headless)
{
    private sealed class CompanionBox : TextBox, ITextEditingCompanion;

    private sealed class FocusStealingPrompt(Func<Panel> host) : IRedactionPrompt
    {
        public string? Question { get; private set; }

        public Task<bool> ConfirmAsync(string question, string titleKey, CancellationToken ct)
        {
            Question = question;
            var modal = new Button();
            host().Children.Add(modal);
            modal.Focus();
            Dispatcher.UIThread.RunJobs();
            host().Children.Remove(modal);
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<RedactionPattern>?> ChoosePatternsAsync(string titleKey, string explanationKey, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<RedactionPattern>?>(null);
    }

    [Fact]
    public Task Redact_from_the_palette_masks_only_the_selected_word() => headless.Session.Dispatch(async () =>
    {
        Panel? host = null;
        FocusStealingPrompt? prompt = null;
        var services = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable());
        services.AddSingleton<IRedactionPrompt>(provider => prompt = new FocusStealingPrompt(() => host!));
        await using var provider = services.BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        host = window.WorkspaceHost;
        window.Show();
        try
        {
            var workspace = provider.GetRequiredService<IDocumentWorkspace>();
            var executor = provider.GetRequiredService<CommandExecutor>();
            await executor.ExecuteAsync(registry.Find(new CommandId("shell.file.new.presentations"))!, workspace.Context);
            Dispatcher.UIThread.RunJobs();
            var target = provider.GetRequiredService<IActiveDeckContext>().Target!;
            var box = new TextElement
            {
                Id = "codice",
                Bounds = new DocumentRect(Twip.FromCentimeters(2), Twip.FromCentimeters(2), Twip.FromCentimeters(8), Twip.FromCentimeters(3)),
                Text = new RichText(PlaceholderRole.Free, [new TextParagraph("Codice 85598") { Runs = [new TextRun("Codice 85598")] }]),
            };
            target.Actions.InsertElement(target.CurrentSlide()!, box);
            target.Select([box]);
            target.EditText(box.Id);
            Dispatcher.UIThread.RunJobs();

            var editor = Assert.IsAssignableFrom<TextBox>(TopLevel.GetTopLevel(window)!.FocusManager!.GetFocusedElement());
            editor.SelectionStart = 7;
            editor.SelectionEnd = 12;
            var palette = new CompanionBox();
            host.Children.Add(palette);
            palette.Focus();
            Dispatcher.UIThread.RunJobs();
            host.Children.Remove(palette);
            editor.Focus();
            Dispatcher.UIThread.RunJobs();

            await executor.ExecuteAsync(registry.Find(new CommandId("deck.tools.redact"))!, workspace.Context);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>()["redact.deck.selectionQuestion"], prompt?.Question);
            var text = ((TextElement)target.CurrentSlide()!.Find(box.Id)!).Text.PlainText;
            Assert.StartsWith("Codice ", text, StringComparison.Ordinal);
            Assert.DoesNotContain("85598", text, StringComparison.Ordinal);
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);

    [Fact]
    public Task Move_up_from_the_palette_moves_the_caret_paragraph() => headless.Session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        try
        {
            var workspace = provider.GetRequiredService<IDocumentWorkspace>();
            var executor = provider.GetRequiredService<CommandExecutor>();
            await executor.ExecuteAsync(registry.Find(new CommandId("shell.file.new.presentations"))!, workspace.Context);
            Dispatcher.UIThread.RunJobs();
            var target = provider.GetRequiredService<IActiveDeckContext>().Target!;
            var box = new TextElement
            {
                Id = "elenco",
                Bounds = new DocumentRect(Twip.FromCentimeters(2), Twip.FromCentimeters(2), Twip.FromCentimeters(8), Twip.FromCentimeters(4)),
                Text = new RichText(PlaceholderRole.Free, [new TextParagraph("uno"), new TextParagraph("due"), new TextParagraph("tre")]),
            };
            target.Actions.InsertElement(target.CurrentSlide()!, box);
            target.Select([box]);
            target.EditText(box.Id);
            Dispatcher.UIThread.RunJobs();

            var editor = Assert.IsAssignableFrom<TextBox>(TopLevel.GetTopLevel(window)!.FocusManager!.GetFocusedElement());
            editor.CaretIndex = editor.Text!.Length;
            var palette = new CompanionBox();
            window.WorkspaceHost.Children.Add(palette);
            palette.Focus();
            Dispatcher.UIThread.RunJobs();
            window.WorkspaceHost.Children.Remove(palette);
            editor.Focus();
            Dispatcher.UIThread.RunJobs();

            await executor.ExecuteAsync(registry.Find(new CommandId("deck.paragraph.moveUp"))!, workspace.Context);
            Dispatcher.UIThread.RunJobs();

            var paragraphs = ((TextElement)target.CurrentSlide()!.Find(box.Id)!).Text.Paragraphs.Select(paragraph => paragraph.Text);
            Assert.Equal(["uno", "tre", "due"], paragraphs);
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);
}

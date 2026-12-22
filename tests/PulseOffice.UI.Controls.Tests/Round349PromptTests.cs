using Avalonia.Controls;
using PulseOffice.Localization;
using PulseOffice.Security;
using PulseOffice.UI.Controls.Prompts;
using PulseOffice.UI.Controls.Services;
using System.Security.Cryptography.X509Certificates;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round349PromptTests
{
    [Fact]
    public Task An_office_open_xml_document_is_not_offered_openpgp_recipients() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var dialogs = new Dialogs(new() { ["method"] = 1, ["password"] = string.Empty, ["confirm"] = string.Empty });
        var prompt = new DocumentPasswordPrompt(dialogs, null!, new TextCatalog(UiLanguage.English));

        var answer = await prompt.AskProtectionAsync("a.docx", isProtected: true, allowsRecipients: false, OpenPgpKeyProblem.None, CancellationToken.None);

        Assert.Equal(new PasswordRequest(null), answer);
    }, CancellationToken.None);

    [Fact]
    public Task The_signature_picker_starts_from_the_file_chosen_last_time() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var choices = new Choices { Last = new CertificateChoiceMemory(true, "/keys/me.pfx", null) };
        var picker = new CertificatePicker(choices, new TextCatalog(UiLanguage.English));

        Assert.True(await picker.ResolveAsync());

        Assert.Equal("/keys/me.pfx", choices.Opened);
        Assert.Equal(new CertificateChoiceMemory(true, "/keys/me.pfx", null), choices.Last);
    }, CancellationToken.None);

    [Theory]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.Italian)]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.Spanish)]
    [InlineData(UiLanguage.French)]
    public void Template_and_epub_texts_take_the_menu_path_and_a_short_language_label(UiLanguage language)
    {
        var texts = new TextCatalog(language);

        Assert.Contains("SAVE-PATH", texts.Format("template.empty.explanation", "folder", "SAVE-PATH"), StringComparison.Ordinal);
        Assert.DoesNotContain("(", texts["folio.export.epub.language"], StringComparison.Ordinal);
        Assert.Contains("-", texts["folio.export.epub.languageHint"], StringComparison.Ordinal);
        Assert.Contains("{2}", texts["folio.export.losses"], StringComparison.Ordinal);
    }

    private sealed class Choices : ICertificateChoices
    {
        public string? Opened { get; private set; }

        public CertificateChoiceMemory? Last { get; set; }

        public IReadOnlyList<X509Certificate2> Installed() => [];

        public Task<string?> BrowseAsync() => Task.FromResult<string?>(null);

        public Task<CertificateFileReading> OpenAsync(string path, string password)
        {
            Opened = path;
            return Task.FromResult(new CertificateFileReading(CertificateFileStatus.Opened));
        }
    }

    private sealed class Dialogs(Dictionary<string, object> answer) : IDialogService
    {
        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default) =>
            Task.FromResult((TResult?)(object)answer);

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result)
        {
        }
    }
}

using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Documents;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Formats;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.Packaging.Encryption;
using PulseOffice.Localization;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round404TemplateStylesTests
{
    private sealed class Gate(UnlockOutcome outcome) : IDocumentPasswordGate
    {
        public int Asked { get; private set; }

        public Task<(UnlockOutcome Outcome, UnlockedDocument? Document)> UnlockAsync(MemoryStream buffer, string documentName, CancellationToken ct)
        {
            Asked++;
            return Task.FromResult<(UnlockOutcome, UnlockedDocument?)>((outcome, outcome == UnlockOutcome.Unlocked ? new UnlockedDocument(buffer, null) : null));
        }

        public Task<ProtectionChoice?> ChooseProtectionAsync(string documentName, bool isProtected, bool allowsRecipients, CancellationToken ct) => throw new NotSupportedException();

        public bool CanProtect(MemoryStream package, OdfProtection protection) => false;

        public bool CanProtectFile(string path) => false;

        public bool IsProtected(string path) => false;

        public MemoryStream Protect(MemoryStream package, OdfProtection protection) => throw new NotSupportedException();

        public Task<bool> CommitAsync(MemoryStream package, OdfProtection? protection, Func<MemoryStream, Task> commit) => throw new NotSupportedException();
    }

    private readonly NotificationCenter _center = new(TimeProvider.System);

    private FolioTemplateStyles Reader(Gate gate)
    {
        var texts = new TextCatalog(UiLanguage.English);
        var registry = new TextDocumentFormatRegistry([new OdtReader()], [new OdtWriter()], new PulseOffice.Formats.Intake.DocumentIntake());
        var status = new StatusBarService(TimeProvider.System, _center, new NotificationHistory(TimeProvider.System));
        return new FolioTemplateStyles(registry, gate, status, texts, new DiagnosticTexts(texts), NullLogger<FolioTemplateStyles>.Instance);
    }

    [Fact]
    public async Task An_unreadable_template_is_reported_as_an_error()
    {
        var gate = new Gate(UnlockOutcome.Unlocked);

        var styles = await Reader(gate).ReadAsync("junk.odt", new MemoryStream("not a document"u8.ToArray()), CancellationToken.None);

        Assert.Null(styles);
        Assert.Equal(1, gate.Asked);
        Assert.Equal(NotificationSeverity.Error, Assert.Single(_center.Visible).Notification.Severity);
    }

    [Fact]
    public async Task A_template_the_password_gate_cannot_open_is_reported_and_a_cancel_is_silent()
    {
        Assert.Null(await Reader(new Gate(UnlockOutcome.Unsupported)).ReadAsync("locked.odt", new MemoryStream([1, 2]), CancellationToken.None));
        Assert.Single(_center.Visible);

        Assert.Null(await Reader(new Gate(UnlockOutcome.Cancelled)).ReadAsync("locked.odt", new MemoryStream([1, 2]), CancellationToken.None));
        Assert.Single(_center.Visible);
    }

    [Fact]
    public async Task A_readable_template_gives_its_styles()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Styles.Paragraph.Replace(new ParagraphStyle("Round404"));
        using var stream = new MemoryStream();
        new OdtWriter().Write(document, stream);
        stream.Position = 0;

        var styles = await Reader(new Gate(UnlockOutcome.Unlocked)).ReadAsync("template.odt", stream, CancellationToken.None);

        Assert.NotNull(styles?.Paragraph.Find("Round404"));
        Assert.Empty(_center.Visible);
    }
}

using System.IO.Compression;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Formats.Packaging.Encryption;
using PulseOffice.Formats.Packaging.Encryption.Ooxml;
using PulseOffice.Formats.Packaging.Encryption.OpenPgp;
using PulseOffice.UI.Controls.Prompts;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class OoxmlPasswordGateTests
{
    private sealed class QueuedPrompt(params string?[] answers) : IDocumentPasswordPrompt
    {
        private readonly Queue<string?> _answers = new(answers);

        public List<bool> Retries { get; } = [];

        public Task<string?> AskAsync(string documentName, bool retry, CancellationToken ct)
        {
            Retries.Add(retry);
            return Task.FromResult(_answers.Count > 0 ? _answers.Dequeue() : null);
        }

        public Task<SecretKeyAnswer?> AskSecretKeyAsync(string documentName, OpenPgpKeyProblem problem, CancellationToken ct) =>
            Task.FromResult<SecretKeyAnswer?>(null);

        public Task<ProtectionRequest?> AskProtectionAsync(string documentName, bool isProtected, bool allowsRecipients, OpenPgpKeyProblem problem, CancellationToken ct) =>
            Task.FromResult<ProtectionRequest?>(null);
    }

    private static DocumentPasswordGate Gate(IDocumentPasswordPrompt prompt)
    {
        var openPgp = new BouncyCastleOpenPgp();
        return new DocumentPasswordGate(new OdfPackageEncryption(), new OoxmlPackageEncryption(new CompoundFile()), prompt, openPgp,
            new OpenPgpProtectionFactory(openPgp), NullLogger<DocumentPasswordGate>.Instance);
    }

    private static MemoryStream Docx()
    {
        var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            archive.CreateEntry("[Content_Types].xml");
            archive.CreateEntry("word/document.xml");
        }
        buffer.Position = 0;
        return buffer;
    }

    [Fact]
    public async Task Office_package_is_saved_encrypted_and_opened_after_a_wrong_password()
    {
        using var plain = Docx();
        var gate = Gate(new QueuedPrompt());
        var protection = new PasswordProtection("chiave");
        Assert.True(gate.CanProtect(plain, protection));
        Assert.False(gate.CanProtect(plain, new OpenPgpProtection([], [])));

        MemoryStream? saved = null;
        Assert.True(await gate.CommitAsync(plain, protection, written =>
        {
            saved = new MemoryStream(written.ToArray());
            return Task.CompletedTask;
        }));

        var prompt = new QueuedPrompt("errata", "chiave");
        var (outcome, unlocked) = await Gate(prompt).UnlockAsync(saved!, "a.docx", CancellationToken.None);

        Assert.Equal(UnlockOutcome.Unlocked, outcome);
        Assert.Equal([false, true], prompt.Retries);
        Assert.Equal(plain.ToArray(), unlocked!.Package.ToArray());
        Assert.Equal(protection, unlocked.Protection);
    }
}

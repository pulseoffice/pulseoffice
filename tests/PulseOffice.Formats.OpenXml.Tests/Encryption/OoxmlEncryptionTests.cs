using System.IO.Compression;
using PulseOffice.Formats.Packaging.Encryption;
using PulseOffice.Formats.Packaging.Encryption.Ooxml;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests.Encryption;

public sealed class OoxmlEncryptionTests
{
    private const string SamplePassword = "Password1234_";
    private readonly OoxmlPackageEncryption _encryption = new(new CompoundFile());

    [Theory]
    [InlineData("word/document.xml")]
    [InlineData("xl/workbook.xml")]
    [InlineData("ppt/presentation.xml")]
    public void Encrypted_package_round_trips_with_the_password(string part)
    {
        var plain = Package(part, 5000);
        using var encrypted = _encryption.Encrypt(new MemoryStream(plain), "segreto");

        Assert.True(_encryption.IsEncrypted(encrypted));
        Assert.False(_encryption.IsOfficeOpenXml(encrypted));
        var result = _encryption.Decrypt(encrypted, "segreto");

        Assert.Equal(OdfDecryptionStatus.Decrypted, result.Status);
        Assert.Equal(plain, result.Package!.ToArray());
        Assert.Equal(new PasswordProtection("segreto"), result.Protection);
    }

    [Fact]
    public void Wrong_password_is_reported()
    {
        using var encrypted = _encryption.Encrypt(new MemoryStream(Package("word/document.xml", 10)), "giusta");

        Assert.Equal(OdfDecryptionStatus.WrongPassword, _encryption.Decrypt(encrypted, "sbagliata").Status);
    }

    [Fact]
    public void Tampered_package_fails_the_integrity_check()
    {
        var compound = new CompoundFile();
        using var encrypted = _encryption.Encrypt(new MemoryStream(Package("xl/workbook.xml", 10)), "giusta");
        var root = compound.Read(encrypted);
        var package = root.Find("EncryptedPackage")!.Content!;
        package[^1] ^= 0x01;
        using var tampered = new MemoryStream();
        compound.Write(root, tampered);

        Assert.Equal(OdfDecryptionStatus.Corrupted, _encryption.Decrypt(tampered, "giusta").Status);
    }

    [Fact]
    public void Plain_packages_and_other_compound_files_are_not_encrypted()
    {
        using var zip = new MemoryStream(Package("word/document.xml", 10));
        using var compound = new MemoryStream();
        new CompoundFile().Write(CompoundNode.Storage("Root Entry", CompoundNode.Stream("WordDocument", new byte[5000])), compound);

        Assert.False(_encryption.IsEncrypted(zip));
        Assert.True(_encryption.IsOfficeOpenXml(zip));
        Assert.False(_encryption.IsEncrypted(compound));
    }

    [Fact]
    public void Compound_file_keeps_nested_storages_and_large_streams()
    {
        var compound = new CompoundFile();
        var large = Enumerable.Range(0, 7_500_000).Select(i => (byte)i).ToArray();
        var root = CompoundNode.Storage("Root Entry",
            CompoundNode.Storage("\u0006DataSpaces", CompoundNode.Stream("Version", [1, 2, 3]), CompoundNode.Storage("Empty")),
            CompoundNode.Stream("Big", large),
            CompoundNode.Stream("Zero", []),
            CompoundNode.Stream("Small", new byte[4095]));
        using var written = new MemoryStream();
        compound.Write(root, written);

        var read = compound.Read(written);

        Assert.Equal(large, read.Find("Big")!.Content);
        Assert.Empty(read.Find("Zero")!.Content!);
        Assert.Equal(4095, read.Find("Small")!.Content!.Length);
        Assert.Equal([1, 2, 3], read.Find("\u0006DataSpaces")!.Find("Version")!.Content);
        Assert.False(read.Find("\u0006DataSpaces")!.Find("Empty")!.IsStream);
    }

    [Theory]
    [InlineData("example_password.docx", "example.docx")]
    [InlineData("ecma376standard_password.docx", "ecma376standard_password_plain.docx")]
    public void Known_samples_decrypt_to_their_plain_packages(string sample, string expected)
    {
        using var file = File.OpenRead(Fixture(sample));

        var result = _encryption.Decrypt(file, SamplePassword);

        Assert.Equal(OdfDecryptionStatus.Decrypted, result.Status);
        Assert.Equal(File.ReadAllBytes(Fixture(expected)), result.Package!.ToArray());
    }

    [Theory]
    [InlineData("example_password.xlsx")]
    [InlineData("ecma376agile_sha1_password.xlsx")]
    public void Known_workbooks_decrypt_to_a_package(string sample)
    {
        using var file = File.OpenRead(Fixture(sample));

        Assert.True(_encryption.IsEncrypted(file));
        Assert.Equal(OdfDecryptionStatus.WrongPassword, _encryption.Decrypt(file, "nope").Status);
        var result = _encryption.Decrypt(file, SamplePassword);

        Assert.Equal(OdfDecryptionStatus.Decrypted, result.Status);
        Assert.True(_encryption.IsOfficeOpenXml(result.Package!));
    }

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", "Encryption", name);

    private static byte[] Package(string part, int size)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var writer = new StreamWriter(archive.CreateEntry("[Content_Types].xml").Open()))
                writer.Write("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"/>");
            using var stream = archive.CreateEntry(part, CompressionLevel.NoCompression).Open();
            stream.Write(Enumerable.Range(0, size).Select(i => (byte)(i * 7)).ToArray());
        }
        return buffer.ToArray();
    }
}

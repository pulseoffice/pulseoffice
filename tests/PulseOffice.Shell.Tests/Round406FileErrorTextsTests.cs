using PulseOffice.Localization;
using PulseOffice.Localization.Languages;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round406FileErrorTextsTests
{
    private const string Target = "/var/data/report.ods";

    public static TheoryData<int> ReadOnlyVolumeCodes => [30, unchecked((int)0x80070013)];

    [Fact]
    public void A_name_or_path_too_long_is_told_with_the_file_name_and_never_the_raw_message()
    {
        var failure = new PathTooLongException("The path '/var/data/report.ods' is too long, or a component of the specified path is too long.");

        foreach (var language in new InterfaceLanguages().Offered.Select(offered => UiLanguage.Of(offered.Tag)))
            foreach (var operation in Enum.GetValues<FileOperation>())
            {
                var text = new FileErrorTexts(new FileFailureClassifier(), new TextCatalog(language)).Describe(failure, Target, operation);
                Assert.DoesNotContain("too long, or a component", text, StringComparison.Ordinal);
                Assert.DoesNotContain("file.error", text, StringComparison.Ordinal);
                Assert.Contains("report.ods", text, StringComparison.Ordinal);
            }
    }

    [Theory]
    [MemberData(nameof(ReadOnlyVolumeCodes))]
    public void A_read_only_file_system_has_its_own_translated_reason(int code)
    {
        Assert.Equal(FileFailureKind.ReadOnlyVolume, new FileFailureClassifier().Classify(new IOException("Read-only file system", code)));
        Assert.Equal(FileFailureKind.InvalidName, new FileFailureClassifier().Classify(new IOException("bad", unchecked((int)0x8007007B))));
        foreach (var language in new InterfaceLanguages().Offered.Select(offered => UiLanguage.Of(offered.Tag)))
            Assert.DoesNotContain("file.error", new FileErrorTexts(new FileFailureClassifier(), new TextCatalog(language)).Describe(new IOException("x", code), Target, FileOperation.Save), StringComparison.Ordinal);
    }
}

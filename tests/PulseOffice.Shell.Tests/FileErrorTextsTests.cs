using PulseOffice.Localization;
using PulseOffice.Localization.Languages;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class FileErrorTextsTests
{
    private readonly FileErrorTexts _texts = new(new FileFailureClassifier(), new TextCatalog(UiLanguage.English));

    private static string Folder => Path.Combine(PulseOffice.Testing.TestTemp.Root, "locked");

    private static string File => Path.Combine(Folder, "budget.ods");

    [Fact]
    public void A_sharing_violation_says_the_file_is_in_use_without_the_raw_exception()
    {
        var failure = new IOException("The process cannot access the file because it is being used by another process.", unchecked((int)0x80070020));

        var text = _texts.Describe(failure, File, FileOperation.Open);

        Assert.Contains("budget.ods", text, StringComparison.Ordinal);
        Assert.DoesNotContain("process cannot access", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_denied_save_names_the_folder_and_never_the_temporary_file()
    {
        var failure = new UnauthorizedAccessException($"Access to the path '{Path.Combine(Folder, ".budget.ods.tmp123")}' is denied.");

        var text = _texts.Describe(failure, File, FileOperation.Save);

        Assert.Contains(Folder, text, StringComparison.Ordinal);
        Assert.DoesNotContain("tmp123", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_failure_kind_has_a_translated_text_in_every_language()
    {
        Exception[] failures =
        [
            new IOException("x", unchecked((int)0x80070020)),
            new UnauthorizedAccessException("x"),
            new FileNotFoundException("x"),
            new IOException("x", unchecked((int)0x80070070)),
        ];
        foreach (var language in new InterfaceLanguages().Offered.Select(offered => UiLanguage.Of(offered.Tag)))
        {
            var texts = new FileErrorTexts(new FileFailureClassifier(), new TextCatalog(language));
            foreach (var failure in failures)
                foreach (var operation in Enum.GetValues<FileOperation>())
                    Assert.DoesNotContain("file.error", texts.Describe(failure, File, operation), StringComparison.Ordinal);
        }
    }
}

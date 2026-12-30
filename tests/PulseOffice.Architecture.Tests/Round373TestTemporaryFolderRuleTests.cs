using Xunit;

namespace PulseOffice.Architecture.Tests;

public sealed class Round373TestTemporaryFolderRuleTests
{
    private static readonly string[] RawTemporaryCalls =
        ["Path." + "GetTempPath(", "Path." + "GetTempFileName(", "Directory." + "CreateTempSubdirectory("];

    [Fact]
    public void Tests_never_go_back_to_the_settings_folder_of_the_user() => AssertNowhere(["DataHomeVariable" + ", null)", "DATA_HOME" + "\", null)"]);

    [Fact]
    public void Tests_create_temporary_files_only_through_the_shared_helper() => AssertNowhere(RawTemporaryCalls);

    private static void AssertNowhere(string[] calls)
    {
        var tests = Tests();
        var helper = Path.Combine(tests.FullName, "Shared", "TestTemp.cs");
        var found = tests.EnumerateFiles("*.cs", SearchOption.AllDirectories)
            .Where(file => !file.FullName.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.FullName.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && file.FullName != helper)
            .Where(file => File.ReadAllText(file.FullName) is var text && calls.Any(call => text.Contains(call, StringComparison.Ordinal)))
            .Select(file => Path.GetRelativePath(tests.FullName, file.FullName))
            .ToList();

        Assert.True(found.Count == 0, string.Join(";", found));
    }

    private static DirectoryInfo Tests()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PulseOffice.slnx"))) directory = directory.Parent;
        return new DirectoryInfo(Path.Combine(directory?.FullName ?? throw new DirectoryNotFoundException("PulseOffice.slnx"), "tests"));
    }
}

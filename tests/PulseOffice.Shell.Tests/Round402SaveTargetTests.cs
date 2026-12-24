using PulseOffice.Platform;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round402SaveTargetTests
{
    private static readonly FileFilter Native = new("ODS", [".ods"]);
    private static readonly FileFilter Excel = new("XLSX", ["*.xlsx"]);

    private static ChosenFile Chosen(string path, bool pending) => new(path, Path.GetFileName(path))
    {
        OpenRead = _ => Task.FromResult<Stream>(new MemoryStream()),
        OpenWrite = _ => Task.FromResult<Stream>(new MemoryStream()),
        ExtensionPending = pending,
    };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_typed_macro_enabled_name_is_saved_as_its_macro_free_sibling_not_doubled(bool pending)
    {
        var folder = Path.Combine(PulseOffice.Testing.TestTemp.Root, "round402");
        var target = new SaveTargetResolver(new SaveNameCorrection()).Resolve(
            Chosen(Path.Combine(folder, "mac.xlsm"), pending), new SaveFileRequest("Save", "mac.ods", [Native, Excel]));

        Assert.Equal(Path.Combine(folder, "mac.xlsx"), target.Path);
    }
}

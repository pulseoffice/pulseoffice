using PulseOffice.Shell.Surfaces;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Text;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class TextEditingCompanionSurfacesTests
{
    [Theory]
    [InlineData(typeof(CommandPaletteView))]
    [InlineData(typeof(CommandMenuBar))]
    public void Palette_and_menu_bar_keep_text_editing_alive(Type surface) =>
        Assert.True(typeof(ITextEditingCompanion).IsAssignableFrom(surface));
}

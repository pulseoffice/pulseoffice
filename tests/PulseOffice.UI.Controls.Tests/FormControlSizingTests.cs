using PulseOffice.Document.Forms;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Forms;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class FormControlSizingTests
{
    [Fact]
    public Task Etichetta_casella_e_opzione_nuove_sono_larghe_quanto_il_testo_predefinito() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var catalog = new FormControlCatalog();
        var naming = new FormControlNaming(new TextCatalog(UiLanguage.Spanish));
        var sizing = new FormControlSizing();

        foreach (var kind in new[] { FormControlKind.Label, FormControlKind.CheckBox, FormControlKind.OptionButton })
        {
            var descriptor = catalog.Describe(kind);
            var properties = catalog.Create(kind, naming.NextName(kind, []));
            var size = sizing.InitialSize(descriptor, properties);
            var shorter = sizing.InitialSize(descriptor, properties with { Label = "A" });

            Assert.True(size.Width.Value > descriptor.DefaultSize.Width.Value || kind == FormControlKind.Label, $"{kind}");
            Assert.Equal(descriptor.DefaultSize, shorter);
            Assert.Equal(descriptor.DefaultSize.Height, size.Height);
        }

        var box = catalog.Describe(FormControlKind.TextBox);
        Assert.Equal(box.DefaultSize, sizing.InitialSize(box, catalog.Create(FormControlKind.TextBox, "Una casilla de texto muy larga de verdad 1")));
    }, CancellationToken.None);
}

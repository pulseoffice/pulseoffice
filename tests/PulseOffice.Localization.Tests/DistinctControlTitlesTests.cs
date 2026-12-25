using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class DistinctControlTitlesTests
{
    [Theory]
    [InlineData("it")]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("es")]
    [InlineData("fr")]
    public void Picture_content_control_and_image_form_control_have_different_titles(UiLanguage language)
    {
        var texts = new TextCatalog(language);

        Assert.NotEqual(texts["command.folio.form.insert.imageControl.title"], texts["command.folio.contentControl.insert.picture.title"]);
    }

    [Theory]
    [InlineData("it")]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("es")]
    [InlineData("fr")]
    public void Folio_text_menu_paragraph_submenu_is_named_apart_from_the_paragraph_dialog(UiLanguage language)
    {
        var texts = new TextCatalog(language);

        Assert.NotEqual(texts["command.folio.format.paragraph.title"].TrimEnd('…', '.'), texts["context.foliotext.format.paragraph"]);
    }

    [Theory]
    [InlineData("it")]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("es")]
    [InlineData("fr")]
    public void The_view_menu_names_its_panels_and_its_panes_apart(UiLanguage language)
    {
        var texts = new TextCatalog(language);

        Assert.NotEqual(texts["menu.view.panels"], texts["menu.view.panes"]);
    }
}

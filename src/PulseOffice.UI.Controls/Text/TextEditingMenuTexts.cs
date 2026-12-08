using Avalonia.Controls;
using PulseOffice.Localization;

namespace PulseOffice.UI.Controls.Text;

public interface ITextEditingMenuTexts
{
    void Attach(IResourceDictionary resources);
}

public sealed class TextEditingMenuTexts(ITextCatalog texts) : ITextEditingMenuTexts
{
    private static readonly (string Resource, string Key)[] Entries =
    [
        ("StringTextFlyoutCutText", "textEdit.cut"),
        ("StringTextFlyoutCopyText", "textEdit.copy"),
        ("StringTextFlyoutPasteText", "textEdit.paste"),
    ];

    public void Attach(IResourceDictionary resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        Apply(resources);
        texts.LanguageChanged += (_, _) => Apply(resources);
    }

    private void Apply(IResourceDictionary resources)
    {
        foreach (var (resource, key) in Entries) resources[resource] = texts[key];
    }
}

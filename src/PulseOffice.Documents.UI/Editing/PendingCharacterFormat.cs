using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;

namespace PulseOffice.Documents.UI.Editing;

public sealed class PendingCharacterFormat
{
    private CharacterProperties? _properties;
    private DocumentPosition? _at;

    public void Toggle(CharacterToggle toggle, bool on, DocumentPosition at) =>
        Merge(toggle switch
        {
            CharacterToggle.Bold => new CharacterProperties { Bold = on },
            CharacterToggle.Italic => new CharacterProperties { Italic = on },
            _ => new CharacterProperties { Underline = on },
        }, at);

    public void Merge(CharacterProperties properties, DocumentPosition at)
    {
        var current = _at == at ? _properties ?? CharacterProperties.None : CharacterProperties.None;
        _properties = properties.Over(current);
        _at = at;
    }

    public CharacterProperties? At(DocumentPosition at) => _at == at ? _properties : null;

    public bool? State(CharacterToggle toggle, DocumentPosition at) => _at != at || _properties is not { } properties
        ? null
        : toggle switch
        {
            CharacterToggle.Bold => properties.Bold,
            CharacterToggle.Italic => properties.Italic,
            _ => properties.Underline,
        };

    public void Follow(DocumentPosition caret, bool selecting)
    {
        if (selecting || _at != caret) Drop();
    }

    public void Drop()
    {
        _properties = null;
        _at = null;
    }

    public CharacterProperties? Take(DocumentPosition at)
    {
        var taken = _at == at ? _properties : null;
        _properties = null;
        _at = null;
        return taken;
    }
}

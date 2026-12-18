using PulseOffice.Document.Tables;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;

namespace PulseOffice.UI.Controls.Tables;

public interface ITableStyleChoices
{
    IReadOnlyList<RibbonChoice> Choices();

    TableLook? Find(object? argument);

    ChoiceSpec Gallery(Func<string?> current, string moreCommandId, Action<string?>? hover = null);
}

public sealed class TableStyleChoices(ITableStylePresets presets, ITextCatalog texts) : ITableStyleChoices
{
    public IReadOnlyList<RibbonChoice> Choices() =>
        [.. presets.All.Select(look => new RibbonChoice(look.Key, texts[$"table.style.{look.Key}"])
        {
            Sample = new RibbonSample(Hex(look.HeaderFill ?? look.BodyFill), Hex(look.HeaderInk), look.HeaderBold, BorderHex: Hex(look.BorderColor)),
        })];

    public TableLook? Find(object? argument) => argument is string key ? presets.Find(key) : null;

    public ChoiceSpec Gallery(Func<string?> current, string moreCommandId, Action<string?>? hover = null) =>
        new(Choices, current)
        {
            Look = RibbonChoiceLook.Gallery,
            InlineTiles = 0,
            Width = 120,
            MoreCommandId = moreCommandId,
            Hover = hover,
        };

    private static string? Hex(uint? argb) => argb is { } value ? $"#{value & 0xFFFFFF:X6}" : null;
}

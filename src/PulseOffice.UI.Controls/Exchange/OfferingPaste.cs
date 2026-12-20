using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;

namespace PulseOffice.UI.Controls.Exchange;

public interface IOfferingPaste
{
    Task<bool> PasteAsync(ModuleKind module, CancellationToken ct = default);
}

public sealed class OfferingPaste(
    IObjectExchange exchange, IExchangePasteChooser labels, IPasteOptionsOffer offer, IEnumerable<IPastedContentPlace>? places = null) : IOfferingPaste
{
    public async Task<bool> PasteAsync(ModuleKind module, CancellationToken ct = default)
    {
        if (!exchange.CanPaste(module)) return false;
        var package = await exchange.CurrentAsync(ct).ConfigureAwait(true);
        var modes = exchange.Modes(module, package);
        if (modes.Count == 0) return await exchange.PasteAsync(module, ct: ct).ConfigureAwait(true);
        if (!exchange.Receive(module, package, modes[0])) return false;
        if (modes.Count > 1)
            offer.Offer([.. modes.Select(mode => new PasteOption(labels.Label(mode), labels.Description(mode), () => exchange.Receive(module, package, mode)))], 0,
                places?.FirstOrDefault(place => place.Module == module)?.Current());
        return true;
    }
}

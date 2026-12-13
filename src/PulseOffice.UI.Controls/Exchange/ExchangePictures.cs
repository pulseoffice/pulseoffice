using PulseOffice.Exchange;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Exchange;

public interface IExchangePictures
{
    ExchangeRepresentation? Take(ExchangePackage package);
}

public sealed class ExchangePictures(IStatusBarService status, ITextCatalog texts) : IExchangePictures
{
    public ExchangeRepresentation? Take(ExchangePackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (package.Find(ExchangeFlavor.Png) is not { } picture) return null;
        if (!picture.Data.IsEmpty) return picture;
        status.Report(texts["status.exchange.pictureTooLarge"], NotificationSeverity.Error);
        return null;
    }
}

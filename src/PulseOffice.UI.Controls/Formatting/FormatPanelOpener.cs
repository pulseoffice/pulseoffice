namespace PulseOffice.UI.Controls.Formatting;

public interface IFormatPanelOpener
{
    void Open(string? section = null);
}

public sealed class FormatPanelOpener(ISidePanelHost panel, IFormatPanelRequests requests) : IFormatPanelOpener
{
    public void Open(string? section = null)
    {
        requests.Request(section);
        panel.Show(FormatPanel.PageKey);
    }
}

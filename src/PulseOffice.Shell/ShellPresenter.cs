namespace PulseOffice.Shell;

public interface IShellPresenter
{
    Task ShowCommandPaletteAsync();

    Task CloseActiveDocumentAsync();

    void RequestQuit();
}

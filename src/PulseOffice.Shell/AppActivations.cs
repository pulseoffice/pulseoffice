namespace PulseOffice.Shell;

public interface IAppActivations
{
    event EventHandler? Activated;

    void Raise();
}

public sealed class AppActivations : IAppActivations
{
    public event EventHandler? Activated;

    public void Raise() => Activated?.Invoke(this, EventArgs.Empty);
}

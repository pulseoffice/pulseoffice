namespace PulseOffice.Desktop.Startup;

public interface IStartupProgress
{
    void Enter(StartupStep step);

    void Finish();

    void Abandon();
}

public interface IStartupProgressDisplay
{
    void Show(double fraction, StartupStep step);

    void Close();
}

public sealed class NoStartupProgressDisplay : IStartupProgressDisplay
{
    public void Show(double fraction, StartupStep step)
    {
    }

    public void Close()
    {
    }
}

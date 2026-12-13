namespace PulseOffice.Shell;

public sealed class ShellWindowStanding(ShellWindow window, Func<IShellWindowHost> host)
{
    public bool IsOnlyWindow
    {
        get
        {
            try
            {
                return host().Windows.Count <= 1;
            }
            catch (InvalidOperationException)
            {
                return true;
            }
        }
    }

    public bool AnotherHasFocus
    {
        get
        {
            if (window.IsActive) return false;
            try
            {
                return !ReferenceEquals(host().Focused, window);
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }
}

namespace PulseOffice.UI.Controls.Objects;

public static class Kilobytes
{
    private const double Bytes = 1024;

    public static long Of(long bytes) => bytes <= 0 ? 0 : Math.Max(1, (long)Math.Round(bytes / Bytes));
}

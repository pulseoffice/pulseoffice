namespace PulseOffice.Shell;

public interface ISlideShowActivity
{
    bool IsRunning { get; }

    IDisposable Begin();
}

public sealed class SlideShowActivity : ISlideShowActivity
{
    private int _running;

    public bool IsRunning => _running > 0;

    public IDisposable Begin()
    {
        _running++;
        return new Show(this);
    }

    private sealed class Show(SlideShowActivity owner) : IDisposable
    {
        private bool _ended;

        public void Dispose()
        {
            if (_ended) return;
            _ended = true;
            owner._running--;
        }
    }
}

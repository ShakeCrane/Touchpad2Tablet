namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>One sample per session. Never hold this lock across device I/O or report formatting.</summary>
public sealed class SessionSample<T> where T : struct
{
    private readonly System.Threading.Lock _gate = new();
    private int _generation;
    private T? _latest;

    public int Generation => Volatile.Read(ref _generation);

    public void Reset()
    {
        lock (_gate)
        {
            _latest = null;
            Interlocked.Increment(ref _generation);
        }
    }

    public void Publish(int generation, in T sample)
    {
        lock (_gate)
        {
            if (generation == _generation) _latest = sample;
        }
    }

    public T? Read()
    {
        lock (_gate) return _latest;
    }
}

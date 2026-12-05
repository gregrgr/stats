namespace Stats.Hardware;

public sealed class StressTestRunner : IDisposable
{
    private CancellationTokenSource? _cts;
    private readonly List<Task> _workers = [];

    public bool IsRunning => _cts is not null && !_cts.IsCancellationRequested;

    public void Start()
    {
        if (IsRunning) return;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        var threads = Math.Max(1, Environment.ProcessorCount);

        for (var i = 0; i < threads; i++)
        {
            _workers.Add(Task.Factory.StartNew(() =>
            {
                double x = 1.0001;
                while (!token.IsCancellationRequested)
                {
                    for (var k = 0; k < 500_000; k++)
                    {
                        x = Math.Sqrt(x * 1.000001 + 0.5);
                        if (x > 1e12) x = 1.0001;
                    }
                }
            }, token, TaskCreationOptions.LongRunning, TaskScheduler.Default));
        }
    }

    public void Stop()
    {
        if (_cts is null) return;
        _cts.Cancel();
        try { Task.WaitAll(_workers.ToArray(), TimeSpan.FromMilliseconds(500)); } catch { }
        _workers.Clear();
        _cts.Dispose();
        _cts = null;
    }

    public void Dispose() => Stop();
}

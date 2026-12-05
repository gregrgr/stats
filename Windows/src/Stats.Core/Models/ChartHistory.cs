namespace Stats.Core.Models;

public readonly record struct DoublePoint(DateTime Timestamp, double Value);

public readonly record struct DualPoint(DateTime Timestamp, double Upload, double Download);

public readonly record struct BatteryPoint(DateTime Timestamp, double Level, bool IsCharging);

public sealed class LineChartData
{
    private readonly object _lock = new();
    private DoublePoint?[] _points;
    private int _head;

    public LineChartData(int capacity = 180)
    {
        _points = new DoublePoint?[Math.Max(2, capacity)];
    }

    public int Capacity
    {
        get { lock (_lock) return _points.Length; }
    }

    public void Append(double value, DateTime? timestamp = null)
    {
        if (!double.IsFinite(value)) value = 0;
        var ts = timestamp ?? DateTime.Now;
        lock (_lock)
        {
            _points[_head] = new DoublePoint(ts, value);
            _head = (_head + 1) % _points.Length;
        }
    }

    public DoublePoint?[] Snapshot()
    {
        lock (_lock)
        {
            var n = _points.Length;
            var result = new DoublePoint?[n];
            for (var i = 0; i < n; i++)
            {
                result[i] = _points[(_head + i) % n];
            }
            return result;
        }
    }

    public void Resize(int newCapacity)
    {
        newCapacity = Math.Max(2, newCapacity);
        lock (_lock)
        {
            if (_points.Length == newCapacity) return;
            var ordered = SnapshotUnsafe();
            var next = new DoublePoint?[newCapacity];
            if (newCapacity < ordered.Length)
            {
                Array.Copy(ordered, ordered.Length - newCapacity, next, 0, newCapacity);
            }
            else
            {
                Array.Copy(ordered, 0, next, newCapacity - ordered.Length, ordered.Length);
            }
            _points = next;
            _head = 0;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            Array.Clear(_points);
            _head = 0;
        }
    }

    private DoublePoint?[] SnapshotUnsafe()
    {
        var n = _points.Length;
        var result = new DoublePoint?[n];
        for (var i = 0; i < n; i++)
            result[i] = _points[(_head + i) % n];
        return result;
    }
}

public sealed class NetworkChartData
{
    private readonly object _lock = new();
    private DualPoint?[] _points;
    private int _head;

    public NetworkChartData(int capacity = 180)
    {
        _points = new DualPoint?[Math.Max(2, capacity)];
    }

    public int Capacity
    {
        get { lock (_lock) return _points.Length; }
    }

    public void Append(double upload, double download, DateTime? timestamp = null)
    {
        if (!double.IsFinite(upload)) upload = 0;
        if (!double.IsFinite(download)) download = 0;
        var ts = timestamp ?? DateTime.Now;
        lock (_lock)
        {
            _points[_head] = new DualPoint(ts, Math.Max(0, upload), Math.Max(0, download));
            _head = (_head + 1) % _points.Length;
        }
    }

    public DualPoint?[] Snapshot()
    {
        lock (_lock)
        {
            var n = _points.Length;
            var result = new DualPoint?[n];
            for (var i = 0; i < n; i++)
                result[i] = _points[(_head + i) % n];
            return result;
        }
    }

    public void Resize(int newCapacity)
    {
        newCapacity = Math.Max(2, newCapacity);
        lock (_lock)
        {
            if (_points.Length == newCapacity) return;
            var n = _points.Length;
            var ordered = new DualPoint?[n];
            for (var i = 0; i < n; i++)
                ordered[i] = _points[(_head + i) % n];
            var next = new DualPoint?[newCapacity];
            if (newCapacity < n)
                Array.Copy(ordered, n - newCapacity, next, 0, newCapacity);
            else
                Array.Copy(ordered, 0, next, newCapacity - n, n);
            _points = next;
            _head = 0;
        }
    }
}

public sealed class GridChartData
{
    private readonly object _lock = new();
    private bool?[] _values;
    private int _head;

    public GridChartData(int capacity = 90)
    {
        _values = new bool?[Math.Max(1, capacity)];
    }

    public void Append(bool connected)
    {
        lock (_lock)
        {
            _values[_head] = connected;
            _head = (_head + 1) % _values.Length;
        }
    }

    public bool?[] Snapshot()
    {
        lock (_lock)
        {
            var n = _values.Length;
            var result = new bool?[n];
            for (var i = 0; i < n; i++)
                result[i] = _values[(_head + i) % n];
            return result;
        }
    }
}

public sealed class BatteryChartData
{
    private readonly object _lock = new();
    private readonly List<BatteryPoint> _points = [];
    private readonly int _maxPoints;

    public BatteryChartData(int maxPoints = 240)
    {
        _maxPoints = Math.Max(10, maxPoints);
    }

    public void Append(double level, bool isCharging, DateTime? timestamp = null)
    {
        lock (_lock)
        {
            _points.Add(new BatteryPoint(timestamp ?? DateTime.Now, Math.Clamp(level, 0, 1), isCharging));
            if (_points.Count > _maxPoints)
                _points.RemoveAt(0);
        }
    }

    public BatteryPoint[] Snapshot()
    {
        lock (_lock) return _points.ToArray();
    }
}

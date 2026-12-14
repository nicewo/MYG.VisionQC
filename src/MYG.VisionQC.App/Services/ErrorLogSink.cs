namespace MYG.VisionQC.App.Services;

/// <summary>Application-wide entry point for the "Hata Ekranı" log.</summary>
public static class AppErrors
{
    public static ErrorLogSink Sink { get; } = new();

    public static void Add(string message) => Sink.Add(message);
}

/// <summary>Thread-safe in-memory error list, newest first, at most <see cref="Capacity"/> entries.</summary>
public sealed class ErrorLogSink
{
    public const int Capacity = 500;

    private readonly object _gate = new();
    private readonly List<string> _lines = new();

    /// <summary>Raised after the content changed. May fire on any thread.</summary>
    public event Action? Changed;

    public string Text
    {
        get { lock (_gate) return string.Join(Environment.NewLine, _lines); }
    }

    public void Add(string message)
    {
        lock (_gate)
        {
            _lines.Insert(0, $"{DateTime.Now:dd.MM.yyyy HH:mm:ss}  {message}");
            if (_lines.Count > Capacity)
                _lines.RemoveAt(_lines.Count - 1);
        }
        Changed?.Invoke();
    }

    public void Clear()
    {
        lock (_gate) _lines.Clear();
        Changed?.Invoke();
    }
}

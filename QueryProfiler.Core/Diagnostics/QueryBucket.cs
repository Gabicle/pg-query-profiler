namespace QueryProfiler.Core.Diagnostics;

internal sealed class QueryBucket
{
  private const int MaxSamples = 1000;

  private readonly string _fingerprint;
  private readonly Lock _lock = new();
  private readonly List<double> _measurements = new(capacity: MaxSamples);

  private long _callCount;
  private long _errorCount;
  private DateTimeOffset _lastSeenAt;

  public QueryBucket(string fingerprint)
  {
    _fingerprint = fingerprint;
  }

  public void Add(double elapsedMs, bool succeeded)
  {
    lock (_lock)
    {
      _callCount++;
      if (!succeeded) _errorCount++;
      _lastSeenAt = DateTimeOffset.UtcNow;

      // Drop oldest when full
      if (_measurements.Count >= MaxSamples)
        _measurements.RemoveAt(0);

      _measurements.Add(elapsedMs);
    }
  }

  public QueryStats ToStats()
  {
    lock (_lock)
    {
      if (_measurements.Count == 0)
        return new QueryStats
        {
          Fingerprint = _fingerprint,
          CallCount = _callCount,
          ErrorCount = _errorCount,
          LastSeenAt = _lastSeenAt
        };

      var sorted = _measurements.ToArray();
      Array.Sort(sorted);

      return new QueryStats
      {
        Fingerprint = _fingerprint,
        CallCount = _callCount,
        ErrorCount = _errorCount,
        P50Ms = Percentile(sorted, 0.50),
        P95Ms = Percentile(sorted, 0.95),
        P99Ms = Percentile(sorted, 0.99),
        MaxMs = sorted[^1],
        MeanMs = sorted.Average(),
        LastSeenAt = _lastSeenAt
      };
    }
  }

  private static double Percentile(double[] sorted, double percentile)
  {
    if (sorted.Length == 1) return sorted[0];

    var virtualIndex = percentile * (sorted.Length - 1);
    var lower = (int)Math.Floor(virtualIndex);
    var upper = (int)Math.Ceiling(virtualIndex);

    if (lower == upper) return sorted[lower];

    var fraction = virtualIndex - lower;
    return sorted[lower] * (1 - fraction) + sorted[upper] * fraction;
  }
}
using System.Collections.Concurrent;

namespace QueryProfiler.Core.Diagnostics;

public sealed class InMemoryQueryMetricsStore : IQueryMetricsStore
{
  // ConcurrentDictionary because multiple requests hit the database
  // simultaneously — we need thread-safe writes
  // Key = fingerprint, Value = bucket of measurements for that pattern
  private readonly ConcurrentDictionary<string, QueryBucket> _buckets = new();

  public void Record(string sql, double elapsedMs, bool succeeded)
  {
    var fingerprint = QueryFingerprinter.Fingerprint(sql);

    if (string.IsNullOrEmpty(fingerprint))
      return;

    // Get existing bucket or create a new one for this fingerprint
    var bucket = _buckets.GetOrAdd(fingerprint, _ => new QueryBucket(fingerprint));
    bucket.Add(elapsedMs, succeeded);
  }

  public IReadOnlyList<QueryStats> GetSnapshot()
  {
    return _buckets.Values
        .Select(b => b.ToStats())
        .OrderByDescending(s => s.P99Ms)
        .ToList();
  }
}
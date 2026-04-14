namespace QueryProfiler.Core.Diagnostics;

public sealed record QueryStats
{
  // Normalized SQL with literals replaced by ?
  // e.g. WHERE object_id = 'doc:budget' becomes WHERE object_id = ?
  public required string Fingerprint { get; init; }

  public long CallCount { get; init; }
  public long ErrorCount { get; init; }

  // Always read percentiles before the mean — averages hide outliers
  public double P50Ms { get; init; }
  public double P95Ms { get; init; }
  public double P99Ms { get; init; }
  public double MaxMs { get; init; }
  public double MeanMs { get; init; }

  public DateTimeOffset LastSeenAt { get; init; }
}
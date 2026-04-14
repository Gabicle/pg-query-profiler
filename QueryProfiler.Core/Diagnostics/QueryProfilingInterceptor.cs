using System.Data.Common;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Prometheus;

namespace QueryProfiler.Core.Diagnostics;

public sealed class QueryProfilingInterceptor : DbCommandInterceptor
{
  private static readonly ConditionalWeakTable<DbCommand, Stopwatch> _timers = [];

  // Histogram for query duration — automatically tracks p50/p95/p99 via buckets
  private static readonly Histogram _queryDuration = Metrics.CreateHistogram(
      "db_query_duration_ms",
      "Query execution time in milliseconds",
      new HistogramConfiguration
      {
        LabelNames = ["fingerprint"],
        Buckets = [1, 5, 10, 25, 50, 100, 250, 500, 1000]
      });

  // Counter for total executions per query pattern
  private static readonly Counter _queryCount = Metrics.CreateCounter(
      "db_query_total",
      "Total number of query executions",
      labelNames: ["fingerprint"]);

  // Counter for failed executions
  private static readonly Counter _errorCount = Metrics.CreateCounter(
      "db_query_errors_total",
      "Total number of failed query executions",
      labelNames: ["fingerprint"]);

  private readonly ILogger<QueryProfilingInterceptor> _logger;

  public QueryProfilingInterceptor(ILogger<QueryProfilingInterceptor> logger)
  {
    _logger = logger;
  }

  // -----------------------------------------------
  // SELECT queries
  // -----------------------------------------------

  public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
      DbCommand command,
      CommandEventData eventData,
      InterceptionResult<DbDataReader> result,
      CancellationToken cancellationToken = default)
  {
    _timers.AddOrUpdate(command, Stopwatch.StartNew());
    return ValueTask.FromResult(result);
  }

  public override ValueTask<DbDataReader> ReaderExecutedAsync(
      DbCommand command,
      CommandExecutedEventData eventData,
      DbDataReader result,
      CancellationToken cancellationToken = default)
  {
    RecordSuccess(command);
    return ValueTask.FromResult(result);
  }

  // -----------------------------------------------
  // INSERT / UPDATE / DELETE queries
  // -----------------------------------------------

  public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
      DbCommand command,
      CommandEventData eventData,
      InterceptionResult<int> result,
      CancellationToken cancellationToken = default)
  {
    _timers.AddOrUpdate(command, Stopwatch.StartNew());
    return ValueTask.FromResult(result);
  }

  public override ValueTask<int> NonQueryExecutedAsync(
      DbCommand command,
      CommandExecutedEventData eventData,
      int result,
      CancellationToken cancellationToken = default)
  {
    RecordSuccess(command);
    return ValueTask.FromResult(result);
  }

  // -----------------------------------------------
  // Failures
  // -----------------------------------------------

  public override Task CommandFailedAsync(
      DbCommand command,
      CommandErrorEventData eventData,
      CancellationToken cancellationToken = default)
  {
    RecordFailure(command, eventData.Exception);
    return Task.CompletedTask;
  }

  // -----------------------------------------------
  // Private helpers
  // -----------------------------------------------

  private void RecordSuccess(DbCommand command)
  {
    if (!_timers.TryGetValue(command, out var stopwatch))
      return;

    stopwatch.Stop();
    var elapsedMs = stopwatch.Elapsed.TotalMilliseconds;
    var fingerprint = QueryFingerprinter.Fingerprint(command.CommandText);

    // Observe into histogram — prometheus-net handles percentile math
    _queryDuration.WithLabels(fingerprint).Observe(elapsedMs);
    _queryCount.WithLabels(fingerprint).Inc();

    if (elapsedMs > 100)
      _logger.LogWarning("[SlowQuery] {ElapsedMs:F2}ms {Sql}", elapsedMs, Truncate(command.CommandText));
    else
      _logger.LogDebug("[Query] {ElapsedMs:F2}ms {Sql}", elapsedMs, Truncate(command.CommandText));

    _timers.Remove(command);
  }

  private void RecordFailure(DbCommand command, Exception? exception)
  {
    if (!_timers.TryGetValue(command, out var stopwatch))
      return;

    stopwatch.Stop();
    var elapsedMs = stopwatch.Elapsed.TotalMilliseconds;
    var fingerprint = QueryFingerprinter.Fingerprint(command.CommandText);

    _queryDuration.WithLabels(fingerprint).Observe(elapsedMs);
    _queryCount.WithLabels(fingerprint).Inc();
    _errorCount.WithLabels(fingerprint).Inc();

    _logger.LogError(exception, "[QueryFailed] {ElapsedMs:F2}ms {Sql}", elapsedMs, Truncate(command.CommandText));

    _timers.Remove(command);
  }

  private static string Truncate(string sql, int max = 120) =>
      sql.Length <= max ? sql : string.Concat(sql.AsSpan(0, max), "…");
}
using System.Data.Common;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace QueryProfiler.Core.Diagnostics;

public sealed class QueryProfilingInterceptor : DbCommandInterceptor
{
  private static readonly ConditionalWeakTable<DbCommand, Stopwatch> _timers = new();

  private readonly IQueryMetricsStore _metrics;
  private readonly ILogger<QueryProfilingInterceptor> _logger;

  public QueryProfilingInterceptor(
      IQueryMetricsStore metrics,
      ILogger<QueryProfilingInterceptor> logger)
  {
    _metrics = metrics;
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
    var sql = command.CommandText;

    _metrics.Record(sql, elapsedMs, succeeded: true);

    if (elapsedMs > 100)
      _logger.LogWarning("[SlowQuery] {ElapsedMs:F2}ms {Sql}", elapsedMs, Truncate(sql));
    else
      _logger.LogDebug("[Query] {ElapsedMs:F2}ms {Sql}", elapsedMs, Truncate(sql));

    _timers.Remove(command);
  }

  private void RecordFailure(DbCommand command, Exception? exception)
  {
    if (!_timers.TryGetValue(command, out var stopwatch))
      return;

    stopwatch.Stop();
    var elapsedMs = stopwatch.Elapsed.TotalMilliseconds;
    var sql = command.CommandText;

    _metrics.Record(sql, elapsedMs, succeeded: false);
    _logger.LogError(exception, "[QueryFailed] {ElapsedMs:F2}ms {Sql}", elapsedMs, Truncate(sql));

    _timers.Remove(command);
  }

  private static string Truncate(string sql, int max = 120) =>
      sql.Length <= max ? sql : string.Concat(sql.AsSpan(0, max), "…");
}
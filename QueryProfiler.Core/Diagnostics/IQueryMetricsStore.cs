namespace QueryProfiler.Core.Diagnostics;

public interface IQueryMetricsStore
{
  // Called by the interceptor after every query execution
  void Record(string sql, double elapsedMs, bool succeeded);

  // Called by the dashboard and Prometheus exporter to read current stats
  IReadOnlyList<QueryStats> GetSnapshot();
}
using Microsoft.Extensions.DependencyInjection;
using QueryProfiler.Core.Diagnostics;

namespace QueryProfiler.Core;

public static class ServiceCollectionExtensions
{
  public static IServiceCollection AddQueryProfiler(
      this IServiceCollection services)
  {

    services.AddSingleton<IQueryMetricsStore, InMemoryQueryMetricsStore>();
    services.AddSingleton<QueryProfilingInterceptor>();

    return services;
  }
}
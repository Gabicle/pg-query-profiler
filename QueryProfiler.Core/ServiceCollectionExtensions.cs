using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Prometheus;
using QueryProfiler.Core.Diagnostics;

namespace QueryProfiler.Core;

public static class ServiceCollectionExtensions
{
  public static IServiceCollection AddQueryProfiler(
      this IServiceCollection services)
  {
    services.AddSingleton<QueryProfilingInterceptor>();
    return services;
  }

  public static WebApplication UseQueryProfiler(
      this WebApplication app)
  {
    // Adds the /metrics endpoint that Prometheus scrapes
    app.UseMetricServer();
    return app;
  }
}
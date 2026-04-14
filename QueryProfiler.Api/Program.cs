using QueryProfiler.Core.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

builder.Services.AddSingleton<IQueryMetricsStore, InMemoryQueryMetricsStore>();


builder.Services.AddSingleton<QueryProfilingInterceptor>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseHttpsRedirection();


app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));

// Snapshot endpoint - returns all query stats as JSON
// This is what will be exposed in Prometheus format
app.MapGet("/metrics/snapshot", (IQueryMetricsStore store) =>
{
    var snapshot = store.GetSnapshot();
    return Results.Ok(snapshot);
});

app.Run();
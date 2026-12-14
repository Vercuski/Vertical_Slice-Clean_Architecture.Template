using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Vertical_Slice_Clean_Architecture.ServiceDefaults;

/// <summary>
/// Aspire service defaults shared by every host: OpenTelemetry logs, metrics and traces, and service
/// discovery and resilience for outgoing HTTP calls.
/// </summary>
/// <remarks>
/// Health endpoints are not mapped here: the Infrastructure layer already maps <c>/health</c> and
/// <c>/health/live</c> (see <c>AddInfrastructureApplicationRegistration()</c>).
/// </remarks>
public static class ServiceDefaultsExtensions
{
    /// <summary>
    /// Adds the service defaults to a host.
    /// </summary>
    /// <param name="builder">The host builder to register services with.</param>
    /// <returns>The same <paramref name="builder"/>, for chaining.</returns>
    /// <remarks>
    /// Call this after <c>AddInfrastructureRegistration()</c>, which clears the logging providers
    /// registered before it and would remove the OpenTelemetry one.
    /// </remarks>
    public static IHostApplicationBuilder AddServiceDefaults(this IHostApplicationBuilder builder)
    {
        builder.AddOpenTelemetryRegistration();

        builder.Services.AddServiceDiscovery();
        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            // Retries, a circuit breaker and timeouts for every HttpClient created by IHttpClientFactory.
            http.AddStandardResilienceHandler();
            // Lets clients call other Aspire resources by name, e.g. https+http://api.
            http.AddServiceDiscovery();
        });

        return builder;
    }

    /// <summary>
    /// Registers OpenTelemetry logs, metrics and traces. They are exported over OTLP only when
    /// <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is set, which the AppHost does.
    /// </summary>
    /// <param name="builder">The host builder to register services with.</param>
    private static void AddOpenTelemetryRegistration(this IHostApplicationBuilder builder)
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            // Scopes carry the CorrelationId.
            logging.IncludeScopes = true;
        });

        var openTelemetry = builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation())
            .WithTracing(tracing => tracing
                .AddSource(builder.Environment.ApplicationName)
                // Health probes are frequent and would drown out real requests.
                .AddAspNetCoreInstrumentation(options => options.Filter = context =>
                    !context.Request.Path.StartsWithSegments("/health"))
                .AddHttpClientInstrumentation());

        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            openTelemetry.UseOtlpExporter();
        }
    }
}

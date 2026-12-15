#if (!SharedPackages)
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using System.Text.Json;
using Vertical_Slice_Clean_Architecture.Infrastructure.HealthChecks;
using Vertical_Slice_Clean_Architecture.Infrastructure.Versioning;

namespace Vertical_Slice_Clean_Architecture.Tests.UnitTests;

/// <summary>
/// Tests the JSON body <see cref="HealthCheckConfiguration.WriteResponse"/> writes for the health endpoints.
/// </summary>
[TestFixture]
public class HealthCheckConfigurationTests
{
    /// <summary>
    /// The body reports the overall status, the application version, and each check's status,
    /// description and data, including null data values.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task WriteResponse_Should_DescribeEveryCheck()
    {
        var report = new HealthReport(
            new Dictionary<string, HealthReportEntry>
            {
                ["Healthy check"] = new(HealthStatus.Healthy, "All good.", TimeSpan.Zero, exception: null, data: null),
                ["Degraded check"] = new(
                    HealthStatus.Degraded,
                    "Running slow.",
                    TimeSpan.Zero,
                    exception: null,
                    data: new Dictionary<string, object>
                    {
                        ["latencyMs"] = 250,
                        ["region"] = "east",
                        ["lastError"] = null!,
                    }),
            },
            TimeSpan.Zero);

        var (contentType, body) = await WriteAsync(report);

        var degraded = body.GetProperty("results").GetProperty("Degraded check");
        var data = degraded.GetProperty("data");
        using (Assert.EnterMultipleScope())
        {
            Assert.That(contentType, Is.EqualTo("application/json; charset=utf-8"));
            Assert.That(body.GetProperty("status").GetString(), Is.EqualTo("Degraded"));
            Assert.That(body.GetProperty("version").GetString(), Is.EqualTo(ApplicationVersion.Current.SemanticVersion));
            Assert.That(body.GetProperty("informationalVersion").GetString(), Is.EqualTo(ApplicationVersion.Current.InformationalVersion));
            Assert.That(body.GetProperty("results").GetProperty("Healthy check").GetProperty("status").GetString(), Is.EqualTo("Healthy"));
            Assert.That(body.GetProperty("results").GetProperty("Healthy check").GetProperty("data").EnumerateObject(), Is.Empty);
            Assert.That(degraded.GetProperty("status").GetString(), Is.EqualTo("Degraded"));
            Assert.That(degraded.GetProperty("description").GetString(), Is.EqualTo("Running slow."));
            Assert.That(data.GetProperty("latencyMs").GetInt32(), Is.EqualTo(250));
            Assert.That(data.GetProperty("region").GetString(), Is.EqualTo("east"));
            Assert.That(data.GetProperty("lastError").ValueKind, Is.EqualTo(JsonValueKind.Null));
        }
    }

    /// <summary>
    /// With no checks (as on <c>/health/live</c>) the body still reports the status and version,
    /// with empty results.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task WriteResponse_Should_WriteEmptyResults_WhenNoChecksRan()
    {
        var (_, body) = await WriteAsync(new HealthReport(new Dictionary<string, HealthReportEntry>(), TimeSpan.Zero));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(body.GetProperty("status").GetString(), Is.EqualTo("Healthy"));
            Assert.That(body.GetProperty("results").EnumerateObject(), Is.Empty);
        }
    }

    /// <summary>
    /// Writes <paramref name="report"/> to a fresh response and parses the body.
    /// </summary>
    /// <param name="report">The report.</param>
    /// <returns>The response content type and the parsed body.</returns>
    private static async Task<(string? ContentType, JsonElement Body)> WriteAsync(HealthReport report)
    {
        var context = new DefaultHttpContext();
        using var body = new MemoryStream();
        context.Response.Body = body;

        await HealthCheckConfiguration.WriteResponse(context, report);

        body.Position = 0;
        using var document = await JsonDocument.ParseAsync(body);
        return (context.Response.ContentType, document.RootElement.Clone());
    }
}
#endif

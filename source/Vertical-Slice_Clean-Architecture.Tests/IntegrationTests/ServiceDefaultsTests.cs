#if (IncludeAspire)
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vertical_Slice_Clean_Architecture.Tests.Support;

namespace Vertical_Slice_Clean_Architecture.Tests.IntegrationTests;

/// <summary>
/// Tests that the real API host uses the Aspire service defaults.
/// </summary>
[TestFixture]
public class ServiceDefaultsTests
{
    /// <summary>
    /// The host logs to both the console and OpenTelemetry. This fails if <c>AddServiceDefaults()</c>
    /// runs before <c>AddInfrastructureRegistration()</c>, which clears the logging providers.
    /// </summary>
    [Test]
    public void Host_Should_LogToTheConsoleAndOpenTelemetry()
    {
        using var factory = new ApiFactory(TestDatabase.UnreachableConnectionString);

        var providers = factory.Services.GetServices<ILoggerProvider>().Select(provider => provider.GetType().Name);

        Assert.That(providers, Is.SupersetOf(new[] { "ConsoleLoggerProvider", "OpenTelemetryLoggerProvider" }));
    }
}
#endif

using System.Net;
using System.Text.Json;
using Vertical_Slice_Clean_Architecture.Tests.Support;

namespace Vertical_Slice_Clean_Architecture.Tests.IntegrationTests;

/// <summary>
/// Tests the real API host in the Production environment, where the development-only endpoints
/// must not be exposed. Like <see cref="HostTests"/>, it needs neither Docker nor a database.
/// </summary>
[TestFixture]
public class ProductionHostTests
{
    /// <summary>
    /// The in-memory host shared by the tests in this fixture.
    /// </summary>
    private ApiFactory _factory = null!;

    /// <summary>
    /// A client for <see cref="_factory"/>.
    /// </summary>
    private HttpClient _client = null!;

    /// <summary>
    /// Starts the host in Production.
    /// </summary>
    [OneTimeSetUp]
    public void StartHost()
    {
        _factory = new ApiFactory(TestDatabase.UnreachableConnectionString, environment: "Production");
        _client = _factory.CreateClient();
    }

    /// <summary>
    /// Stops the host.
    /// </summary>
    [OneTimeTearDown]
    public void StopHost()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    /// <summary>
    /// The OpenAPI document and the Scalar UI are Development-only.
    /// </summary>
    /// <param name="path">The development-only path.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [TestCase("/openapi/v1.json")]
    [TestCase("/scalar")]
    public async Task DevelopmentEndpoints_Should_NotBeExposed(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>
    /// The application itself still runs: the liveness endpoint answers.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Live_Should_BeHealthy()
    {
        var response = await _client.GetAsync("/health/live");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>
    /// A request without a body is rejected with a 400 before reaching the handler.
    /// (In Development, minimal APIs throw on bad requests instead, so the exception handler answers 500.)
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task MissingBody_Should_Return400()
    {
        using var content = new StringContent(string.Empty, System.Text.Encoding.UTF8, "application/json");

        var response = await _client.PostAsync("/Sample", content);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    /// <summary>
    /// Unhandled errors in Production are problems that do not leak exception details.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task UnhandledException_Should_NotExposeExceptionDetails()
    {
        var response = await _client.GetAsync($"/Sample/{Guid.NewGuid()}");
        var body = await response.Content.ReadAsStringAsync();
        var problem = JsonSerializer.Deserialize<JsonElement>(body);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
            Assert.That(problem.GetProperty("status").GetInt32(), Is.EqualTo(500));
            Assert.That(problem.TryGetProperty("exception", out _), Is.False);
            Assert.That(body, Does.Not.Contain("StackTrace").And.Not.Contain("   at "));
        }
    }
}

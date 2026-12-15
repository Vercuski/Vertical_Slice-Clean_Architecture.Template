#if (!SharedPackages)
#if (HasDapper)
using Microsoft.Data.Sqlite;
using System.Data.Common;
using Vertical_Slice_Clean_Architecture.Infrastructure.Persistence.ConnectionFactory;
using Vertical_Slice_Clean_Architecture.Infrastructure.Persistence.Options;
using Vertical_Slice_Clean_Architecture.Infrastructure.Persistence.Providers;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Vertical_Slice_Clean_Architecture.Tests.UnitTests;

/// <summary>
/// Tests that the Dapper connection factories hand out connections from the database provider,
/// each on its own side's connection string.
/// </summary>
[TestFixture]
public class ConnectionFactoryTests
{
    /// <summary>
    /// The query (read) side's connection string.
    /// </summary>
    private const string QueryConnection = "Data Source=query.db";

    /// <summary>
    /// The command (write) side's connection string.
    /// </summary>
    private const string CommandConnection = "Data Source=command.db";

    /// <summary>
    /// The read-only factory uses the query connection string.
    /// </summary>
    [Test]
    public void ReadOnlyFactory_Should_UseTheQueryConnectionString()
    {
        var provider = new RecordingProvider();
        var factory = new DbReadOnlyConnectionFactory(Options(), provider);

        using var connection = factory.CreateConnection();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(connection.ConnectionString, Is.EqualTo(QueryConnection));
            Assert.That(provider.Requested, Is.EqualTo(new[] { QueryConnection }));
        }
    }

    /// <summary>
    /// The write factory uses the command connection string.
    /// </summary>
    [Test]
    public void WriteFactory_Should_UseTheCommandConnectionString()
    {
        var provider = new RecordingProvider();
        var factory = new DbWriteConnectionFactory(Options(), provider);

        using var connection = factory.CreateConnection();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(connection.ConnectionString, Is.EqualTo(CommandConnection));
            Assert.That(provider.Requested, Is.EqualTo(new[] { CommandConnection }));
        }
    }

    /// <summary>
    /// Each call creates a new, unopened connection, so callers own and dispose what they get.
    /// </summary>
    [Test]
    public void CreateConnection_Should_ReturnANewUnopenedConnectionEachTime()
    {
        var factory = new DbWriteConnectionFactory(Options(), new RecordingProvider());

        using var first = factory.CreateConnection();
        using var second = factory.CreateConnection();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first, Is.Not.SameAs(second));
            Assert.That(first.State, Is.EqualTo(System.Data.ConnectionState.Closed));
        }
    }

    /// <summary>
    /// Creates the connection string options the factories read.
    /// </summary>
    /// <returns>The options.</returns>
    private static Microsoft.Extensions.Options.IOptions<ConnectionStringOptions> Options()
    {
        return MsOptions.Create(new ConnectionStringOptions
        {
            QueryDbConnection = QueryConnection,
            CommandDbConnection = CommandConnection,
        });
    }

    /// <summary>
    /// A provider that records the connection strings it is asked for and returns SQLite connections.
    /// </summary>
    private sealed class RecordingProvider : IDatabaseProvider
    {
        /// <summary>
        /// Gets the connection strings requested so far.
        /// </summary>
        public List<string> Requested { get; } = [];

        /// <inheritdoc />
        public string Name => "Recording";

        /// <inheritdoc />
        public DbConnection CreateConnection(string connectionString)
        {
            Requested.Add(connectionString);
            return new SqliteConnection(connectionString);
        }
    }
}
#endif
#endif

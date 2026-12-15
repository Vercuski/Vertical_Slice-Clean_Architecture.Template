#if (!SharedPackages || HasEfCore)
#if (HasEfCore)
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
#endif
#if (HasMySql && HasEfCore)
using Microsoft.Extensions.Configuration;
#endif
using Vertical_Slice_Clean_Architecture.Infrastructure.Persistence.Providers;

namespace Vertical_Slice_Clean_Architecture.Tests.UnitTests;

/// <summary>
/// Tests the <see cref="IDatabaseProvider"/> for this solution's engine: its name, the ADO.NET
/// connections it creates and, with EF Core, how it configures the context. Nothing here opens a connection.
/// </summary>
[TestFixture]
public class DatabaseProviderTests
{
    /// <summary>
    /// A connection string the provider's driver accepts (no password, so drivers keep it as given).
    /// </summary>
#if (HasPostgreSql)
    private const string ConnectionString = "Host=db.example;Database=sample";
#elif (HasMySql)
    private const string ConnectionString = "Server=db.example;Database=sample";
#else
    private const string ConnectionString = "Server=db.example;Database=Sample";
#endif

    /// <summary>
    /// The provider names its engine, as reported by the <c>/health</c> endpoint.
    /// </summary>
    [Test]
    public void Name_Should_NameTheEngine()
    {
#if (HasPostgreSql)
#if (SharedPackages)
        Assert.That(CreateProvider().Platform, Is.EqualTo("PostgreSQL"));
#else
        Assert.That(CreateProvider().Name, Is.EqualTo("PostgreSQL"));
#endif
#elif (HasMySql)
#if (SharedPackages)
        Assert.That(CreateProvider().Platform, Is.EqualTo("MySQL"));
#else
        Assert.That(CreateProvider().Name, Is.EqualTo("MySQL"));
#endif
#else
#if (SharedPackages)
        Assert.That(CreateProvider().Platform, Is.EqualTo("MSSQL"));
#else
        Assert.That(CreateProvider().Name, Is.EqualTo("SQL Server"));
#endif
#endif
    }

    /// <summary>
    /// The provider creates an unopened connection of the engine's driver, on the given connection string.
    /// </summary>
    [Test]
    public void CreateConnection_Should_CreateAnUnopenedDriverConnection()
    {
        using var connection = CreateProvider().CreateConnection(ConnectionString);

        using (Assert.EnterMultipleScope())
        {
#if (HasPostgreSql)
            Assert.That(connection, Is.InstanceOf<Npgsql.NpgsqlConnection>());
#elif (HasMySql)
            Assert.That(connection, Is.InstanceOf<MySqlConnector.MySqlConnection>());
#else
            Assert.That(connection, Is.InstanceOf<Microsoft.Data.SqlClient.SqlConnection>());
#endif
            Assert.That(connection.State, Is.EqualTo(System.Data.ConnectionState.Closed));
            Assert.That(connection.DataSource, Does.Contain("db.example"));
        }
    }
#if (HasEfCore)

    /// <summary>
    /// The provider points EF Core at the engine's provider and the given connection string.
    /// </summary>
    [Test]
    public void ConfigureEfCore_Should_UseTheEnginesEfCoreProvider()
    {
        var builder = new DbContextOptionsBuilder();

        CreateProvider().ConfigureEfCore(builder, ConnectionString);

        var relational = builder.Options.Extensions.OfType<RelationalOptionsExtension>().Single();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(relational.ConnectionString, Is.EqualTo(ConnectionString));
#if (HasPostgreSql)
            Assert.That(relational.GetType().Name, Does.StartWith("Npgsql"));
#elif (HasMySql)
            Assert.That(relational.GetType().Name, Does.StartWith("MySql"));
#else
            Assert.That(relational.GetType().Name, Does.StartWith("SqlServer"));
#endif
        }
    }
#endif
#if (HasMySql && HasEfCore)

    /// <summary>
    /// The MySQL provider reads the server version EF Core generates SQL for from configuration.
    /// </summary>
    /// <param name="version">The configured version.</param>
    [TestCase("8.4.0-mysql")]
    [TestCase("11.4.2-mariadb")]
    public void FromConfiguration_Should_AcceptAValidServerVersion(string version)
    {
        var provider = MySqlDatabaseProvider.FromConfiguration(Configuration(version));

#if (SharedPackages)
        Assert.That(provider.Platform, Is.EqualTo("MySQL"));
#else
        Assert.That(provider.Name, Is.EqualTo("MySQL"));
#endif
    }

    /// <summary>
    /// A missing server version is a configuration error that names the setting.
    /// </summary>
    /// <param name="version">The configured value.</param>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void FromConfiguration_Should_RejectAMissingServerVersion(string? version)
    {
        Assert.That(
            () => MySqlDatabaseProvider.FromConfiguration(Configuration(version)),
            Throws.InvalidOperationException.With.Message.Contains(MySqlDatabaseProvider.ServerVersionConfigurationKey));
    }

    /// <summary>
    /// A server version that cannot be parsed is a configuration error that shows the bad value.
    /// </summary>
    [Test]
    public void FromConfiguration_Should_RejectAnInvalidServerVersion()
    {
        Assert.That(
            () => MySqlDatabaseProvider.FromConfiguration(Configuration("not-a-version")),
            Throws.InvalidOperationException.With.Message.Contains("not-a-version"));
    }

    /// <summary>
    /// Configuration itself is required.
    /// </summary>
    [Test]
    public void FromConfiguration_Should_RejectNullConfiguration()
    {
        Assert.That(() => MySqlDatabaseProvider.FromConfiguration(null!), Throws.ArgumentNullException);
    }

    /// <summary>
    /// Builds configuration holding <paramref name="version"/> as the MySQL server version.
    /// </summary>
    /// <param name="version">The value, or <see langword="null"/> to leave the setting out.</param>
    /// <returns>The configuration.</returns>
    private static IConfiguration Configuration(string? version)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(version is null
                ? []
                : [new KeyValuePair<string, string?>(MySqlDatabaseProvider.ServerVersionConfigurationKey, version)])
            .Build();
    }
#endif

    /// <summary>
    /// Creates the provider for this solution's engine.
    /// </summary>
    /// <returns>The provider.</returns>
#if (SharedPackages)
    private static IEfCoreDatabaseProvider CreateProvider()
#else
    private static IDatabaseProvider CreateProvider()
#endif
    {
#if (HasPostgreSql)
        return new PostgreSqlDatabaseProvider();
#elif (HasMySql && HasEfCore)
        return MySqlDatabaseProvider.FromConfiguration(Configuration("8.4.0-mysql"));
#elif (HasMySql)
        return new MySqlDatabaseProvider();
#else
        return new SqlServerDatabaseProvider();
#endif
    }
}
#endif

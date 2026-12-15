using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
#if (HasEfCore)
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
#endif
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Vertical_Slice_Clean_Architecture.Infrastructure;
#if (!SharedPackages)
using Vertical_Slice_Clean_Architecture.Infrastructure.Correlation;
#endif
#if (HasDapper && !SharedPackages)
using Vertical_Slice_Clean_Architecture.Infrastructure.Persistence.ConnectionFactory;
#endif
#if (HasEfCore)
using Vertical_Slice_Clean_Architecture.Infrastructure.Persistence.Contexts;
#endif
#if (!SharedPackages)
using Vertical_Slice_Clean_Architecture.Infrastructure.Persistence.Options;
#endif
#if (!SharedPackages || HasEfCore)
using Vertical_Slice_Clean_Architecture.Infrastructure.Persistence.Providers;
#endif
#if (SharedPackages)
using Vercuski.BuildingBlocks.AspNetCore.Correlation;
using Vercuski.BuildingBlocks.AspNetCore.Versioning;
using Vercuski.BuildingBlocks.Data;
#else
using Vertical_Slice_Clean_Architecture.Infrastructure.Versioning;
#endif
#if (SharedPackages && HasDapper && HasSqlServer)
using Vercuski.BuildingBlocks.Data.SqlServer;
#elif (SharedPackages && HasDapper && HasPostgreSql)
using Vercuski.BuildingBlocks.Data.PostgreSql;
#elif (SharedPackages && HasDapper && HasMySql)
using Vercuski.BuildingBlocks.Data.MySql;
#endif

namespace Vertical_Slice_Clean_Architecture.Tests.UnitTests;

/// <summary>
/// Tests what <see cref="DependencyInjection.AddInfrastructureRegistration"/> registers, on a plain
/// host (no web server, no database connection).
/// </summary>
[TestFixture]
public class InfrastructureRegistrationTests
{
    /// <summary>
    /// The query connection string the tests configure.
    /// </summary>
    private const string QueryConnection = "Server=query-host;Database=Sample";

    /// <summary>
    /// The command connection string the tests configure.
    /// </summary>
    private const string CommandConnection = "Server=command-host;Database=Sample";

    /// <summary>
    /// The cross-cutting services are registered once each, as singletons where they hold no request state.
    /// </summary>
    [Test]
    public void AddInfrastructureRegistration_Should_RegisterCrossCuttingServices()
    {
        using var host = BuildHost(Environments.Development);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                host.Services.GetRequiredService<CorrelationIdAccessor>(),
                Is.SameAs(host.Services.GetRequiredService<CorrelationIdAccessor>()));
#if (SharedPackages)
            Assert.That(
                host.Services.GetRequiredService<ApplicationVersion>().InformationalVersion,
                Is.EqualTo(ApplicationVersion.FromAssembly(typeof(DependencyInjection).Assembly).InformationalVersion));
            Assert.That(host.Services.GetServices<IHostedService>().Select(service => service.GetType().Name), Has.Member("ApplicationVersionLogger"));
#else
            Assert.That(host.Services.GetRequiredService<ApplicationVersion>(), Is.SameAs(ApplicationVersion.Current));
            Assert.That(host.Services.GetServices<IHostedService>().Select(service => service.GetType()), Has.Member(typeof(ApplicationVersionLogger)));
#endif
        }
    }

    /// <summary>
    /// Every health check in the Infrastructure assembly is registered by type name, with a timeout
    /// so a hung dependency cannot hold <c>/health</c> open.
    /// </summary>
    [Test]
    public void AddInfrastructureRegistration_Should_RegisterHealthChecksWithATimeout()
    {
        using var host = BuildHost(Environments.Development);

        var registration = host.Services.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations
            .SingleOrDefault(r => r.Name == "DatabaseHealthCheck");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(registration, Is.Not.Null);
            Assert.That(registration?.Timeout, Is.EqualTo(TimeSpan.FromSeconds(5)));
#if (SharedPackages)
            Assert.That(registration?.Factory(host.Services).GetType().Name, Is.EqualTo("ReadWriteDatabaseHealthCheck"));
#else
            Assert.That(registration?.Factory(host.Services).GetType().Name, Is.EqualTo("DatabaseHealthCheck"));
#endif
        }
    }

    /// <summary>
    /// Problem responses carry the request's correlation ID when there is one.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ProblemDetails_Should_IncludeTheCorrelationId_WhenOneIsSet()
    {
        using var host = BuildHost(Environments.Development);

        var problem = await CustomizeInCleanFlowAsync(host, correlationId: "problem-123");

        Assert.That(problem.Extensions["correlationId"], Is.EqualTo("problem-123"));
    }

    /// <summary>
    /// Without a correlation ID (outside a request), problems are left without the extension
    /// rather than given an empty one.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ProblemDetails_Should_OmitTheCorrelationId_WhenNoneIsSet()
    {
        using var host = BuildHost(Environments.Development);

        var problem = await CustomizeInCleanFlowAsync(host, correlationId: null);

        Assert.That(problem.Extensions, Does.Not.ContainKey("correlationId"));
    }

    /// <summary>
    /// The connection strings are bound from the <c>ConnectionStrings</c> section.
    /// </summary>
    [Test]
    public void ConnectionStrings_Should_BeBoundFromConfiguration()
    {
        using var host = BuildHost(Environments.Development);

        var options = host.Services.GetRequiredService<IOptions<ConnectionStringOptions>>().Value;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(options.QueryDbConnection, Is.EqualTo(QueryConnection));
            Assert.That(options.CommandDbConnection, Is.EqualTo(CommandConnection));
#if (!SharedPackages)
            Assert.That(options.Section, Is.EqualTo("ConnectionStrings"));
#endif
        }
    }

    /// <summary>
    /// A missing connection string is a configuration error naming the missing setting, not a
    /// failure at the first query.
    /// </summary>
    /// <param name="missing">The connection string left out.</param>
    [TestCase(nameof(ConnectionStringOptions.QueryDbConnection))]
    [TestCase(nameof(ConnectionStringOptions.CommandDbConnection))]
    public void ConnectionStrings_Should_FailValidation_WhenOneIsMissing(string missing)
    {
        using var host = BuildHost(Environments.Development, omit: missing);

        Assert.That(
            () => host.Services.GetRequiredService<IOptions<ConnectionStringOptions>>().Value,
            Throws.InstanceOf<OptionsValidationException>().With.Message.Contains(missing));
    }

    /// <summary>
    /// Validation runs when the host starts, so a misconfigured application fails fast.
    /// </summary>
    [Test]
    public void Host_Should_FailToStart_WhenAConnectionStringIsMissing()
    {
        using var host = BuildHost(Environments.Development, omit: nameof(ConnectionStringOptions.CommandDbConnection));

        Assert.That(async () => await host.StartAsync(), Throws.InstanceOf<OptionsValidationException>());
    }

    /// <summary>
    /// The database provider registered is the one for the engine this solution was generated for.
    /// </summary>
    [Test]
    public void DatabaseProvider_Should_MatchTheSolutionsEngine()
    {
        using var host = BuildHost(Environments.Development);

        var provider = host.Services.GetRequiredService<IDatabaseProvider>();

#if (HasPostgreSql)
        Assert.That(provider, Is.InstanceOf<PostgreSqlDatabaseProvider>());
#elif (HasMySql)
        Assert.That(provider, Is.InstanceOf<MySqlDatabaseProvider>());
#else
        Assert.That(provider, Is.InstanceOf<SqlServerDatabaseProvider>());
#endif
    }
#if (HasEfCore)

    /// <summary>
    /// Slices get the command and query contexts through their interfaces, one of each per scope,
    /// each on its own connection string.
    /// </summary>
    [Test]
    public void Contexts_Should_BeScopedAndUseTheirOwnConnectionStrings()
    {
        using var host = BuildHost(Environments.Development);
        using var scope = host.Services.CreateScope();
        using var otherScope = host.Services.CreateScope();

        var command = scope.ServiceProvider.GetRequiredService<ICommandDbContext>();
        var query = scope.ServiceProvider.GetRequiredService<IQueryDbContext>();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(command, Is.SameAs(scope.ServiceProvider.GetRequiredService<CommandDbContext>()));
            Assert.That(query, Is.SameAs(scope.ServiceProvider.GetRequiredService<QueryDbContext>()));
            Assert.That(command, Is.Not.SameAs(otherScope.ServiceProvider.GetRequiredService<ICommandDbContext>()));
            Assert.That(((DbContext)command).Database.GetConnectionString(), Does.Contain("command-host"));
            Assert.That(((DbContext)query).Database.GetConnectionString(), Does.Contain("query-host"));
        }
    }

    /// <summary>
    /// Detailed errors and sensitive data logging are on in Development only, so parameter values
    /// never reach production logs.
    /// </summary>
    /// <param name="environment">The host environment.</param>
    /// <param name="expected">Whether sensitive data logging is expected.</param>
    [TestCase("Development", true)]
    [TestCase("Production", false)]
    public void Contexts_Should_LogSensitiveDataOnlyInDevelopment(string environment, bool expected)
    {
        using var host = BuildHost(environment);
        using var scope = host.Services.CreateScope();

        var command = scope.ServiceProvider.GetRequiredService<CommandDbContext>();
        var query = scope.ServiceProvider.GetRequiredService<QueryDbContext>();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CoreOptionsOf(command).IsSensitiveDataLoggingEnabled, Is.EqualTo(expected));
            Assert.That(CoreOptionsOf(command).DetailedErrorsEnabled, Is.EqualTo(expected));
            Assert.That(CoreOptionsOf(query).IsSensitiveDataLoggingEnabled, Is.EqualTo(expected));
        }
    }

    /// <summary>
    /// Reads the core EF Core options a context was configured with.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <returns>Its core options extension.</returns>
    private static CoreOptionsExtension CoreOptionsOf(DbContext context)
    {
        return context.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()!;
    }
#endif
#if (HasDapper)

    /// <summary>
    /// Slices get one read and one write connection factory, each on its own connection string.
    /// </summary>
    [Test]
    public void ConnectionFactories_Should_BeSingletonsOnTheirOwnConnectionStrings()
    {
        using var host = BuildHost(Environments.Development);

        var read = host.Services.GetRequiredService<IDbReadOnlyConnectionFactory>();
        var write = host.Services.GetRequiredService<IDbWriteConnectionFactory>();
        using var readConnection = read.CreateConnection();
        using var writeConnection = write.CreateConnection();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(read, Is.SameAs(host.Services.GetRequiredService<IDbReadOnlyConnectionFactory>()));
            Assert.That(write, Is.SameAs(host.Services.GetRequiredService<IDbWriteConnectionFactory>()));
            Assert.That(readConnection.ConnectionString, Does.Contain("query-host"));
            Assert.That(writeConnection.ConnectionString, Does.Contain("command-host"));
        }
    }
#endif

    /// <summary>
    /// Builds a plain host with the infrastructure registered and test configuration only.
    /// </summary>
    /// <param name="environment">The host environment name.</param>
    /// <param name="omit">A connection string to leave out, if any.</param>
    /// <returns>The built (not started) host.</returns>
    private static IHost BuildHost(string environment, string? omit = null)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = environment,
            DisableDefaults = true,
        });

        var settings = new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{nameof(ConnectionStringOptions.QueryDbConnection)}"] = QueryConnection,
            [$"ConnectionStrings:{nameof(ConnectionStringOptions.CommandDbConnection)}"] = CommandConnection,
#if (HasMySql && HasEfCore)
            [MySqlDatabaseProvider.ServerVersionConfigurationKey] = "8.4.0-mysql",
#endif
        };
        if (omit is not null)
        {
            settings.Remove($"ConnectionStrings:{omit}");
        }

        builder.Configuration.AddInMemoryCollection(settings);
        builder.AddInfrastructureRegistration();
        return builder.Build();
    }

    /// <summary>
    /// Runs the registered problem-details customization in an execution context of its own, so the
    /// correlation ID (an async-local) is exactly what this test sets.
    /// </summary>
    /// <param name="host">The host whose registration is used.</param>
    /// <param name="correlationId">The correlation ID to set first, or <see langword="null"/> for none.</param>
    /// <returns>The customized problem.</returns>
    private static Task<ProblemDetails> CustomizeInCleanFlowAsync(IHost host, string? correlationId)
    {
        Task<ProblemDetails> run;
        using (ExecutionContext.SuppressFlow())
        {
            run = Task.Run(() =>
            {
                if (correlationId is not null)
                {
                    host.Services.GetRequiredService<CorrelationIdAccessor>().Set(correlationId);
                }

                var problem = new ProblemDetails();
                host.Services.GetRequiredService<IOptions<ProblemDetailsOptions>>().Value.CustomizeProblemDetails!(new ProblemDetailsContext
                {
                    HttpContext = new DefaultHttpContext { RequestServices = host.Services },
                    ProblemDetails = problem,
                });
                return problem;
            });
        }

        return run;
    }
}

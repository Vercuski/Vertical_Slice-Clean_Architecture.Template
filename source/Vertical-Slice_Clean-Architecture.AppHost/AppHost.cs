// Aspire AppHost: starts a database container and the API together for local development, with a
// dashboard for their logs, traces and metrics. It needs Docker (or Podman). Nothing else depends on
// this project: the API still runs, tests and deploys on its own.

var builder = DistributedApplication.CreateBuilder(args);

// The data volume keeps the database between runs.
#if (HasSqlServer)
var database = builder.AddSqlServer("sqlserver")
    .WithDataVolume()
    .AddDatabase("sample");
#endif
#if (HasPostgreSql)
var database = builder.AddPostgres("postgres")
    .WithDataVolume()
    .AddDatabase("sample");
#endif
#if (HasMySql)
var database = builder.AddMySql("mysql")
#if (HasEfCore)
    // Keep in step with Database:MySqlServerVersion in the API's appsettings.json.
    .WithImageTag("8.4")
    // The bulk insert methods use MySqlBulkCopy, which needs this and AllowLoadLocalInfile below.
    .WithArgs("--local-infile=ON")
#else
    .WithImageTag("8.4")
#endif
    .WithDataVolume()
    .AddDatabase("sample");
#endif
#if (HasMySql && HasEfCore)
var commandConnection = builder.AddConnectionString(
    "CommandDbConnection",
    ReferenceExpression.Create($"{database};AllowLoadLocalInfile=true"));
#endif

// Both sides of the read/write split use the same database. To send reads to a replica, add it here
// and pass it as QueryDbConnection.
builder.AddDotnetProject("api", "../Vertical-Slice_Clean-Architecture.Presentation.API/Vertical-Slice_Clean-Architecture.Presentation.API.csproj")
    .WithReference(database, connectionName: "QueryDbConnection")
#if (HasMySql && HasEfCore)
    .WithReference(commandConnection)
#else
    .WithReference(database, connectionName: "CommandDbConnection")
#endif
    .WaitFor(database)
    // Also checks both database connections (see DatabaseHealthCheck).
    .WithHttpHealthCheck("/health");

builder.Build().Run();

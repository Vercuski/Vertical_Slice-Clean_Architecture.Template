#if (!SharedPackages || HasEfCore)
#if (HasSqlServer)
using Microsoft.Data.SqlClient;
#if (HasEfCore)
using Microsoft.EntityFrameworkCore;
#endif
using System.Data.Common;

namespace Vertical_Slice_Clean_Architecture.Infrastructure.Persistence.Providers;

/// <summary>
/// <see cref="IDatabaseProvider"/> for Microsoft SQL Server, built on Microsoft.Data.SqlClient.
/// </summary>
#if (SharedPackages)
internal sealed class SqlServerDatabaseProvider : IEfCoreDatabaseProvider
#else
internal sealed class SqlServerDatabaseProvider : IDatabaseProvider
#endif
{
#if (SharedPackages)
    /// <inheritdoc />
    public string Platform => "MSSQL";
#else
    /// <inheritdoc />
    public string Name => "SQL Server";
#endif
#if (HasEfCore)

    /// <inheritdoc />
    public void ConfigureEfCore(DbContextOptionsBuilder optionsBuilder, string connectionString)
    {
        optionsBuilder.UseSqlServer(connectionString);
    }
#endif

    /// <inheritdoc />
    public DbConnection CreateConnection(string connectionString)
    {
        return new SqlConnection(connectionString);
    }
}
#endif
#endif

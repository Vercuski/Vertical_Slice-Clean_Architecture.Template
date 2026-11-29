#if (HasEfCore)
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vertical_Slice_Clean_Architecture.Infrastructure.Persistence.Contexts;

namespace Vertical_Slice_Clean_Architecture.Tests.Support;

/// <summary>
/// A private in-memory SQLite database with the solution's schema, behind the real
/// <see cref="QueryDbContext"/> and <see cref="CommandDbContext"/>.
/// </summary>
/// <remarks>
/// Both contexts share one open connection, so they see the same data, as they would against one
/// real database. The database lives until this object is disposed. It is for unit tests of the
/// contexts, mappings and handlers; engine-specific behaviour (bulk operations, SQL dialect) is
/// covered by the Testcontainers integration tests.
/// </remarks>
internal sealed class SqliteDatabase : IDisposable
{
    /// <summary>
    /// The connection that keeps the in-memory database alive.
    /// </summary>
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteDatabase"/> class and creates the schema
    /// from the EF Core model.
    /// </summary>
    public SqliteDatabase()
    {
        _connection.Open();
        using var context = CreateCommandContext();
        context.Database.EnsureCreated();
    }

    /// <summary>
    /// Creates a command (write) context on this database.
    /// </summary>
    /// <returns>A new context; the caller disposes it.</returns>
    public CommandDbContext CreateCommandContext()
    {
        return new CommandDbContext(new DbContextOptionsBuilder<CommandDbContext>().UseSqlite(_connection).Options);
    }

    /// <summary>
    /// Creates a query (read-only) context on this database.
    /// </summary>
    /// <returns>A new context; the caller disposes it.</returns>
    public QueryDbContext CreateQueryContext()
    {
        return new QueryDbContext(new DbContextOptionsBuilder<QueryDbContext>().UseSqlite(_connection).Options);
    }

    /// <summary>
    /// Closes the connection, which deletes the database.
    /// </summary>
    public void Dispose()
    {
        _connection.Dispose();
    }
}
#endif

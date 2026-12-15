#if (SharedPackages && HasEfCore)
using Microsoft.EntityFrameworkCore;
using Vercuski.BuildingBlocks.Data;

namespace Vertical_Slice_Clean_Architecture.Infrastructure.Persistence.Providers;

/// <summary>
/// An <see cref="IDatabaseProvider"/> from Vercuski.BuildingBlocks.Data that can also configure EF Core.
/// The packages contain no EF Core code, so this part stays in the solution.
/// </summary>
public interface IEfCoreDatabaseProvider : IDatabaseProvider
{
    /// <summary>
    /// Configures <paramref name="optionsBuilder"/> to use this engine's EF Core provider.
    /// </summary>
    /// <param name="optionsBuilder">The EF Core options builder to configure.</param>
    /// <param name="connectionString">The connection string to use.</param>
    void ConfigureEfCore(DbContextOptionsBuilder optionsBuilder, string connectionString);
}
#endif

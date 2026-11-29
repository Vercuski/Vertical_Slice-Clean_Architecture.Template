#if (HasEfCore)
using Microsoft.EntityFrameworkCore;
using Vertical_Slice_Clean_Architecture.Domain.Entities;
using Vertical_Slice_Clean_Architecture.Infrastructure.Persistence.Contexts;
using Vertical_Slice_Clean_Architecture.Tests.Support;

namespace Vertical_Slice_Clean_Architecture.Tests.UnitTests;

/// <summary>
/// Tests <see cref="ICommandDbContext"/> and <see cref="IQueryDbContext"/> against an in-memory
/// SQLite database: writes go through the command side, reads through the query side.
/// </summary>
[TestFixture]
public class CommandDbContextTests
{
    /// <summary>
    /// The database for the current test.
    /// </summary>
    private SqliteDatabase _database = null!;

    /// <summary>
    /// Creates an empty database for each test.
    /// </summary>
    [SetUp]
    public void CreateDatabase()
    {
        _database = new SqliteDatabase();
    }

    /// <summary>
    /// Deletes the test's database.
    /// </summary>
    [TearDown]
    public void DeleteDatabase()
    {
        _database.Dispose();
    }

    /// <summary>
    /// Entities added through the write set are stored by <see cref="ICommandDbContext.SaveChangesAsync"/>.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SaveChangesAsync_Should_StoreAddedEntities()
    {
        var sample = SampleEntity.Create("Saved", "saved@example.com");

        await using (var command = _database.CreateCommandContext())
        {
            ICommandDbContext db = command;
            db.Set<SampleEntity>().Add(sample);
            Assert.That(await db.SaveChangesAsync(), Is.EqualTo(1));
        }

        Assert.That(await ReadIdsAsync(), Is.EqualTo(new[] { sample.Id }));
    }

    /// <summary>
    /// Changes saved inside a transaction from <see cref="ICommandDbContext.BeginTransactionAsync"/>
    /// are discarded when it is rolled back.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task BeginTransactionAsync_Should_LetChangesBeRolledBack()
    {
        await using (var command = _database.CreateCommandContext())
        {
            ICommandDbContext db = command;
            await using var transaction = await db.BeginTransactionAsync();
            db.Set<SampleEntity>().Add(SampleEntity.Create("Rolled back", "rolled-back@example.com"));
            await db.SaveChangesAsync();

            await transaction.RollbackAsync();
        }

        Assert.That(await ReadIdsAsync(), Is.Empty);
    }

    /// <summary>
    /// Changes saved inside a committed transaction are kept.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task BeginTransactionAsync_Should_KeepCommittedChanges()
    {
        var sample = SampleEntity.Create("Committed", "committed@example.com");

        await using (var command = _database.CreateCommandContext())
        {
            ICommandDbContext db = command;
            await using var transaction = await db.BeginTransactionAsync();
            db.Set<SampleEntity>().Add(sample);
            await db.SaveChangesAsync();

            await transaction.CommitAsync();
        }

        Assert.That(await ReadIdsAsync(), Is.EqualTo(new[] { sample.Id }));
    }

    /// <summary>
    /// The query context never tracks what it reads, so nothing read through it can be saved by accident.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task QueryContext_Should_NotTrackWhatItReads()
    {
        await SeedAsync(SampleEntity.Create("Untracked", "untracked@example.com"));

        await using var query = _database.CreateQueryContext();
        var read = await ((IQueryDbContext)query).Set<SampleEntity>().SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(read.Email, Is.EqualTo("untracked@example.com"));
            Assert.That(query.ChangeTracker.Entries(), Is.Empty);
        }
    }
#if (HasMySql)

    /// <summary>
    /// The MySQL bulk delete removes exactly the given entities, across more than one batch.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task BulkDeleteAsync_Should_RemoveOnlyTheGivenEntities_AcrossBatches()
    {
        // More than the 1,000-row batch size, so the delete runs as two statements.
        var deleted = Enumerable.Range(0, 1001)
            .Select(index => SampleEntity.Create($"Deleted {index}", $"deleted-{index}@example.com"))
            .ToList();
        var kept = SampleEntity.Create("Kept", "kept@example.com");
        await SeedAsync([.. deleted, kept]);

        await using (var command = _database.CreateCommandContext())
        {
            await ((ICommandDbContext)command).BulkDeleteAsync(deleted);
        }

        Assert.That(await ReadIdsAsync(), Is.EqualTo(new[] { kept.Id }));
    }

    /// <summary>
    /// The MySQL bulk delete rejects a null collection and a type that is not an entity in the model.
    /// </summary>
    [Test]
    public void BulkDeleteAsync_Should_RejectInvalidArguments()
    {
        using var command = _database.CreateCommandContext();
        ICommandDbContext db = command;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(() => db.BulkDeleteAsync<SampleEntity>(null!), Throws.ArgumentNullException);
            Assert.That(() => db.BulkDeleteAsync(new[] { "not an entity" }), Throws.InvalidOperationException);
        }
    }
#endif

    /// <summary>
    /// Stores <paramref name="samples"/> through a command context.
    /// </summary>
    /// <param name="samples">The samples to store.</param>
    /// <returns>A task that completes when they are stored.</returns>
    private async Task SeedAsync(params SampleEntity[] samples)
    {
        await using var command = _database.CreateCommandContext();
        ICommandDbContext db = command;
        db.Set<SampleEntity>().AddRange(samples);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Reads the identifiers of every stored sample through a fresh query context.
    /// </summary>
    /// <returns>The identifiers.</returns>
    private async Task<List<Guid>> ReadIdsAsync()
    {
        await using var query = _database.CreateQueryContext();
        return await ((IQueryDbContext)query).Set<SampleEntity>().Select(sample => sample.Id).ToListAsync();
    }
}
#endif

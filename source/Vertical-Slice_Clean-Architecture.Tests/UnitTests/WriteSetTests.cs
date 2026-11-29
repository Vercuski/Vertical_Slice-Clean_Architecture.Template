#if (HasEfCore)
using Microsoft.EntityFrameworkCore;
using Vertical_Slice_Clean_Architecture.Domain.Entities;
using Vertical_Slice_Clean_Architecture.Infrastructure.Persistence.Contexts;
using Vertical_Slice_Clean_Architecture.Tests.Support;

namespace Vertical_Slice_Clean_Architecture.Tests.UnitTests;

/// <summary>
/// Tests that each <see cref="IWriteSet{TEntity}"/> operation stages the change it names on the
/// command context, ready for the next save.
/// </summary>
[TestFixture]
public class WriteSetTests
{
    /// <summary>
    /// The database for the current test.
    /// </summary>
    private SqliteDatabase _database = null!;

    /// <summary>
    /// The command context the write set stages changes on.
    /// </summary>
    private CommandDbContext _context = null!;

    /// <summary>
    /// The write set under test.
    /// </summary>
    private IWriteSet<SampleEntity> _set = null!;

    /// <summary>
    /// Creates an empty database and a write set over it for each test.
    /// </summary>
    [SetUp]
    public void CreateWriteSet()
    {
        _database = new SqliteDatabase();
        _context = _database.CreateCommandContext();
        _set = ((ICommandDbContext)_context).Set<SampleEntity>();
    }

    /// <summary>
    /// Disposes the context and deletes the database.
    /// </summary>
    [TearDown]
    public void DisposeWriteSet()
    {
        _context.Dispose();
        _database.Dispose();
    }

    /// <summary>
    /// <see cref="IWriteSet{TEntity}.Add"/> stages an insert.
    /// </summary>
    [Test]
    public void Add_Should_StageAnInsert()
    {
        var sample = NewSample();

        _set.Add(sample);

        Assert.That(StateOf(sample), Is.EqualTo(EntityState.Added));
    }

    /// <summary>
    /// <see cref="IWriteSet{TEntity}.AddRange"/> stages an insert for every entity.
    /// </summary>
    [Test]
    public void AddRange_Should_StageAnInsertForEach()
    {
        var samples = new[] { NewSample(), NewSample() };

        _set.AddRange(samples);

        Assert.That(samples.Select(StateOf), Is.All.EqualTo(EntityState.Added));
    }

    /// <summary>
    /// <see cref="IWriteSet{TEntity}.Attach"/> tracks an existing entity without staging a change.
    /// </summary>
    [Test]
    public void Attach_Should_TrackWithoutStagingAChange()
    {
        var sample = NewSample();

        _set.Attach(sample);

        Assert.That(StateOf(sample), Is.EqualTo(EntityState.Unchanged));
    }

    /// <summary>
    /// <see cref="IWriteSet{TEntity}.Update"/> stages an update of every column.
    /// </summary>
    [Test]
    public void Update_Should_StageAnUpdate()
    {
        var sample = NewSample();

        _set.Update(sample);

        Assert.That(StateOf(sample), Is.EqualTo(EntityState.Modified));
    }

    /// <summary>
    /// <see cref="IWriteSet{TEntity}.Remove"/> stages a delete of a tracked entity.
    /// </summary>
    [Test]
    public void Remove_Should_StageADelete()
    {
        var sample = NewSample();
        _set.Attach(sample);

        _set.Remove(sample);

        Assert.That(StateOf(sample), Is.EqualTo(EntityState.Deleted));
    }

    /// <summary>
    /// <see cref="IWriteSet{TEntity}.RemoveRange"/> stages a delete for every entity.
    /// </summary>
    [Test]
    public void RemoveRange_Should_StageADeleteForEach()
    {
        var samples = new[] { NewSample(), NewSample() };
        foreach (var sample in samples)
        {
            _set.Attach(sample);
        }

        _set.RemoveRange(samples);

        Assert.That(samples.Select(StateOf), Is.All.EqualTo(EntityState.Deleted));
    }

    /// <summary>
    /// Staged changes are written by the next save: here an insert, an update and a delete together.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task StagedChanges_Should_BeWrittenBySaveChanges()
    {
        var updated = NewSample();
        var removed = NewSample();
        _set.AddRange([updated, removed]);
        await _context.SaveChangesAsync();

        var added = NewSample();
        updated.Deactivate();
        _set.Add(added);
        _set.Update(updated);
        _set.Remove(removed);
        await _context.SaveChangesAsync();

        await using var query = _database.CreateQueryContext();
        var stored = await ((IQueryDbContext)query).Set<SampleEntity>().ToListAsync();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored.Select(sample => sample.Id), Is.EquivalentTo(new[] { added.Id, updated.Id }));
            Assert.That(stored.Single(sample => sample.Id == updated.Id).IsActive, Is.False);
        }
    }

    /// <summary>
    /// Creates a sample with a unique email address.
    /// </summary>
    /// <returns>The sample.</returns>
    private static SampleEntity NewSample()
    {
        return SampleEntity.Create("Write set", $"{Guid.NewGuid():N}@example.com");
    }

    /// <summary>
    /// Gets the change-tracking state of <paramref name="sample"/> on the command context.
    /// </summary>
    /// <param name="sample">The entity.</param>
    /// <returns>Its state.</returns>
    private EntityState StateOf(SampleEntity sample)
    {
        return _context.Entry(sample).State;
    }
}
#endif

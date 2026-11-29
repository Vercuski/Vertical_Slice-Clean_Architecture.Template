#if (HasEfCore)
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vertical_Slice_Clean_Architecture.Domain.Entities;
using Vertical_Slice_Clean_Architecture.Infrastructure.Persistence.Contexts;
using Vertical_Slice_Clean_Architecture.Presentation.API.Features.Sample;
using Vertical_Slice_Clean_Architecture.Tests.Support;

namespace Vertical_Slice_Clean_Architecture.Tests.UnitTests;

/// <summary>
/// Tests the <c>Sample</c> slice handlers directly, on the real contexts over an in-memory SQLite
/// database, so every result they can return is checked without HTTP or Docker.
/// </summary>
[TestFixture]
public class SampleSliceHandlerTests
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
    /// A new sample is stored and a 201 is returned with its location and identifier.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PostSample_Should_StoreTheSampleAndReturnCreated()
    {
        var result = await PostAsync(new PostSample.Command("Created", "created@example.com"));

        var created = result.Result as Created<PostSample.Response>;
        Assert.That(created, Is.Not.Null, $"Expected 201 Created but got {result.Result.GetType().Name}.");

        var stored = await ReadAsync(created!.Value!.Id);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(created.Location, Is.EqualTo($"/Sample/{created.Value.Id}"));
            Assert.That(stored?.Name, Is.EqualTo("Created"));
            Assert.That(stored?.Email, Is.EqualTo("created@example.com"));
            Assert.That(stored?.IsActive, Is.True);
        }
    }

    /// <summary>
    /// A sample whose email is already used is not stored, and a 409 problem names the conflict.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PostSample_Should_ReturnConflict_WhenTheEmailIsInUse()
    {
        await PostAsync(new PostSample.Command("First", "taken@example.com"));

        var result = await PostAsync(new PostSample.Command("Second", "taken@example.com"));

        var conflict = result.Result as Conflict<ProblemDetails>;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(conflict?.StatusCode, Is.EqualTo(StatusCodes.Status409Conflict));
            Assert.That(conflict?.Value?.Title, Is.EqualTo("Email already in use"));
            Assert.That(conflict?.Value?.Detail, Does.Contain("taken@example.com"));
            Assert.That(await CountAsync(), Is.EqualTo(1));
        }
    }

    /// <summary>
    /// A stored sample is returned with a 200.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task GetSample_Should_ReturnTheSample_WhenItExists()
    {
        var sample = SampleEntity.Create("Found", "found@example.com");
        sample.Deactivate();
        await using (var command = _database.CreateCommandContext())
        {
            ICommandDbContext db = command;
            db.Set<SampleEntity>().Add(sample);
            await db.SaveChangesAsync();
        }

        var result = await GetAsync(sample.Id);

        Assert.That(
            (result.Result as Ok<GetSample.Response>)?.Value,
            Is.EqualTo(new GetSample.Response(sample.Id, "Found", "found@example.com", IsActive: false)));
    }

    /// <summary>
    /// An unknown identifier is a 404.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task GetSample_Should_ReturnNotFound_WhenItDoesNotExist()
    {
        var result = await GetAsync(Guid.NewGuid());

        Assert.That(result.Result, Is.InstanceOf<NotFound>());
    }

    /// <summary>
    /// Runs the <see cref="PostSample.Handler"/> with fresh contexts, as one request would.
    /// </summary>
    /// <param name="command">The request.</param>
    /// <returns>The handler's result.</returns>
    private async Task<Results<Created<PostSample.Response>, Conflict<ProblemDetails>>> PostAsync(PostSample.Command command)
    {
        await using var query = _database.CreateQueryContext();
        await using var write = _database.CreateCommandContext();
        return await new PostSample.Handler(query, write).Handle(command, CancellationToken.None);
    }

    /// <summary>
    /// Runs the <see cref="GetSample.Handler"/> with a fresh query context, as one request would.
    /// </summary>
    /// <param name="id">The identifier to look up.</param>
    /// <returns>The handler's result.</returns>
    private async Task<Results<Ok<GetSample.Response>, NotFound>> GetAsync(Guid id)
    {
        await using var query = _database.CreateQueryContext();
        return await new GetSample.Handler(query).Handle(new GetSample.Query(id), CancellationToken.None);
    }

    /// <summary>
    /// Reads a stored sample by identifier.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <returns>The sample, or <see langword="null"/> if none is stored.</returns>
    private async Task<SampleEntity?> ReadAsync(Guid id)
    {
        await using var query = _database.CreateQueryContext();
        return await ((IQueryDbContext)query).Set<SampleEntity>().SingleOrDefaultAsync(sample => sample.Id == id);
    }

    /// <summary>
    /// Counts the stored samples.
    /// </summary>
    /// <returns>The count.</returns>
    private async Task<int> CountAsync()
    {
        await using var query = _database.CreateQueryContext();
        return await ((IQueryDbContext)query).Set<SampleEntity>().CountAsync();
    }
}
#endif

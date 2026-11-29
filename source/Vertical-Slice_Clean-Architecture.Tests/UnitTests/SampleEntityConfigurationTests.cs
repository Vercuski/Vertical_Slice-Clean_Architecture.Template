#if (HasEfCore)
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Vertical_Slice_Clean_Architecture.Domain.Entities;
using Vertical_Slice_Clean_Architecture.Tests.Support;

namespace Vertical_Slice_Clean_Architecture.Tests.UnitTests;

/// <summary>
/// Tests that the EF Core model maps <see cref="SampleEntity"/> as its configuration says, and that
/// both contexts pick that configuration up.
/// </summary>
[TestFixture]
public class SampleEntityConfigurationTests
{
    /// <summary>
    /// The database whose contexts supply the model.
    /// </summary>
    private SqliteDatabase _database = null!;

    /// <summary>
    /// The <see cref="SampleEntity"/> mapping in the command context's model.
    /// </summary>
    private IEntityType _entityType = null!;

    /// <summary>
    /// Builds the model once for the fixture.
    /// </summary>
    [OneTimeSetUp]
    public void BuildModel()
    {
        _database = new SqliteDatabase();
        using var context = _database.CreateCommandContext();
        _entityType = context.Model.FindEntityType(typeof(SampleEntity))!;
    }

    /// <summary>
    /// Deletes the database.
    /// </summary>
    [OneTimeTearDown]
    public void DeleteDatabase()
    {
        _database.Dispose();
    }

    /// <summary>
    /// The entity maps to the <c>Samples</c> table, keyed by an identifier the application assigns.
    /// </summary>
    [Test]
    public void Sample_Should_MapToTheSamplesTableWithAnApplicationAssignedKey()
    {
        var id = _entityType.FindProperty(nameof(SampleEntity.Id))!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_entityType.GetTableName(), Is.EqualTo("Samples"));
            Assert.That(_entityType.FindPrimaryKey()!.Properties, Is.EqualTo(new[] { id }));
            Assert.That(id.ValueGenerated, Is.EqualTo(ValueGenerated.Never));
        }
    }

    /// <summary>
    /// Column lengths come from the entity's own limits, so the database and the domain agree.
    /// </summary>
    [Test]
    public void Sample_Should_LimitColumnsToTheEntitysMaximums()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(_entityType.FindProperty(nameof(SampleEntity.Name))!.GetMaxLength(), Is.EqualTo(SampleEntity.NameMaxLength));
            Assert.That(_entityType.FindProperty(nameof(SampleEntity.Email))!.GetMaxLength(), Is.EqualTo(SampleEntity.EmailMaxLength));
        }
    }

    /// <summary>
    /// Email addresses are unique, enforced by an index.
    /// </summary>
    [Test]
    public void Sample_Should_HaveAUniqueEmailIndex()
    {
        var emailIndex = _entityType.GetIndexes()
            .SingleOrDefault(index => index.Properties.Select(property => property.Name).SequenceEqual([nameof(SampleEntity.Email)]));

        Assert.That(emailIndex?.IsUnique, Is.True);
    }

    /// <summary>
    /// The query context builds the same mapping as the command context.
    /// </summary>
    [Test]
    public void QueryContext_Should_ApplyTheSameConfiguration()
    {
        using var context = _database.CreateQueryContext();

        Assert.That(context.Model.FindEntityType(typeof(SampleEntity))?.GetTableName(), Is.EqualTo("Samples"));
    }

    /// <summary>
    /// The unique index is enforced by the database: a second sample with the same email cannot be saved.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Database_Should_RejectADuplicateEmail()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await using (var first = _database.CreateCommandContext())
        {
            first.Add(SampleEntity.Create("First", email));
            await first.SaveChangesAsync();
        }

        await using var second = _database.CreateCommandContext();
        second.Add(SampleEntity.Create("Second", email));

        Assert.That(async () => await second.SaveChangesAsync(), Throws.InstanceOf<DbUpdateException>());
    }
}
#endif

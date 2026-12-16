---
name: add-feature-slice
description: Add a vertical slice (a new endpoint with its command or query, validator, handler and tests) to this service. Use when asked to add a feature, use case, operation or API endpoint.
---

# Add a feature slice

A slice is one file under `Vertical-Slice_Clean-Architecture.Presentation.API/Features/<Feature>/` that owns one
operation end to end. Read `AGENTS.md` first;
`Vertical-Slice_Clean-Architecture.Presentation.API/Features/Sample/GetSample.cs` and
`Vertical-Slice_Clean-Architecture.Presentation.API/Features/Sample/PostSample.cs` are the reference slices.

1. **Name it** `<Verb><Thing>` (`GetOrder`, `PostOrder`, `CancelOrder`) and pick the feature folder (`Orders`).
   Namespace: `Vertical_Slice_Clean_Architecture.Presentation.API.Features.<Feature>`.
2. **Write the file** as one `public static class <Verb><Thing>` with nested types:
   - `public sealed record Command(...)` for a write, or `Query(...)` for a read: only what the client chooses.
   - `public sealed record Response(...)`.
   - `public sealed class Validator : AbstractValidator<Command>`: reuse the entity's `const` max lengths.
   - `public sealed class Handler(<ports>) : ISliceHandler` with
     `public async Task<Results<...>> Handle(Command command, CancellationToken cancellationToken)`.
<!--#if (HasEfCore) -->
     Read through `IQueryDbContext` and write through `ICommandDbContext`, reaching an entity with
     `Set<TEntity>()`.
<!--#else -->
     Read through `IDbReadOnlyConnectionFactory` and write through `IDbWriteConnectionFactory`, with Dapper and
     parameterized SQL (`CommandDefinition`, with the cancellation token).
<!--#endif -->
     Return `TypedResults.Ok/Created/NoContent` or `Problems.NotFound/Conflict`.
   - `public sealed class Endpoint : IEndpoint` whose `MapEndpoint` calls `app.MapGet/MapPost/MapPut/MapDelete`
     with a lambda that takes the request, the `Handler` and a `CancellationToken`, then
     `.WithName(nameof(<Verb><Thing>))`, `.WithTags("<Feature>")` and `.WithValidation<Command>()` when there is a
     validator.
3. **Do not register anything**: `AddSlices` and `MapSlices` pick up the handler and endpoint.
4. **Do not reference another slice.** Shared code goes to `Common`, the Domain or Infrastructure.
<!--#if (HasEfCore) -->
5. **New data?** Add or change the entity in `Vertical-Slice_Clean-Architecture.Domain/Entities/` and its
   configuration in `Vertical-Slice_Clean-Architecture.Infrastructure/Persistence/Configurations/`, then follow
   the `add-ef-migration` skill.
6. **Test it**: a handler test in `Vertical-Slice_Clean-Architecture.Tests/UnitTests/` (copy
   `SampleSliceHandlerTests.cs`) and an API test in `Vertical-Slice_Clean-Architecture.Tests/IntegrationTests/`
   through `ApiFactory`, covering success, a validation failure (400) and each problem result.
<!--#else -->
5. **New data?** Add or change the entity in `Vertical-Slice_Clean-Architecture.Domain/Entities/`, the table in the
   SQL you keep for the database, and the test schema in
   `Vertical-Slice_Clean-Architecture.Tests/Support/TestDatabase.cs`; the handlers' SQL must match them.
6. **Test it**: a validator test in `Vertical-Slice_Clean-Architecture.Tests/UnitTests/` (copy
   `PostSampleValidatorTests.cs`) and an API test against the real database in
   `Vertical-Slice_Clean-Architecture.Tests/IntegrationTests/Database/` (copy `SampleSliceTests.cs`), covering
   success, a validation failure (400) and each problem result.
<!--#endif -->
<!--#if (SourceGenerators) -->
7. **Verify**: `dotnet build` (0 warnings, no VBB findings) and `dotnet test`, or the `factory` MCP server's
   `verify_service`. Fix findings with the `fix-analyzer-findings` skill.
<!--#else -->
7. **Verify**: `dotnet build` (0 warnings) and `dotnet test`, or the `factory` MCP server's `verify_service`.
<!--#endif -->

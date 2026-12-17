# AGENTS.md: Vertical-Slice_Clean-Architecture

This service was created from the Software Factory's **vsca** template: vertical slices for the features, on a
clean architecture core. These are the rules for anyone, person or coding agent, who changes it.

<!--#if (HasEfCore) -->
It uses **EF Core** for data access, on
<!--#else -->
It uses **Dapper** for data access, on
<!--#endif -->
<!--#if (HasSqlServer) -->
**SQL Server**.
<!--#elseif (HasPostgreSql) -->
**PostgreSQL**.
<!--#else -->
**MySQL**.
<!--#endif -->

## Build, test, run

```
dotnet build              # 0 warnings: warnings are errors
dotnet test               # unit, integration and architecture tests
<!--#if (IncludeAspire) -->
dotnet run --project Vertical-Slice_Clean-Architecture.AppHost        # the API, its database and the Aspire dashboard (needs Docker)
<!--#else -->
dotnet run --project Vertical-Slice_Clean-Architecture.Presentation.API
<!--#endif -->
```

<!--#if (HasEfCore) -->
Most tests use SQLite. The database integration tests start the real database in a container with Testcontainers;
without Docker they are skipped (ignored) unless the `TEST_DATABASE_CONNECTION` environment variable points them at
a test database.
<!--#else -->
The unit tests need no database. The database integration tests start the real database in a container with
Testcontainers; without Docker they are skipped (ignored) unless the `TEST_DATABASE_CONNECTION` environment
variable points them at a test database.
<!--#endif -->

## Layout and layers

| Project | Holds | May use |
| --- | --- | --- |
| `Vertical-Slice_Clean-Architecture.Domain` | Entities (`Entities/`) | nothing else in the solution; no EF Core, Dapper or ASP.NET Core |
<!--#if (HasEfCore) -->
| `Vertical-Slice_Clean-Architecture.Infrastructure` | Persistence (`Persistence/Contexts`, `Persistence/Configurations`), health checks, versioning, correlation, `DependencyInjection.cs` | Domain |
<!--#else -->
| `Vertical-Slice_Clean-Architecture.Infrastructure` | Persistence (database providers and connection settings), health checks, versioning, correlation, `DependencyInjection.cs` | Domain |
<!--#endif -->
| `Vertical-Slice_Clean-Architecture.Presentation.API` | `Program.cs`, `Common/SliceInfrastructure.cs`, and every feature under `Features/<Feature>/` | Domain, Infrastructure |
| `Vertical-Slice_Clean-Architecture.Tests` | `ArchitectureTests/`, `IntegrationTests/`, `UnitTests/`, `Support/` | everything |
<!--#if (IncludeAspire) -->
| `Vertical-Slice_Clean-Architecture.AppHost` | The Aspire app model: the API and its database container | the API |
| `Vertical-Slice_Clean-Architecture.ServiceDefaults` | OpenTelemetry, service discovery, HTTP resilience, health endpoints | nothing else in the solution |
<!--#endif -->

Dependencies point inwards only: **Domain > Infrastructure > Presentation**.
<!--#if (SourceGenerators) -->
The architecture tests (`Vertical-Slice_Clean-Architecture.Tests/ArchitectureTests/`) and the VBB analyzers
(configured in `.editorconfig`) enforce this at build time.
<!--#else -->
The architecture tests in `Vertical-Slice_Clean-Architecture.Tests/ArchitectureTests/` enforce this.
<!--#endif -->
<!--#if (SharedPackages) -->

Correlation IDs, versioning, health checks, the `Entity` base class and the database connections come from the
`Vercuski.BuildingBlocks.*` packages (see `Directory.Packages.props`), not from code in this solution. Use them;
do not copy their code in.
<!--#endif -->

## Where a change goes

- **A new endpoint or use case** is a new slice: one file, `Features/<Feature>/<Verb><Thing>.cs` in the API
  project, holding one `public static class <Verb><Thing>` with these nested types:
  - `Command` or `Query`: a `sealed record` with only what the client may choose.
  - `Response`: a `sealed record`.
  - `Validator`: a `sealed class Validator : AbstractValidator<Command>` (FluentValidation).
<!--#if (HasEfCore) -->
  - `Handler`: a `sealed class Handler(...) : ISliceHandler` that takes its ports in the constructor:
    `IQueryDbContext` to read and `ICommandDbContext` to write. It returns typed results (`TypedResults.Ok`,
    `Created`, `Problems.NotFound`, `Problems.Conflict`).
<!--#else -->
  - `Handler`: a `sealed class Handler(...) : ISliceHandler` that takes its ports in the constructor:
    `IDbReadOnlyConnectionFactory` to read and `IDbWriteConnectionFactory` to write, with parameterized SQL that
    runs on the database engine above. It returns typed results (`TypedResults.Ok`, `Created`,
    `Problems.NotFound`, `Problems.Conflict`).
<!--#endif -->
  - `Endpoint`: a `sealed class Endpoint : IEndpoint` whose `MapEndpoint` maps the route with
    `.WithName(nameof(<Verb><Thing>))`, `.WithTags("<Feature>")` and `.WithValidation<Command>()`.

  The reference slices are `Vertical-Slice_Clean-Architecture.Presentation.API/Features/Sample/GetSample.cs` and
  `Vertical-Slice_Clean-Architecture.Presentation.API/Features/Sample/PostSample.cs`.
<!--#if (SourceGenerators) -->
  `AddSlices` is written at compile time by the source generator, and `MapSlices` maps every endpoint: nothing
  to register by hand.
<!--#else -->
  `AddSlices` and `MapSlices` find handlers and endpoints by reflection: nothing to register by hand.
<!--#endif -->
- **A slice never uses another slice's types.** Copy the small piece it needs, or move genuinely shared code to
  `Common`, the Domain or Infrastructure.
<!--#if (HasEfCore) -->
- **A new entity** goes in `Vertical-Slice_Clean-Architecture.Domain/Entities/`: `sealed`, derived from `Entity`, a
  private constructor, a static `Create` factory that sets the `Guid.CreateVersion7()` id, and `const` maximum
  lengths that the configuration and validators reuse. Its EF Core mapping is an `internal sealed class
  <Entity>Configuration : IEntityTypeConfiguration<Entity>` in
  `Vertical-Slice_Clean-Architecture.Infrastructure/Persistence/Configurations/`.
<!--#if (agents == "claude") -->
- **A schema change** needs a migration: see the `add-ef-migration` skill.
<!--#else -->
- **A schema change** needs an EF Core migration of `CommandDbContext`, in `Persistence/Migrations` of the
  Infrastructure project.
<!--#endif -->
<!--#else -->
- **A new entity** goes in `Vertical-Slice_Clean-Architecture.Domain/Entities/`: `sealed`, derived from `Entity`, a
  private constructor, a static `Create` factory that sets the `Guid.CreateVersion7()` id, and `const` maximum
  lengths that the validators reuse. Its table is created by SQL that you keep with the service (the tests
  create theirs in `Vertical-Slice_Clean-Architecture.Tests/Support/TestDatabase.cs`); the handlers' SQL must
  match it.
<!--#endif -->
- **Options classes** implement `IBaseOptionsConfig` and are `sealed`.

## Naming

- Endpoint classes end in `Endpoint`, slice handlers in `Handler`, validators in `Validator`.
- Slice files and classes are `<Verb><Thing>` (`GetOrder`, `PostOrder`, `CancelOrder`); feature folders are
  domain nouns (`Orders`, `Sample`).
- Namespaces follow folders: `Vertical_Slice_Clean_Architecture.Presentation.API.Features.<Feature>`.
<!--#if (SourceGenerators) -->

## Architecture rules (VBB)

The `Vercuski.BuildingBlocks.Analyzers` and `Vercuski.BuildingBlocks.Generators` packages report these at build
time, and warnings are errors. **Fix the code, never suppress a rule** or change the `vbb_*` settings in
`.editorconfig` to make a finding go away. The `factory` MCP server's `explain_rule` tool explains any of them.

| Rule | What it checks |
| --- | --- |
| VBB0001 | A `[RegisterImplementations]` method has the wrong shape |
| VBB0101 | A `[GenerateDispatch]` method has the wrong shape |
| VBB0102 | A request has no handler |
| VBB0103 | A request has more than one handler |
| VBB1001 | A layer depends on an outer layer (`vbb_layers`) |
| VBB1002 | A layer uses a forbidden namespace, such as EF Core in the Domain (`vbb_forbidden_namespaces`) |
| VBB1003 | A slice uses another slice's types (`vbb_slices_namespace`) |
| VBB1004 | An endpoint, handler, entity or options class is not sealed (`vbb_sealed_types`) |
| VBB1005 | An endpoint or slice handler is outside `Features` (`vbb_required_namespaces`) |
| VBB1006 | An endpoint, handler or validator lacks its suffix (`vbb_required_suffixes`) |
| VBB1007 | A command or query handler does not take its port (`vbb_handler_ports`); applies to `ICommandHandler` and `IQueryHandler` types, which this style does not use by default |
<!--#endif -->

## Testing expectations

<!--#if (HasEfCore) -->
- Every new slice gets tests: a unit test of its handler (like
  `Vertical-Slice_Clean-Architecture.Tests/UnitTests/SampleSliceHandlerTests.cs`) and an integration test through
  `ApiFactory` (like `Vertical-Slice_Clean-Architecture.Tests/IntegrationTests/Database/SampleSliceTests.cs`) that
  covers success, validation failure (400) and each problem result.
<!--#else -->
- Every new slice gets an integration test through `ApiFactory` against the real database (like
  `Vertical-Slice_Clean-Architecture.Tests/IntegrationTests/Database/SampleSliceTests.cs`) that covers success,
  validation failure (400) and each problem result, and a unit test of its validator (like
  `Vertical-Slice_Clean-Architecture.Tests/UnitTests/PostSampleValidatorTests.cs`).
<!--#endif -->
- Keep the architecture tests passing; do not weaken, skip or delete a test to make a change pass.
- Name tests `<Unit>_Should_<Outcome>[_When<Condition>]`.
<!--#if (ci == "github") -->

## Build and deployment

`.github/workflows/pipeline.yml` builds, tests, scans and packages every pull request and push, and deploys `main`
to staging and `v*` tags to production with Docker Compose (`deploy/docker-compose.yml`). `deploy/README.md`
explains the environments and secrets. The pipeline runs the same build and tests as above with warnings as
errors, so a change that passes locally passes there. Do not edit the pinned factory release in the pipeline's
`uses:` lines as part of a feature.
<!--#endif -->

## Definition of done

<!--#if (SourceGenerators) -->
1. `dotnet build` succeeds with 0 warnings and no VBB findings.
<!--#else -->
1. `dotnet build` succeeds with 0 warnings.
<!--#endif -->
2. `dotnet test` passes, including the new tests.
3. The change follows the layout above: one slice per file, sealed types, ports in constructors.
4. Public types and members have XML documentation comments, like the code around them.
<!--#if (HasEfCore) -->
5. A schema change has a migration.
<!--#endif -->

## MCP server

`.mcp.json` starts the Software Factory's MCP server (`dotnet tool exec Vercuski.Factory.Mcp`) on this folder.
Its `verify_service` tool runs the build and tests above and returns the compiler findings and failed tests in
structured form.
<!--#if (SourceGenerators) -->
Its `explain_rule` tool explains a VBB rule.
<!--#endif -->
If the server is not available, run `dotnet build` and `dotnet test`.

## Spec-driven development (optional)

To plan larger features with [GitHub Spec Kit](https://github.com/github/spec-kit), install the
[`specify` CLI](https://github.github.io/spec-kit/installation.html) (Python 3.11+) and add the Software Factory's
preset for this style:

```
<!--#if (agents == "claude") -->
specify init --here --force --script py --integration claude
<!--#else -->
specify init --here --force --script py --integration <agent>    # copilot, codex, cursor-agent, claude, ... or none
<!--#endif -->
specify preset add --from https://github.com/Vercuski/SoftwareFactory/releases/download/v1.2.0/factory-vsca.zip
```

Then run `/speckit-constitution`: the preset's constitution adopts this file as the service's rules, so
`AGENTS.md` stays the single source of truth. Spec Kit's scripts need a real `python3` with PyYAML on the PATH
(`python3 -m pip install pyyaml`): the `/speckit-*` commands run them with `python3`. On Windows, `python3` is often
the Microsoft Store alias, which fails with "Python was not found" (exit code 9009).

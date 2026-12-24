Check out [https://scott.vercuski.com](https://scott.vercuski.com) for more projects and solution/software architecture knowledge.

# Vertical Slice + Clean Architecture Template

[![NuGet](https://img.shields.io/nuget/v/Vercuski.Vertical_Slice-Clean_Architecture.Templates.svg)](https://www.nuget.org/packages/Vercuski.Vertical_Slice-Clean_Architecture.Templates)

A `dotnet new` / Visual Studio template for a .NET 11 Minimal API that organizes features as
**vertical slices** on top of **Clean Architecture** layers. Each use case lives in one file — its
request, response, validator, handler and endpoint — while the domain model and the infrastructure
stay in their own projects.

You choose the data access and database when you create a solution:

| Option | Choices | Default |
|--------|---------|---------|
| ORM (`--data-access`, `-da`) | `EfCore`, `Dapper` | `EfCore` |
| Database engine (`--database`, `-db`) | `SqlServer`, `PostgreSql`, `MySql` (MySQL or MariaDB) | `SqlServer` |

A generated solution contains only the code and packages for the choices you made.

## What you get

![Vertical Slice + Clean Architecture: Presentation.API slices depend on Infrastructure and Domain; Infrastructure depends on Domain](documentation/images/vsca-architecture.svg)

```
MyCompany.MyProduct/
├─ MyCompany.MyProduct.Domain/            Entities and domain abstractions. No dependencies.
├─ MyCompany.MyProduct.Infrastructure/    Persistence, health checks, correlation IDs, logging, versioning.
├─ MyCompany.MyProduct.Presentation.API/  Composition root and the feature slices (Features/<Feature>/<UseCase>.cs).
├─ MyCompany.MyProduct.Tests/             Architecture, unit, host and database tests.
├─ MyCompany.MyProduct.AppHost/           Only with --aspire: starts the database and the API together.
├─ MyCompany.MyProduct.ServiceDefaults/   Only with --aspire: OpenTelemetry, service discovery, HTTP resilience.
├─ Directory.Build.props                  Shared build settings (warnings as errors, MinVer versioning).
└─ Directory.Packages.props               Every package version, in one place (Central Package Management).
```

- **Vertical slices.** `AddSlices` discovers every handler, endpoint and FluentValidation validator;
  `MapSlices` maps them. Adding a feature never touches `Program.cs`. Requests and responses are the
  slice's own types, so domain entities never become the HTTP contract.
- **Persistence with a read/write split.** EF Core gets an `IQueryDbContext` that can only query
  (no tracking) and an `ICommandDbContext` that can add, update, remove, save, bulk-write and truncate but not query; Dapper gets read and write connection factories. Each side has its own connection
  string (`ConnectionStrings:QueryDbConnection`, `ConnectionStrings:CommandDbConnection`), validated at
  startup, so the read side can point at a replica.
- **Errors.** RFC 9457 `ProblemDetails` for validation failures, conflicts, not-found and unhandled
  exceptions, each carrying the request's `correlationId`.
- **Correlation IDs.** Every request gets an `X-Correlation-Id` (a caller's well-formed ID is reused),
  echoed on the response, added to every log entry as a scope, and tagged on the trace activity.
- **Logging.** Console logging in every environment: one JSON object per line by default (for container
  log collectors), the readable format in Development. Both are set in `appsettings*.json`.
- **Health checks.** `/health` checks both databases (5-second timeout, `503` when unhealthy) for
  readiness probes; `/health/live` checks nothing, for liveness probes. Both report the build version.
- **Versioning.** The semantic version comes from git tags via [MinVer](https://github.com/adamralph/minver),
  is logged at startup and reported by the health endpoints. There are no version numbers to edit.
- **Tests.** Architecture rules (layer dependencies, slices that never reference each other), unit tests,
  tests against the real host, and end-to-end slice tests against a real database in Docker
  ([Testcontainers](https://dotnet.testcontainers.org/)).
- **Container.** A multi-stage `Dockerfile` for the API.
- **Aspire (optional).** `--aspire` adds an [Aspire](https://aspire.dev) AppHost that starts the database and the
  API with one command, and a dashboard for their logs, traces and metrics. See [Run with Aspire](#run-with-aspire).
- **Shared packages (optional).** `--shared-packages` takes the correlation ID, versioning, health check response,
  read/write connection and `Entity` code from the
  [Vercuski.BuildingBlocks.*](https://www.nuget.org/packages?q=Vercuski.BuildingBlocks) NuGet packages instead of
  copying it into the solution. See [Shared packages](#shared-packages).
- **Source generators and analyzers (optional).** `--source-generators` writes the `AddSlices` registrations at
  compile time instead of scanning the assembly at startup, and reports architecture rule violations in the IDE as
  you type. See [Source generators and analyzers](#source-generators-and-analyzers).
- **CI/CD pipeline (optional).** `--ci github` adds a GitHub Actions pipeline and a Docker Compose deployment. See
  [CI/CD pipeline](#cicd-pipeline).
- **Coding agent files (optional).** `--agents generic` adds an `AGENTS.md` for AI coding agents and an `.mcp.json`
  for the Software Factory's MCP server; `--agents claude` adds Claude Code's `CLAUDE.md` and skills too. See
  [Coding agent files](#coding-agent-files).

## Install

The template is published on NuGet as
[Vercuski.Vertical_Slice-Clean_Architecture.Templates](https://www.nuget.org/packages/Vercuski.Vertical_Slice-Clean_Architecture.Templates). Install it with the .NET 11 SDK:

```powershell
dotnet new install Vercuski.Vertical_Slice-Clean_Architecture.Templates
```

To build and install it from this repository instead:

```powershell
dotnet pack template/Vercuski.Vertical_Slice-Clean_Architecture.Templates.csproj -c Release -o artifacts
dotnet new install artifacts/Vercuski.Vertical_Slice-Clean_Architecture.Templates.<version>.nupkg
```

Every CI run of the **Template** workflow also uploads the package as the `template-package` artifact.
On Windows, `Drop_and_Recreate_Template.ps1` uninstalls any previous version, packs and installs in one step.

## Create a solution

**Visual Studio:** *File → New → Project*, search for **Vertical Slice + Clean Architecture Solution**,
and pick the ORM, the database engine and whether to add Aspire, use the shared packages or the source generators
and analyzers, and add the CI/CD pipeline on the *Additional information* page.

**Command line:**

```powershell
dotnet new vsca -n MyCompany.MyProduct                                        # EF Core on SQL Server
dotnet new vsca -n MyCompany.MyProduct --data-access Dapper --database PostgreSql
dotnet new vsca -n MyCompany.MyProduct --aspire                               # with an Aspire AppHost
dotnet new vsca -n MyCompany.MyProduct --shared-packages                      # with the Vercuski.BuildingBlocks.* packages
dotnet new vsca -n MyCompany.MyProduct --source-generators                    # with compile-time registration and analyzers
dotnet new vsca -n MyCompany.MyProduct --ci github                            # with a GitHub Actions pipeline and deployment
dotnet new vsca -n MyCompany.MyProduct --ci github --codeql false             # the same, without the CodeQL scan
dotnet new vsca -n MyCompany.MyProduct --agents claude                        # with AGENTS.md, CLAUDE.md and Claude Code skills
dotnet new vsca --help                                                        # all options
```

### Shared packages

By default a generated solution contains all of its code. With `--shared-packages` the cross-cutting code that every
solution repeats comes from NuGet instead, so a fix there reaches every solution through a package update:

| Package | Replaces |
|---------|----------|
| Vercuski.BuildingBlocks.Domain | `Entity` and `IEntity` (`SampleEntity` derives from `Entity<Guid>`) |
| Vercuski.BuildingBlocks.AspNetCore | the correlation ID accessor and middleware, `ApplicationVersion` and its startup log, the `/health` response writer and the health check scan |
| Vercuski.BuildingBlocks.Data | `ConnectionStringOptions`, the read and write connection factories and the database health check |
| Vercuski.BuildingBlocks.Data.SqlServer / PostgreSql / MySql | the Dapper database provider for the chosen engine |

With EF Core the engine's provider stays in the solution, because the packages contain no EF Core code: it
implements `IEfCoreDatabaseProvider`, which adds `ConfigureEfCore` to the package's `IDatabaseProvider`. Their unit
tests are in the packages' repository, so the solution's own tests cover how it uses them. Health check names,
response fields and configuration keys are the same either way.

### Source generators and analyzers

With `--source-generators` the solution references two development-only packages, which add nothing to its build
output:

- **[Vercuski.BuildingBlocks.Generators](https://www.nuget.org/packages/Vercuski.BuildingBlocks.Generators)** writes
  the body of `AddSlices` at compile time: one registration for each handler (scoped), endpoint (singleton) and
  FluentValidation validator in the API project. Nothing is scanned by reflection at startup, a new slice is picked
  up as soon as it compiles, and the registrations can be read in the IDE (*Dependencies → Analyzers*). `AddSlices`
  takes no assembly any more: `builder.Services.AddSlices()`.
- **[Vercuski.BuildingBlocks.Analyzers](https://www.nuget.org/packages/Vercuski.BuildingBlocks.Analyzers)** reports
  architecture rule violations as warnings while you type, which `TreatWarningsAsErrors` turns into build errors:
  an inner layer using an outer one, the Domain using EF Core, Dapper or ASP.NET Core, one slice using another,
  and endpoints, handlers, validators and entities that are not sealed or not named `…Endpoint`, `…Handler` and
  `…Validator` (with code fixes for the last two). The rules are set in the solution's `.editorconfig`; the
  [rule reference](https://github.com/Vercuski/SoftwareFactory/blob/main/docs/generators-analyzers.md) lists every rule and setting.

The architecture tests stay. They check the same rules against the compiled assemblies, which also covers
dependencies the analyzers do not see, such as a project or package reference that no code uses yet, and they run
in CI whatever the IDE shows.

### CI/CD pipeline

`--ci github` (off by default; `--ci none` generates exactly what earlier versions did) adds a build and
deployment pipeline that calls the [Software Factory](https://github.com/Vercuski/SoftwareFactory)'s reusable
GitHub Actions workflows:

- **`.github/workflows/pipeline.yml`**: every pull request and push builds with warnings as errors, runs the
  architecture tests and all tests with a coverage report, audits the NuGet packages for known vulnerabilities, runs
  CodeQL, and builds an image of the API with `dotnet publish -t:PublishContainer`, with an SBOM and a Trivy
  scan. A push to `main` also pushes the image to GitHub Container Registry with provenance attestations and deploys
  it to **staging**; a `v*` tag deploys to staging and then, once a reviewer approves, to **production**. Every
  `uses:` line pins the same factory release (`v1.2.5`), as the comment at the top of the file says.

  The image is built on Microsoft's chiseled image (`aspnet:11.0-resolute-chiseled-extra`, the `container-family`
  line in `pipeline.yml`): only what .NET needs, with ICU and time zone data, and no shell, package manager or
  system tools, so the Trivy scan has far less to flag than on the full `aspnet:11.0` image and the image is about
  140 MB smaller. `docker exec ... sh` does not work in it; remove the line to build on the full image.

  `--codeql false` leaves CodeQL out (it sets `codeql: false` on the `ci` job). CodeQL is free for public
  repositories, but a private repository needs GitHub Advanced Security, without which the scan fails. `--codeql`
  is `true` by default and only matters with `--ci github`.
- **`deploy/docker-compose.yml`**: the app on port 8080 with its database (SQL Server, PostgreSQL or MySQL, whichever was generated) in a Docker volume. The
  deployment copies it to a Docker host over SSH, waits for `/health`, and starts the previous version again if it
  does not become healthy.
- **`deploy/README.md`**: the GitHub environments, secrets and hosts to set up before the first deployment.

The generated solution still only needs nuget.org: the factory is only referenced by the workflow's `uses:` lines.
See the factory's [delivery pipeline](https://github.com/Vercuski/SoftwareFactory/blob/main/docs/delivery-pipeline.md)
for what each workflow does and how to set up a host.

### Coding agent files

`--agents` (`none` by default, which generates exactly what earlier versions did) adds instructions for AI coding
agents, written for the options the solution was generated with:

| Value | Adds |
| --- | --- |
| `generic` | `AGENTS.md`, which Codex, GitHub Copilot, Cursor, Claude Code and most other agents read: the build, test and run commands, the projects and their layers, where a new slice goes, naming, testing expectations and the definition of done; the VBB rule table with `--source-generators` and a deployment section with `--ci github`. And `.mcp.json`, which starts the Software Factory's MCP server on the solution folder. |
| `claude` | The generic files, `CLAUDE.md` (which imports `AGENTS.md`) and Claude Code skills in `.claude/skills/`: `add-feature-slice`, `add-endpoint`, `add-ef-migration` (EF Core only) and `fix-analyzer-findings` (with `--source-generators` only). |

`.mcp.json` runs `dotnet tool exec Vercuski.Factory.Mcp`, the factory's MCP server, which builds and tests the
solution and explains the architecture rules for the agent; see the factory's
[agent layer](https://github.com/Vercuski/SoftwareFactory/blob/main/docs/agent-layer.md). **That package is not on
nuget.org yet:** until it is published, the agent cannot start the server and falls back to `dotnet build` and
`dotnet test`, as `AGENTS.md` tells it to.

`AGENTS.md` also ends with an optional *Spec-driven development* section: the commands that set up
[GitHub Spec Kit](https://github.com/github/spec-kit) with the Software Factory's `factory-vsca` preset, whose
constitution adopts `AGENTS.md` as the service's rules.

## Run the generated solution

1. **Connection strings.** Set `ConnectionStrings:QueryDbConnection` and `ConnectionStrings:CommandDbConnection`
   (both may point at the same database). Keep real credentials out of `appsettings.json`: use
   [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) or environment variables such as
   `ConnectionStrings__CommandDbConnection`. With EF Core on MySQL, also set `Database:MySqlServerVersion`
   (for example `8.4.0-mysql` or `11.4.2-mariadb`).
2. **Schema.**
   - *EF Core:* create and apply migrations against the command context:
     ```powershell
     dotnet tool install --global dotnet-ef
     dotnet ef migrations add Initial --context CommandDbContext --output-dir Persistence/Migrations `
         --project MyCompany.MyProduct.Infrastructure --startup-project MyCompany.MyProduct.Presentation.API
     dotnet ef database update --context CommandDbContext `
         --project MyCompany.MyProduct.Infrastructure --startup-project MyCompany.MyProduct.Presentation.API
     ```
   - *Dapper:* create the tables yourself. The `Samples` table the sample slices use is in
     `MyCompany.MyProduct.Tests/Support/TestDatabase.cs` (`DapperSchema`) for each engine.
3. **Run** the API project; in Development the browser opens the [Scalar](https://scalar.com) API
   reference at `/scalar`, where every slice can be browsed and called. The OpenAPI document it reads
   is at `/openapi/v1.json`. The `.http` file next to the project calls the sample endpoints too.

### Run with Aspire

With `--aspire`, skip step 1. Start Docker, then run the AppHost project:

```powershell
dotnet run --project MyCompany.MyProduct.AppHost
```

It starts a database container, waits until it is ready, starts the API with both connection strings set, and
prints a link to the dashboard. The data is kept in a Docker volume between runs. Both connection strings point at
the same database; `AppHost.cs` is where to add a replica for the read side.

The database starts empty, so the schema (step 2) is still yours to create. The server's port and password are
generated; copy the connection string from the API's environment variables in the dashboard
(`ConnectionStrings__CommandDbConnection`). With EF Core, pass it as `dotnet ef database update --connection "<connection string>"`.

The API calls `AddServiceDefaults()`, which adds OpenTelemetry, and service discovery and resilience for clients
created by `IHttpClientFactory`. Telemetry is exported only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set; the AppHost
sets it, and in production you can point it at any OTLP collector. The health endpoints are the ones described
above; `ServiceDefaults` adds none.

### Adding a feature

Create `Features/<Feature>/<UseCase>.cs` in the API project with a static class that nests the request,
response, optional `Validator`, a `Handler` implementing `ISliceHandler`, and an `Endpoint` implementing
`IEndpoint`. Use `GetSample` (read side) and `PostSample` (write side) as the pattern. Shared code goes in
`Common`, the Domain or Infrastructure; the architecture tests fail if one feature uses another's types.

With EF Core, a new entity needs only its `IEntityTypeConfiguration` in the Infrastructure project's
`Persistence/Configurations` folder. Slices read it with `IQueryDbContext.Set<TEntity>()` and write it with
`ICommandDbContext.Set<TEntity>()`; the contexts themselves don't change.

For large batches, `ICommandDbContext` also has bulk operations from
[EFCore.BulkExtensions](https://github.com/borisdj/EFCore.BulkExtensions): `BulkInsertAsync`, `BulkUpdateAsync`,
`BulkInsertOrUpdateAsync`, `BulkDeleteAsync`, `BulkSaveChangesAsync`, `BulkInsertOrUpdateOrDeleteAsync`
(SQL Server only) and `TruncateAsync<TEntity>()`, which empties the entity's table. Bulk operations bypass the
change tracker and commit on their own unless they run inside `BeginTransactionAsync`. `TruncateAsync` lets
database errors through (for example, a table another table's foreign key references), and on MySQL it can't be
rolled back. On MySQL, bulk inserts use `MySqlBulkCopy`, so the command connection string needs
`AllowLoadLocalInfile=true` and the server needs `local_infile=ON`. `BulkDeleteAsync` there deletes by primary key
without EFCore.BulkExtensions, because the library's MySQL delete fails on tables with another unique index.

EFCore.BulkExtensions is dual-licensed: it is free for individuals, companies with less than USD 1 million in annual
gross revenue, non-profits and open-source projects; everyone else needs a
[commercial license](https://github.com/borisdj/EFCore.BulkExtensions/blob/master/LICENSE.txt).

## Tests

```powershell
dotnet test
```

The database tests start a throwaway server for the solution's engine in Docker. Without Docker, set
`TEST_DATABASE_CONNECTION` to the connection string of an **empty, disposable** database and the tests use
it instead; with neither, the database tests are reported as skipped, not failed. With EF Core, the contexts,
entity mappings and slice handlers are also unit-tested against an in-memory SQLite database, which needs no Docker.

Every run, from `dotnet test` or the Visual Studio Test Explorer, collects code coverage with coverlet
(`coverage.runsettings` in the test project). Reports are written as OpenCover XML to `CoverageReports/<run id>/`
in the test project, which is git-ignored; SonarQube and ReportGenerator both read this format. To add another
format, list it in `<Format>`, for example `opencover,cobertura`.

## Developing this template

The template source in `source/` is itself a buildable solution. Its option blocks are C# `#if (HasEfCore)` /
`#if (HasDapper)` / `#if (HasSqlServer)`… blocks that `dotnet new` strips, and that the source build treats as
compile constants, so any combination builds and tests directly (default: EF Core on SQL Server):

```powershell
dotnet test source/Vertical-Slice_Clean-Architecture.slnx -p:TemplateDataAccess=Dapper -p:TemplateDatabase=MySql
```

The Aspire projects always build from `source/`; add `-p:TemplateAspire=false` to build the API without them.
Add `-p:TemplateSharedPackages=true` to build on the Vercuski.BuildingBlocks.* packages, as `--shared-packages` does,
and `-p:TemplateSourceGenerators=true` to build with the source generator and analyzers, as `--source-generators` does.

`template/verify-template.sh <case> [dotnet new options]` generates a solution from the installed template and
checks it: no template directives or template names left behind, the solution matches the projects on disk
and in `source/`, the JSON is valid, it builds with zero warnings, and its tests pass. With `--source-generators`
it also adds a file with one deliberate violation of each architecture rule to the API project and checks that the
analyzers report every one of them, and nothing in the generated code itself.
`template/smoke-aspire.sh <case> [dotnet new options]` generates a solution with `--aspire`, starts its AppHost in
Docker, and checks that the API becomes healthy and its telemetry reaches the dashboard.

### CI workflows

| Workflow | Runs on | What it does |
|----------|---------|--------------|
| **Build** (`build.yml`) | push / PR to `main`, `v*` tags | Builds and tests `source/`, builds the Docker image, and on `main` tags the next release (see below). |
| **Template** (`template.yml`) | push / PR to `main`, `v*` tags | Packs the template and runs `verify-template.sh` for the defaults and all six ORM/engine combinations, with and without Aspire, each of those again with `--shared-packages`, eight combinations with `--source-generators`, six with `--ci github` (one with `--codeql false`), five with `--agents`, and `smoke-aspire.sh` for each engine. |
| **Documentation** (`docs.yml`) | push to `main` | Generates Markdown API docs with DocFX and publishes them to [RepoDocumentation](https://github.com/Vercuski/RepoDocumentation). |

### Versioning and releases

Versions follow [Semantic Versioning](https://semver.org) and come entirely from git tags: a commit tagged
`v1.4.0` builds as `1.4.0`, later commits build as `1.4.1-alpha.0.<height>`; with no tags at all, builds start at
`0.0.0-alpha.0.<height>`. The template *package* is the exception: it never carries a pre-release suffix. A tagged commit packs as
`Major.Minor.Patch`, and later commits add the commit height as a fourth number on top of the last release
(the 3rd commit after `v1.4.0` packs as `1.4.0.3`), so every commit's package is unique and sorts before the next release. After a green build on `main`, the
release job asks Claude to classify the changes since the last tag as major, minor, patch or none and pushes the
next `v*` tag, which builds the release. It needs the `ANTHROPIC_API_KEY` and `RELEASE_BOT_TOKEN` repository
secrets; see the comments at the top of `build.yml`.

Docker builds have no git history, so pass the version in: `docker build source -f <API project>/Dockerfile
--build-arg APP_VERSION=1.4.0` (it becomes `MinVerVersionOverride`). Without it the image is versioned `0.0.0-alpha.0`.

## Version history

Release notes for each tagged version, newest first. Every version is published to
[NuGet](https://www.nuget.org/packages/Vercuski.Vertical_Slice-Clean_Architecture.Templates).

### v3.6.3 — 2026-12-24

**Fix: solutions generated with `--aspire` build again.** Template options are unchanged. Without `--aspire`,
a generated solution is the same as with v3.6.2, except for one corrected example in the `--ci github` files.

- **AppHost** references YamlDotNet 18.1.2. Aspire asks for 18.1.0, which NuGet now reports as vulnerable
  (GHSA-r5w3-c3gf-w53h). The audit warning failed the restore, because warnings are errors.
- **`pipeline.yml` and `deploy/README.md`** (with `--ci github`) show `v1.2.3` as the example release tag again. v3.6.2
  had changed it to `v1.2.5`, the factory's version, by mistake. Only a comment and the documentation change; the
  pipeline still pins factory release `v1.2.5`.

**Upgrading a solution generated with `--aspire`:** add `<PackageVersion Include="YamlDotNet" Version="18.1.2" />` to
the Aspire group in `Directory.Packages.props`, and `<PackageReference Include="YamlDotNet" />` to the AppHost project.

### v3.6.2 — 2026-12-19

The `--ci github` pipeline pins factory release `v1.2.5` instead of `v1.0.0`. Template options are unchanged, and a
solution generated without `--ci github` is the same as with v3.6.1.

- **`pipeline.yml`**: every `uses:` line pins `v1.2.5`. In that release `container.yml` gains an `attest` input
  (default `auto`) that leaves out the build provenance and SBOM attestations, with a notice, in a private
  repository owned by a user account. GitHub cannot store attestations there, and the push job used to fail with
  "Feature not available for user-owned private repositories" after the image was pushed, which skipped the
  deployments. Public repositories and organizations on GitHub Enterprise Cloud still get both attestations.
- **`deploy/README.md`** mentions it.
- README: added the v3.6.2 release notes.

**Upgrading a solution generated with `--ci github`:** in `.github/workflows/pipeline.yml`, change `@v1.0.0` to
`@v1.2.5` on all four `uses:` lines, and update the version in the *FACTORY VERSION* comment.

### v3.6.1 — 2026-12-19

The `--ci github` pipeline builds the image on Microsoft's chiseled base image. Template options are unchanged, and
a solution generated without `--ci github` is the same as with v3.6.0.

- **`pipeline.yml`**: the `container` job passes `container-family: resolute-chiseled-extra`, so the image is built
  on `mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-extra` instead of `aspnet:11.0`. The full image's
  Ubuntu packages and tools (`passwd`, `login.defs`, `pebble`) made Trivy fail the build with HIGH findings that
  have nothing to do with the app; the chiseled image has none of them. It keeps ICU and time zone data, and is
  about 140 MB smaller. It has no shell, so `docker exec ... sh` does not work; remove the line to go back.
- **`deploy/README.md`** explains the image and how to switch back.
- **`verify-template.sh` check 9** checks the `container-family` line.
- The Dockerfile, which is only for local builds, still uses the full image.
- README: added the chiseled image to *CI/CD pipeline* and the v3.6.1 release notes.

**Upgrading a solution generated with `--ci github`:** nothing has to change. To build an existing solution's image on
the chiseled base image, add `container-family: resolute-chiseled-extra` under `with:` on the `container` job in
`.github/workflows/pipeline.yml`.

### v3.6.0 — 2026-12-18

New `--codeql` option. It is `true` by default, so a solution generated without it behaves the same as with v3.5.3;
with `--ci github`, only comments in `pipeline.yml` and the wording of `deploy/README.md` differ.

- **`--codeql false`** (with `--ci github`) generates a pipeline whose `ci` job passes `codeql: false` to the
  factory's CI workflow, so it does not run CodeQL. Use it for a private repository without GitHub Advanced
  Security. The `security-events: write` permission stays, because GitHub checks the permissions of every job in
  the called workflow, including the skipped CodeQL job.
- **`verify-template.sh` check 9** also checks that CodeQL is on by default and off with `--codeql false`. The
  `Template` workflow adds a `--ci github --codeql false` case.
- README: added the `--codeql` option to *CI/CD pipeline* and the v3.6.0 release notes.

**Upgrading a solution generated with `--ci github`:** nothing to change. To turn CodeQL off in an existing solution,
set `codeql: false` under `with:` on the `ci` job in `.github/workflows/pipeline.yml`, and keep the job's
`security-events: write` permission.

### v3.5.3 — 2026-12-17

Agent files update. No template options changed, and a solution generated without `--agents` is the same as with
v3.5.2.

- **`AGENTS.md`: spec-driven development.** With `--agents generic` or `claude`, `AGENTS.md` ends with an optional
  *Spec-driven development* section for planning larger features with [GitHub Spec Kit](https://github.com/github/spec-kit):
  the `specify init` command (with `--integration claude` already filled in for `--agents claude`), the
  `specify preset add` command for the Software Factory's `factory-vsca` preset (SoftwareFactory v1.2.0), and
  `/speckit-constitution`, whose constitution adopts `AGENTS.md` as the service's rules so it stays the single
  source of truth. It also notes that the `/speckit-*` commands need a real `python3` with PyYAML on the PATH, and
  that the Windows Store `python3` alias fails with "Python was not found" (exit code 9009).
- README: added the v3.5.3 release notes and the Spec Kit section to *Coding agent files*.

**Upgrading a solution generated with `--agents`:** to pick up the section, generate a new solution with the same
options and copy the *Spec-driven development* section of its `AGENTS.md` to the end of yours. Nothing else changes.

### v3.5.2 — 2026-12-16

Shared packages update. No template options changed, and a solution generated without `--shared-packages` is the
same as with v3.5.1.

- **Shared packages:** `--shared-packages` uses `Vercuski.BuildingBlocks.Data` 1.1.1, which brings the v3.5.1
  database health check fix to the packaged check: a connection string the driver rejects now counts as
  unreachable, so `/health` answers 503 with its normal body (each side's engine and state) instead of the
  driver's error message, the same as without `--shared-packages`. The other `Vercuski.BuildingBlocks.*` packages
  are unchanged.
- README: added the v3.5.2 release notes.

**Upgrading a solution generated with `--shared-packages`:** in `Directory.Packages.props`, bump
`Vercuski.BuildingBlocks.Data` to `1.1.1`. Nothing else changes.

### v3.5.1 — 2026-12-16

Bug fix release. No template options changed; a solution generated with the same options differs from v3.5.0 only
in `DatabaseHealthCheck` and its tests.

- **Database health check:** a connection string the driver rejects (malformed, or an unknown keyword) now
  counts as unreachable, like any other failure except the timeout, so `/health` answers 503 with its normal body
  instead of failing with a 500. A unit test and a host test cover it. With `--shared-packages` the check comes
  from `Vercuski.BuildingBlocks.Data`, which gets the same fix in its next release.
- **CI: Docker Hub mirror.** The `Build` and `Template` workflows point the runner's Docker daemon at
  `mirror.gcr.io` (Docker Hub stays the fallback), so the verify matrix and the Aspire smoke jobs no longer fail on
  Docker Hub's anonymous pull limit (429) when pulling the Testcontainers and Aspire database images.
- README: added the v3.5.1 release notes.

**Upgrading a solution generated from v3.5.0 or earlier** (without `--shared-packages`): in
`Infrastructure/HealthChecks/DatabaseHealthCheck.cs`, move the `CreateConnection` call inside the `try` block of
`CanConnectAsync` and change `catch (DbException exception)` to
`catch (Exception exception) when (exception is not OperationCanceledException)`, then remove the now-unused
`using System.Data.Common;`.

### v3.5.0 — 2026-12-16

New opt-in `--agents` option. It is off by default (`--agents none`), so a solution generated without it is the
same as with v3.4.0.

- **`--agents` option** (`none`, `generic` or `claude`; *Coding agent files* in Visual Studio) adds `AGENTS.md` and
  `.mcp.json`, and with `claude` also `CLAUDE.md` and four Claude Code skills. The content follows the other
  options: EF Core or Dapper, the database, Aspire, the shared packages, the analyzers' rule table only with
  `--source-generators`, and a deployment section only with `--ci github`.
- **`verify-template.sh` check 10**: with `--agents`, every path the agent files name exists in the generated
  solution, each skill has valid `name` and `description` frontmatter, `CLAUDE.md` names exactly the generated
  skills, the VBB rules appear exactly when the analyzers are on, and nothing points at the factory repository;
  template directives are also looked for in Markdown files. The `Template` workflow adds five `--agents`
  combinations.
- README: added *Coding agent files* and the `--agents` option.

**Upgrading:** nothing to change. To add the agent files to an existing solution, generate a new one with the same
options and `--agents claude`, and copy `AGENTS.md`, `CLAUDE.md`, `.mcp.json` and `.claude/` over.

### v3.4.0 — 2026-12-15

New opt-in `--ci github` option, and a template tooling fix. It is off by default (`--ci none`), so a solution
generated without it is the same as with v3.3.0.

- **`--ci` option** (`none` or `github`; *CI/CD* in Visual Studio) adds `.github/workflows/pipeline.yml`,
  `deploy/docker-compose.yml` and `deploy/README.md`, built on the
  [Software Factory](https://github.com/Vercuski/SoftwareFactory)'s reusable workflows. See
  [CI/CD pipeline](#cicd-pipeline).
- **Pipeline.** Every pull request and push builds with warnings as errors, runs the architecture tests and all
  tests with coverage, audits the NuGet packages and runs CodeQL, then builds an image of the API with an SBOM and a
  Trivy scan. `main` deploys to staging; a `v*` tag deploys to staging and, after approval, to production. Every
  `uses:` line pins the same factory release, `v1.0.0`.
- **Deployment.** `deploy/docker-compose.yml` runs the API on port 8080 with its database in a Docker volume. With
  SQL Server, a one-shot container creates the database, and the server runs the Express edition unless `MSSQL_PID`
  names another one.
- **Template development.** `verify-template.sh` also checks the generated pipeline with actionlint (that it calls
  only the factory's workflows, at one release, and waits for a health path the app maps) and runs
  `docker compose config` on the compose file; the `Template` workflow adds five `--ci github` combinations.
- **Fix: `verify-template.sh` no longer reports false failures.** Under `set -o pipefail`, `echo "$log" | grep -q`
  could fail even when the text was found: `grep -q` exits on its first match, `echo` then gets `SIGPIPE` writing a
  large build log, and the pipeline reports failure. That made the `--source-generators` check report
  "analyzers did not report VBB1007" on `main` although the diagnostic was in the build output. The zero-warnings
  and analyzer checks now use here-strings, and the test-project check tests `find`'s output directly, so each
  check depends only on `grep`'s result.
- README: added *CI/CD pipeline* and the `--ci` option.

**Upgrading:** nothing to change. To add the pipeline to an existing solution, generate a new one with `--ci github`
and the same options, copy over `.github/workflows/pipeline.yml` and the `deploy/` folder, and set up the GitHub
environments, secrets and hosts that `deploy/README.md` lists.

### v3.3.0 — 2026-12-15

New opt-in `--source-generators` option. It is off by default, so a solution generated without it is the same as
with v3.2.0.

- **`--source-generators` option** (*Source generators and analyzers* checkbox in Visual Studio) references
  Vercuski.BuildingBlocks.Generators and Vercuski.BuildingBlocks.Analyzers 0.2.0, both development-only. See
  [Source generators and analyzers](#source-generators-and-analyzers).
- **Compile-time registration.** `SliceRegistration` becomes `partial`, and `AddSlices()` is written by the
  generator from three `[RegisterImplementations]` attributes instead of scanning the assembly. The registrations
  are the same: handlers scoped under their own type, endpoints as singleton `IEndpoint`s, validators scoped.
- **Analyzers.** A new `.editorconfig` sets the layer order (`Domain > Infrastructure > Presentation`) and the
  namespaces the Domain must not use; the other rules use the analyzers' defaults, which match this template.
- **Architecture tests** are unchanged and still run.
- **Template development.** `-p:TemplateSourceGenerators=true` builds `source/` with the option on.
  `verify-template.sh` checks that the analyzers report a planted violation of each rule, and the Template
  workflow runs eight combinations with the option on, with Aspire and with `--shared-packages`.

**Upgrading:** nothing to change. To adopt the option in an existing solution, generate a new one with
`--source-generators` and the same options, then copy over its `.editorconfig`, `Directory.Packages.props` entries,
package references and `SliceInfrastructure.cs`, and call `AddSlices()` without an assembly.

### v3.2.0 — 2026-12-15

New opt-in `--shared-packages` option. It is off by default, so a solution generated without it is the same as with
v3.1.0.

- **`--shared-packages` option** (*Shared packages* checkbox in Visual Studio) references
  Vercuski.BuildingBlocks.Domain, AspNetCore and Data 0.1.0, plus the engine's Data.SqlServer / PostgreSql / MySql
  package with Dapper, and leaves out the code they replace and its unit tests. See [Shared packages](#shared-packages).
- **Template development.** `-p:TemplateSharedPackages=true` builds `source/` on the packages. `verify-template.sh`
  accepts the `Vercuski.BuildingBlocks` package names in generated output, and the Template workflow runs every
  ORM/engine combination with the option on, with and without Aspire.
- **EF Core with shared packages.** The engine's provider stays in the solution and implements the new
  `IEfCoreDatabaseProvider`, which adds `ConfigureEfCore` to the package's `IDatabaseProvider`. With Dapper, the
  engine's provider comes from its Data.* package instead.
- **Unchanged behavior.** Health check names, `/health` response fields and configuration keys are the same with or
  without the option.
- **Tests.** With the option, the architecture tests find the Domain and Infrastructure assemblies through
  `SampleEntity` and `DependencyInjection`, and the registration and provider tests check the package types
  (`ApplicationVersion`, `ApplicationVersionLogger`, the read/write database health check). Unit tests for the code
  the packages replace are left out of the generated solution; they live in the packages' repository.
- README: added *Shared packages* and the `--shared-packages` option.

**Upgrading:** nothing to change. To move an existing solution onto the packages, generate a new one with
`--shared-packages` and the same options, then copy over its `Directory.Packages.props` entries and package
references, delete the files they replace, and update the `using` directives.

### v3.1.0 — 2026-12-14

New opt-in [Aspire](https://aspire.dev) support. It is off by default, so a solution generated without `--aspire`
is the same as with v3.0.1.

- **`--aspire` option** (*Aspire* checkbox in Visual Studio) adds two projects:
  - **AppHost** starts a database container for the chosen engine (with a data volume) and the API, waits for the
    database, sets both connection strings and opens the Aspire dashboard. The API is health-checked through
    `/health`. With EF Core on MySQL, the container runs with `--local-infile=ON` and the command connection adds
    `AllowLoadLocalInfile=true`, so bulk inserts work. Its launch ports are generated per solution.
  - **ServiceDefaults** with `AddServiceDefaults()`: OpenTelemetry logs (with scopes, so the correlation ID is kept),
    metrics and traces (health probes are left out), plus service discovery and the standard resilience handler for
    every `IHttpClientFactory` client. Telemetry is exported over OTLP only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set.
- **API.** `Program.cs` calls `AddServiceDefaults()` after `AddInfrastructureRegistration()`, which clears the
  logging providers registered before it. The `Dockerfile` copies the ServiceDefaults project before restore.
- **Packages** (only with `--aspire`): Aspire.Hosting.AppHost, Aspire.Hosting.Dotnet and the engine's
  Aspire.Hosting.SqlServer / PostgreSQL / MySql 17.0.1; Microsoft.Extensions.Http.Resilience and
  Microsoft.Extensions.ServiceDiscovery 11.1.0; OpenTelemetry.Exporter.OpenTelemetryProtocol and
  OpenTelemetry.Extensions.Hosting 1.22.0; OpenTelemetry.Instrumentation.AspNetCore, Http and Runtime 1.21.0. With
  SQL Server, the AppHost also pins Microsoft.Bcl.Cryptography 11.0.1.
- **Tests.** `ServiceDefaultsTests` checks that the API host logs to both the console and OpenTelemetry.
- **Template development.** `source/` always builds the Aspire projects; `-p:TemplateAspire=false` builds the API
  without them. `verify-template.sh` expects the Aspire projects only with `--aspire`, and the new
  `smoke-aspire.sh` starts a generated AppHost in Docker and checks that the API becomes healthy and its telemetry
  reaches the dashboard. The Template workflow runs every ORM/engine combination with and without Aspire, and the
  smoke test for each engine.
- README: added *Run with Aspire* and the `--aspire` option.

**Upgrading:** nothing to change. To add Aspire to an existing solution, generate a new one with `--aspire` and the
same options, then copy over the AppHost and ServiceDefaults projects, their `Directory.Packages.props` entries, the
API's project reference and the `AddServiceDefaults()` call.

### v3.0.1 — 2026-12-14

Fixes and maintenance; no changes to a generated solution's application code.

- **Fix: Dapper on SQL Server builds again.** Microsoft.Data.SqlClient 8.0.0 pulls in Microsoft.Bcl.Cryptography
  10.0.15, which is flagged as vulnerable ([GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg)).
  Because NU1903 is treated as an error, those solutions failed to build. The Infrastructure project now pins
  Microsoft.Bcl.Cryptography 11.0.1.
- **Central Package Management.** Every package version now lives in `Directory.Packages.props`, both in the
  template source and in generated solutions, limited to the packages the chosen options use. Projects reference
  packages without a version. Package versions are unchanged, and the `Dockerfile` copies the new file before
  restore.
- **Architecture tests:** NetArchTest.Rules 1.3.2 (no release since 2021) → NetArchTest.eNhancedEdition 1.4.5, a
  maintained fork with nearly the same API. Every rule is kept.
- **Template package.** The package project targets `net11.0`, and the NuGet, template and documentation
  descriptions now say .NET 11 (v3.0.0 still said .NET 10).
- README: added the v3.0.0 release notes and `Directory.Packages.props` to the solution layout.

**Upgrading a solution generated from v3.0.0:** with Dapper on SQL Server, add a `Microsoft.Bcl.Cryptography`
11.0.1 reference to the Infrastructure project. Adopting Central Package Management is optional.

### v3.0.0 — 2026-12-09

**Breaking:** the template and the solutions it generates now target .NET 11.

- **Target framework.** The Domain, Infrastructure, Presentation.API and Tests projects target `net11.0`, and the
  `Dockerfile` uses the `mcr.microsoft.com/dotnet/aspnet:11.0` and `sdk:11.0` images.
- **EF Core and providers:** Microsoft.EntityFrameworkCore.Relational / SqlServer / Design 10.0.15 → 11.0.1,
  Npgsql.EntityFrameworkCore.PostgreSQL 10.0.3 → 11.0.0, Microting.EntityFrameworkCore.MySql 10.0.14 → 11.0.0,
  Npgsql 10.0.3 → 11.0.0, EFCore.BulkExtensions (SqlServer, PostgreSql, MySql) 10.0.2 → 11.0.0.
- **API:** Microsoft.AspNetCore.OpenApi 10.0.15 → 11.0.1, Scalar.AspNetCore 3.3.0 → 3.4.4.
- **Tests:** Microsoft.AspNetCore.Mvc.Testing, Microsoft.Data.Sqlite and Microsoft.EntityFrameworkCore.Sqlite
  10.0.15 → 11.0.1, Microsoft.NET.Test.Sdk 18.12.0 → 18.13.0, NUnit3TestAdapter 6.3.1 → 6.4.0. Tests use C#
  collection expressions throughout.
- **CI:** the Build, Template and Documentation workflows install the .NET 11 SDK.

**Upgrading:** install the .NET 11 SDK before installing this version of the template. Solutions generated from
v2.x keep working on .NET 10; to move one to .NET 11, change each project's `TargetFramework` to `net11.0`,
update the `Dockerfile` base images to `11.0`, and update the packages above to the same versions.

### v2.0.2 — 2026-11-29

Test and coverage update; no changes to the application code a generated solution ships with.

- **Wider test coverage.** New unit tests for application versioning, correlation-ID middleware, health check
  configuration, database providers, the Dapper connection factory, infrastructure registration, slice
  infrastructure, and, with EF Core, the command context, `IWriteSet<TEntity>`, entity mappings and the sample
  slice handlers. New host tests start the real API with no database (startup, middleware, health endpoints,
  error responses), and `ProductionHostTests` checks that development-only endpoints aren't exposed in Production.
- **EF Core unit tests without Docker.** The real query and command contexts run against an in-memory SQLite
  database (Microsoft.EntityFrameworkCore.Sqlite). `ApiFactory` now takes an optional environment name.
- **Code coverage.** `coverage.runsettings` turns on coverlet for every test run and writes OpenCover reports to
  the test project's `CoverageReports/` folder. Only the Domain, Infrastructure and API assemblies are measured, and
  generated code is left out.
- **Template output.** `CoverageReports/` is git-ignored and kept out of both the package and generated solutions.
  Tests that only apply to EF Core or Dapper are dropped when that option isn't chosen.
- README: added release history.

### v2.0.1 — 2026-11-29

Dependency update; no template code changes.

- **Data access:** Dapper 2.1.89 → 2.1.100, Microsoft.Data.SqlClient 7.1.2 → 8.0.0, MySqlConnector 2.6.2 → 3.0.0.
- **API:** Scalar.AspNetCore 2.21.0 → 3.3.0.
- **Tests:** NUnit 4.6.1 → 5.0.0, coverlet.collector 10.1.0 → 10.1.1, Testcontainers (MsSql, PostgreSql, MySql) 4.16.0 → 4.17.0.
- README links switched to Markdown link syntax.

### v2.0.0 — 2026-11-28

**Breaking:** EF Core slices now depend on interfaces instead of the concrete contexts.

- **Strict CQRS contexts.** Added `IQueryDbContext` (query only, no tracking) and `ICommandDbContext` (add, update,
  remove and save, but no queries), registered in DI. The concrete `QueryDbContext` and `CommandDbContext` are
  internal, so a slice can't query through the command side or write through the query side.
- **Entity-agnostic contexts.** Slices use `Set<TEntity>()` on either interface, and the write side gets an
  `IWriteSet<TEntity>` abstraction. A new entity needs only its `IEntityTypeConfiguration`; the contexts don't change.
- **Bulk operations** on `ICommandDbContext` via EFCore.BulkExtensions: `BulkInsertAsync`, `BulkUpdateAsync`,
  `BulkInsertOrUpdateAsync`, `BulkDeleteAsync`, `BulkSaveChangesAsync`, `BulkInsertOrUpdateOrDeleteAsync`
  (SQL Server only) and `TruncateAsync<TEntity>()`. Includes engine-specific handling for MySQL (`MySqlBulkCopy`,
  primary-key deletes).
- `PostSample` now checks for duplicate emails through the query context and writes through the command context.
- New integration tests for the bulk operations and unit tests guarding the read/write split.
- README: documented the contexts, bulk operations and EFCore.BulkExtensions licensing; added a link to the author's website.

**Upgrading:** replace `QueryDbContext` / `CommandDbContext` handler parameters with `IQueryDbContext` /
`ICommandDbContext`, and replace entity-specific `DbSet` properties (for example `db.Samples`) with `db.Set<TEntity>()`.

### v1.1.2 — 2026-11-19

- Health check responses now receive the request's cancellation token.
- The API starts with `RunAsync`.
- Tests use C# collection expressions.
- SonarQube output and patch files are git-ignored.
- README: added the architecture diagram, NuGet install instructions and a NuGet badge.

### v1.1.1 — 2026-11-14

- **Template package versioning.** The package never carries a pre-release suffix: a tagged commit packs as
  `Major.Minor.Patch`, and later commits add the commit height as a fourth number (for example `1.1.0.3`).
  Generated solutions keep MinVer's pre-release versioning.
- Predictable MinVer fallbacks when no git tags are available.
- Docker builds accept the version through the `APP_VERSION` build argument.
- The API is the solution's default startup project.

### v1.1.0 — 2026-11-13

- Added the [Scalar](https://scalar.com) API reference in Development at `/scalar`, reading the OpenAPI document
  at `/openapi/v1.json`, with C# `HttpClient` examples. Launch profiles open it on start.
- DocFX upgraded from 2.80.1 to 2.81.0, with Razor source generation disabled for documentation builds.
- Template verification matrix reformatted (same coverage).

### v1.0.0 — 2026-11-13

First stable release: the template becomes configurable.

- **Options:** ORM (`--data-access`: `EfCore` or `Dapper`) and database engine (`--database`: `SqlServer`,
  `PostgreSql` or `MySql`/MariaDB). Generated solutions contain only the projects, packages and code for the chosen options.
- **Persistence** in the Infrastructure project with a read/write split: `QueryDbContext` / `CommandDbContext` for
  EF Core, read and write connection factories for Dapper, separate connection strings validated at startup, and
  per-engine database providers.
- **Cross-cutting infrastructure:** health checks (`/health`, `/health/live`), MinVer-based application versioning
  logged at startup, correlation IDs, JSON console logging, RFC 9457 problem details and OpenAPI.
- Validated domain entities and per-slice request/response contracts.
- **Test project** (NUnit): architecture tests, unit tests, host tests and database integration tests with Testcontainers.
- CI verifies all six ORM/engine combinations.

### v0.1.0 — 2026-11-12

Initial release of the .NET 10 template.

- Domain, Infrastructure (EF Core) and Presentation.API projects.
- Vertical-slice infrastructure that discovers and maps endpoints, handlers and validators, with sample
  `GetSample` / `PostSample` slices and standardized errors.
- Dockerfile for the API.
- CI/CD workflows for build and test, template packing and verification, releases, Docker and DocFX documentation.
- `Drop_and_Recreate_Template.ps1` and `verify-template.sh` tooling.

## License

[MIT](https://github.com/Vercuski/Vertical_Slice-Clean_Architecture.Template/blob/main/LICENSE)

# Build and deployment

`.github/workflows/pipeline.yml` builds, tests, packages and deploys this service with the reusable workflows of the
[Software Factory](https://github.com/Vercuski/SoftwareFactory/blob/main/docs/delivery-pipeline.md), pinned to a
release of it (see the comment at the top of the file).

| When | What runs |
| --- | --- |
| Pull request | Build with warnings as errors, architecture tests, all tests with a coverage report, NuGet vulnerability audit, CodeQL (unless the service was created with `--codeql false`), and an image built from the API and scanned with Trivy. Nothing is pushed or deployed. |
| Push to `main` | The same, then the image is pushed to GitHub Container Registry (`ghcr.io/<owner>/<repository>`, tagged `sha-<commit>` and `main`) with provenance and SBOM attestations (left out, with a notice, in a private repository owned by a user account, where GitHub cannot store them), and deployed to **staging**. |
| Tag `v1.2.3` | The same (the image is also tagged `1.2.3`), deployed to staging and then, once a reviewer approves, to **production**. |

The image is built by `dotnet publish -t:PublishContainer`; the Dockerfile is for local builds only. It is built on
Microsoft's chiseled image (`mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-extra`, set by `container-family`
in the pipeline): only what .NET needs, with ICU and time zone data, and no shell, package manager or system tools.
That leaves the vulnerability scan much less to flag, and the image is about 140 MB smaller. Without a shell,
`docker exec ... sh` does not work: read `docker logs`, or remove `container-family` from the pipeline to build on
the full `aspnet:11.0` image again. The deployment's health check runs on the host, so it needs nothing inside the
container.

## Before the first deployment

1. **A Docker host per environment**: Linux with Docker Engine, the Compose plugin and `curl`, and a `deploy` user
   in the `docker` group that you can reach with an SSH key. The factory's
   [host setup](https://github.com/Vercuski/SoftwareFactory/blob/main/docs/delivery-pipeline.md#setting-up-a-host)
   has the commands.
2. **Environments** (*Settings → Environments*): `staging` and `production`, with these secrets in each:

   | Secret | Value |
   | --- | --- |
   | `DEPLOY_HOST` | The host's name or address |
   | `DEPLOY_USER` | `deploy` |
   | `DEPLOY_SSH_KEY` | The deploy user's private key |
   | `DEPLOY_KNOWN_HOSTS` | `ssh-keyscan -t ed25519 <host>` |
   | `DEPLOY_ENV_FILE` | `DB_PASSWORD=<a strong password>`, one `KEY=VALUE` per line |

   On `production`, add **required reviewers** and limit deployments to `v*` tags.
3. **CodeQL** needs GitHub Advanced Security on a private repository. Without it, set `codeql: false` on the `ci`
   job; a service created with `--codeql false` already has it. Remove that line to turn CodeQL back on.

## What is deployed

`deploy/docker-compose.yml` runs the API (on port 8080 of the host) and its database, with the data in a Docker
volume. `DEPLOY_ENV_FILE` can also set `DB_NAME` (default `app`) and `API_PORT` (change `health-url` in the
pipeline with it). The database password ends up in the connection string, so do not use `;` in it.

The deployment waits for `/health`, which includes the database check. If it does not answer within the
`health-timeout`, the previous deployment is started again and the job fails. The database's schema is not
created or migrated by the deployment: apply your migrations before deploying a version that needs them.

To use a database you already run, remove the `db` services and the `depends_on` from the compose file, replace
the two connection strings with `${QUERY_DB_CONNECTION:?}` and `${COMMAND_DB_CONNECTION:?}`, and set those two in
`DEPLOY_ENV_FILE`.

#!/usr/bin/env bash
# Generates a solution with --aspire and starts its AppHost for real, then checks that:
#   1. every project the AppHost starts becomes healthy (a project without a health check: running)
#   2. each one's logs reach the Aspire dashboard through OpenTelemetry
# It then stops the AppHost and removes the containers and data volumes it created.
#
# Usage: smoke-aspire.sh <case-name> [dotnet new options...]
#   e.g. smoke-aspire.sh postgresql --database PostgreSql
# Requires Docker, the installed template, and the Aspire CLI (dotnet tool install --global Aspire.Cli).
# ASPIRE_CLI overrides the command used to run the CLI.
set -euo pipefail

CASE="$1"; shift
WORK="${VERIFY_WORK_DIR:-${TMPDIR:-/tmp}/vsca-aspire}/$CASE"
NAME="Acme.Smoke"
ASPIRE="${ASPIRE_CLI:-aspire}"
export NO_COLOR=1

fail() { echo "FAIL [$CASE]: $*" >&2; exit 1; }

rm -rf "$WORK" && mkdir -p "$WORK"
dotnet new vsca -n "$NAME" -o "$WORK" --aspire "$@" >/dev/null
cd "$WORK"

cli() { local command="$1"; shift; "$ASPIRE" $command "$@" --apphost "$NAME.AppHost/$NAME.AppHost.csproj" --nologo --non-interactive; }
# Cleaning up fails while a container is still shutting down (SQL Server takes a while), so retry.
cleanup() {
  for _ in $(seq 1 12); do
    cli stop --force --volumes >/dev/null 2>&1 && return
    sleep 5
  done
  echo "warning: could not remove every container and volume of $CASE" >&2
}
trap cleanup EXIT

# The http profile needs no trusted development certificate.
cli start --launch-profile http >start.log 2>&1 || { tail -40 start.log; fail "the AppHost did not start"; }

resources="api"
for resource in $resources; do
  cli "wait $resource" --timeout 300 >wait.log 2>&1 || { tail -5 wait.log; cli "logs $resource" 2>/dev/null | tail -40; fail "$resource did not become healthy"; }
  logged=false
  for _ in $(seq 1 15); do
    if cli "otel logs $resource" --limit 1 --format Json 2>/dev/null | grep -q '"logId"'; then logged=true; break; fi
    sleep 2
  done
  [ "$logged" = true ] || fail "no OpenTelemetry logs from $resource"
done

echo "PASS [$CASE] healthy, with telemetry:" $resources

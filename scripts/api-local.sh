#!/usr/bin/env bash
# Corre la API en http://localhost:5062 contra el PostgreSQL local, sin leer BookIt.API/.env.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
source "$root/scripts/local-env.sh"
exec dotnet run --no-launch-profile --project "$root/BookIt.API"

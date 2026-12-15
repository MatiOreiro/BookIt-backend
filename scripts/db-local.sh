#!/usr/bin/env bash
# PostgreSQL local y aislado en .localdb/, puerto 55432. Uso: db-local.sh start|stop
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
bin="${PG_BIN:-/c/Program Files/PostgreSQL/18/bin}"
data="$root/.localdb/data"

running() { "$bin/pg_ctl" -D "$data" status >/dev/null 2>&1; }

case "${1:-}" in
  start)
    if [ ! -f "$data/PG_VERSION" ]; then
      mkdir -p "$root/.localdb"
      "$bin/initdb" -D "$data" -U postgres -A trust -E UTF8 --locale=C >/dev/null
    fi
    running || "$bin/pg_ctl" -D "$data" -o "-p 55432 -c listen_addresses=127.0.0.1" -l "$root/.localdb/server.log" -w start >/dev/null 2>&1
    [ "$("$bin/psql" -h 127.0.0.1 -p 55432 -U postgres -tAc "select count(*) from pg_database where datname='bookit'" | tr -d '\r')" = 1 ] ||
      "$bin/createdb" -h 127.0.0.1 -p 55432 -U postgres bookit
    echo "PostgreSQL local listo en 127.0.0.1:55432"
    ;;
  stop) if running; then "$bin/pg_ctl" -D "$data" -m fast stop >/dev/null; fi; echo "PostgreSQL local detenido" ;;
  *) echo "uso: $0 start|stop" >&2; exit 2 ;;
esac

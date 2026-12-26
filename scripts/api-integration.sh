#!/usr/bin/env bash
# Integration checks for the ModularRoutingTest API (backend/Api).
# Starts an isolated instance on port 5090 and verifies endpoints,
# module blocking (403), Sales plugin discovery (fail-closed 403),
# frontend asset discovery/serving (decision 18), validation and
# persistence across a restart.
# Requirements: Git Bash, curl, dotnet SDK, node/npm (Sales web build),
# taskkill/netstat (Windows); sqlcmd is optional: without it the fail-closed
# scenario is skipped and counted in the summary ("N skipped"), test-data
# cleanup is skipped too.
#
# Usage: bash scripts/api-integration.sh
# Overrides: BASE_URL, PORT, BUILD_DIR, SQLCMD_SERVER, SQLCMD_DB.

set -u

BASE_URL="${BASE_URL:-http://localhost:5090}"
PORT="${PORT:-5090}"
REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"

# POSIX-style build dir; dotnet receives the Windows form via cygpath.
if command -v cygpath >/dev/null 2>&1; then
  BUILD_DIR="${BUILD_DIR:-$(cygpath -u "${TEMP:-/tmp}")/mrt-api-integration}"
  WIN_BUILD_DIR="$(cygpath -w "$BUILD_DIR")"
else
  BUILD_DIR="${BUILD_DIR:-/tmp/mrt-api-integration}"
  WIN_BUILD_DIR="$BUILD_DIR"
fi
EXE="$BUILD_DIR/Api.exe"
BUILD_LOG="$(dirname "$BUILD_DIR")/mrt-api-build.log"
SALES_BUILD_LOG="$(dirname "$BUILD_DIR")/mrt-sales-build.log"
PLUGINS_DIR="$REPO_ROOT/Plugins"
if command -v cygpath >/dev/null 2>&1; then
  WIN_PLUGINS_DIR="$(cygpath -w "$PLUGINS_DIR")"
else
  WIN_PLUGINS_DIR="$PLUGINS_DIR"
fi

SQLCMD_SERVER="${SQLCMD_SERVER:-(localdb)\MSSQLLocalDB}"
SQLCMD_DB="${SQLCMD_DB:-ModularRoutingTest}"
MARKER_EMAIL="integration-test@mrt.local"

PASSED=0
FAILED=0
SKIPPED=0
INSTANCE_PID=""

log() { printf '%s\n' "$*"; }
pass() { PASSED=$((PASSED + 1)); log "PASS: $1"; }
fail() { FAILED=$((FAILED + 1)); log "FAIL: $1"; }

check_status() {
  # check_status <name> <expected> <curl args...>
  local name="$1" expected="$2" actual
  shift 2
  actual=$(curl -s -o /dev/null -w "%{http_code}" "$@")
  if [ "$actual" = "$expected" ]; then
    pass "$name"
  else
    fail "$name (expected $expected, got $actual)"
  fi
}

check_body_contains() {
  local name="$1" body="$2" needle="$3"
  case "$body" in
    *"$needle"*) pass "$name" ;;
    *) fail "$name (response does not contain '$needle')" ;;
  esac
}

sql() {
  # Runs a cleanup query when sqlcmd is available; otherwise warns and skips.
  if command -v sqlcmd >/dev/null 2>&1; then
    sqlcmd -S "$SQLCMD_SERVER" -E -d "$SQLCMD_DB" -Q "$1" -W -l 10 >/dev/null 2>&1
  else
    log "WARN: sqlcmd not available; skipping cleanup: $1"
  fi
}

wait_ready() {
  local i
  for i in $(seq 1 30); do
    if curl -s -o /dev/null "$BASE_URL/api/health"; then
      return 0
    fi
    sleep 1
  done
  log "ERROR: API did not become ready on $BASE_URL"
  exit 1
}

start_instance() {
  # Absolute Plugins path: the script can run from any working directory, and the
  # Sales plugin artifacts must be discovered deterministically.
  ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS="$BASE_URL" \
    Modules__PluginsPath="$WIN_PLUGINS_DIR" \
    "$EXE" >"$BUILD_DIR/instance.log" 2>&1 &
  INSTANCE_PID=$!
  wait_ready
}

stop_instance() {
  # Kills only the process this script started, found by listening port.
  local pid
  pid=$(netstat -ano | grep ":$PORT " | grep LISTENING | head -1 | awk '{print $NF}')
  if [ -n "$pid" ]; then
    taskkill //F //PID "$pid" >/dev/null 2>&1
  fi
  if [ -n "$INSTANCE_PID" ]; then
    wait "$INSTANCE_PID" 2>/dev/null
    INSTANCE_PID=""
  fi
}

cleanup() { stop_instance; }
trap cleanup EXIT

log "== Building backend into $BUILD_DIR"
if ! dotnet build "$REPO_ROOT/backend/Api/Api.csproj" -o "$WIN_BUILD_DIR" >"$BUILD_LOG" 2>&1; then
  log "ERROR: backend build failed; last lines of $BUILD_LOG:"
  tail -20 "$BUILD_LOG" 2>/dev/null
  exit 1
fi
if [ ! -f "$EXE" ]; then
  log "ERROR: backend build succeeded but $EXE is missing"
  exit 1
fi

log "== Building Sales plugin into $PLUGINS_DIR/Sales"
# The exit code is the primary check: build artifacts outlive a failed build
# (OutputPath points outside the project directory), so existence alone
# could mask a stale successful build from an earlier run.
if ! dotnet build "$REPO_ROOT/modules/Sales/Sales.csproj" >"$SALES_BUILD_LOG" 2>&1; then
  log "ERROR: Sales plugin build failed; last lines of $SALES_BUILD_LOG:"
  tail -20 "$SALES_BUILD_LOG" 2>/dev/null
  exit 1
fi
if [ ! -f "$PLUGINS_DIR/Sales/manifest.json" ] || [ ! -f "$PLUGINS_DIR/Sales/Sales.dll" ]; then
  log "ERROR: Sales artifacts missing after a successful build:"
  ls "$PLUGINS_DIR/Sales" 2>/dev/null
  exit 1
fi

log "== Building Sales frontend module into $PLUGINS_DIR/Sales/web"
# The web build is the module's deployed layout (decision 7): vite emits index.js
# into Plugins/Sales/web (emptyOutDir), which the host serves under /modules-static/.
if ! command -v npm >/dev/null 2>&1; then
  log "ERROR: npm is required to build the Sales frontend module"
  exit 1
fi
SALES_WEB_DIR="$REPO_ROOT/modules/Sales/web"
SALES_WEB_BUILD_LOG="$(dirname "$BUILD_DIR")/mrt-sales-web-build.log"
# Always install (no node_modules guard): npm reconciles the tree with the committed
# lockfile, so dependency changes cannot be masked by a stale node_modules.
if ! (cd "$SALES_WEB_DIR" && npm install --no-audit --no-fund) >>"$SALES_WEB_BUILD_LOG" 2>&1; then
  log "ERROR: npm install for modules/Sales/web failed; last lines:"
  tail -20 "$SALES_WEB_BUILD_LOG"
  exit 1
fi
if ! (cd "$SALES_WEB_DIR" && npm run build) >>"$SALES_WEB_BUILD_LOG" 2>&1; then
  log "ERROR: Sales web build failed; last lines:"
  tail -20 "$SALES_WEB_BUILD_LOG"
  exit 1
fi
if [ ! -f "$PLUGINS_DIR/Sales/web/index.js" ]; then
  log "ERROR: Sales web artifact missing after a successful build:"
  ls "$PLUGINS_DIR/Sales/web" 2>/dev/null
  exit 1
fi

log "== Starting instance #1"
start_instance

log "-- Endpoints"
check_status "GET /api/health returns 200" 200 "$BASE_URL/api/health"
check_status "GET /api/modules returns 200" 200 "$BASE_URL/api/modules"
check_status "GET /api/customers returns 200" 200 "$BASE_URL/api/customers"
check_status "GET /api/products returns 200" 200 "$BASE_URL/api/products"
check_status "GET unknown customer id returns 404" 404 "$BASE_URL/api/customers/999999"

log "-- Validation"
check_status "POST valid customer returns 201" 201 \
  -X POST "$BASE_URL/api/customers" -H "Content-Type: application/json" \
  -d '{"name":"Script Check","email":"script-check@mrt.local"}'
check_status "POST customer without email returns 400" 400 \
  -X POST "$BASE_URL/api/customers" -H "Content-Type: application/json" -d '{"name":"NoEmail"}'
check_status "POST valid product returns 201" 201 \
  -X POST "$BASE_URL/api/products" -H "Content-Type: application/json" \
  -d '{"name":"Script Product","price":1.50}'
check_status "POST product with negative price returns 400" 400 \
  -X POST "$BASE_URL/api/products" -H "Content-Type: application/json" \
  -d '{"name":"Bad","price":-1}'

log "-- Module blocking"
check_status "PATCH customers disabled returns 200" 200 \
  -X PATCH "$BASE_URL/api/modules/customers" -H "Content-Type: application/json" \
  -d '{"isEnabled":false}'
check_status "GET /api/customers returns 403 when disabled" 403 "$BASE_URL/api/customers"
check_status "GET customer by id returns 403 when disabled" 403 "$BASE_URL/api/customers/1"
check_status "POST /api/customers returns 403 when disabled" 403 \
  -X POST "$BASE_URL/api/customers" -H "Content-Type: application/json" \
  -d '{"name":"X","email":"x@x.pl"}'
check_status "GET /api/health stays 200 while customers disabled" 200 "$BASE_URL/api/health"
check_status "GET /api/modules stays 200 while customers disabled" 200 "$BASE_URL/api/modules"
check_status "PATCH products works while customers disabled" 200 \
  -X PATCH "$BASE_URL/api/modules/products" -H "Content-Type: application/json" \
  -d '{"isEnabled":false}'
check_status "GET /api/products returns 403 when disabled" 403 "$BASE_URL/api/products"
check_status "PATCH unknown module returns 404" 404 \
  -X PATCH "$BASE_URL/api/modules/nope" -H "Content-Type: application/json" \
  -d '{"isEnabled":true}'
check_status "PATCH without isEnabled returns 400" 400 \
  -X PATCH "$BASE_URL/api/modules/customers" -H "Content-Type: application/json" -d '{}'
check_status "PATCH customers enabled again returns 200" 200 \
  -X PATCH "$BASE_URL/api/modules/customers" -H "Content-Type: application/json" \
  -d '{"isEnabled":true}'

log "-- Sales plugin (discovered, fail-closed)"
# The plugin is built into Plugins/Sales, but no 'sales' Modules row exists yet (the
# startup upsert lands in task 07), so fail-closed must answer 403. A 404 instead
# would mean discovery never loaded the plugin assembly. A stale row would make
# the 403 assertion unreliable, so check the precondition first (read-only).
if command -v sqlcmd >/dev/null 2>&1; then
  sales_rows=$(sqlcmd -S "$SQLCMD_SERVER" -E -d "$SQLCMD_DB" \
    -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM Modules WHERE Name = 'sales'" \
    -W -h -1 -l 10 2>/dev/null | head -1 | tr -d '[:space:]')
  if [ -n "$sales_rows" ] && [ "$sales_rows" != "0" ]; then
    fail "sales precondition: stale 'sales' Modules row present ($sales_rows); expected none before the task 07 upsert"
  fi
fi
check_status "GET /api/sales/items returns 403 when the sales module is not enabled" 403 "$BASE_URL/api/sales/items"
modules_body=$(curl -s "$BASE_URL/api/modules")
# Decision 18: /api/modules merges Modules rows with discovery — 'sales' appears as
# disabled (no row until the task 07 upsert) together with its web entry point URL.
check_body_contains "GET /api/modules lists detected 'sales' as disabled with its web entry point" \
  "$modules_body" \
  '"id":"sales","isEnabled":false,"webEntryPoint":"/modules-static/sales/index.js"'
check_body_contains "GET /api/modules lists modules without web assets with webEntryPoint null" \
  "$modules_body" \
  '"id":"customers","isEnabled":true,"webEntryPoint":null'

log "-- Sales web assets (static serving, decision 18)"
# Serving is status-independent by design (task 06, decision D5): assets are not
# sensitive; API routes and frontend route registration stay fail-closed.
check_status "GET /modules-static/sales/index.js returns 200 while sales is disabled" 200 \
  "$BASE_URL/modules-static/sales/index.js"
served_body=$(curl -s "$BASE_URL/modules-static/sales/index.js")
# Decision 17 regression guards: the artifact must read BOTH bridge halves — a single
# reference would still pass when only one specifier leaked back to node_modules — and
# stay small, because bundling React would blow past the cap (spike: 68 kB vs ~2 kB).
check_body_contains "Served asset reads the react half of the bridge global" \
  "$served_body" "globalThis.__MRT_HOST__.react"
check_body_contains "Served asset reads the jsx half of the bridge global" \
  "$served_body" "globalThis.__MRT_HOST__.jsx"
asset_size=${#served_body}
if [ "$asset_size" -lt 20000 ]; then
  pass "Served asset size stays under the bundle-regression cap ($asset_size bytes)"
else
  fail "Served asset size is $asset_size bytes — React likely bundled into the artifact"
fi
content_type=$(curl -s -o /dev/null -w "%{content_type}" "$BASE_URL/modules-static/sales/index.js")
if [ "$content_type" = "text/javascript" ]; then
  pass "GET /modules-static/sales/index.js serves text/javascript"
else
  fail "GET /modules-static/sales/index.js content type (expected text/javascript, got '$content_type')"
fi
check_status "GET missing web asset returns 404" 404 "$BASE_URL/modules-static/sales/nope.js"
check_status "GET assembly outside web/ is not served (404)" 404 "$BASE_URL/modules-static/sales/Sales.dll"
check_status "GET unknown module static path returns 404" 404 "$BASE_URL/modules-static/nope/index.js"
# --path-as-is sends the raw '../' sequence; Plugins/Sales/manifest.json exists one
# level up, so a 200 here would mean the PhysicalFileProvider sandbox leaked.
traversal_code=$(curl --path-as-is -s -o /dev/null -w "%{http_code}" \
  "$BASE_URL/modules-static/sales/../manifest.json")
if [ "$traversal_code" != "200" ]; then
  pass "GET traversal outside web/ is refused ($traversal_code)"
else
  fail "GET traversal outside web/ returned 200 — sandbox breach"
fi

log "-- Fail-closed status (Modules row missing)"
if command -v sqlcmd >/dev/null 2>&1; then
  # Self-healing: capture the original IsEnabled first, so the row can be
  # restored exactly even if a later statement fails (review finding A).
  original_enabled=$(sqlcmd -S "$SQLCMD_SERVER" -E -d "$SQLCMD_DB" \
    -Q "SET NOCOUNT ON; SELECT CAST(IsEnabled AS int) FROM Modules WHERE Name = 'customers'" \
    -W -h -1 -l 10 2>/dev/null | head -1 | tr -d '[:space:]')
  if [ -z "$original_enabled" ]; then
    fail "fail-closed scenario: no 'customers' row to capture; DB state unexpected"
    SKIPPED=$((SKIPPED + 1))
  elif ! sqlcmd -S "$SQLCMD_SERVER" -E -d "$SQLCMD_DB" \
    -Q "DELETE FROM Modules WHERE Name = 'customers'" -W -l 10 >/dev/null 2>&1; then
    fail "fail-closed scenario: DELETE of 'customers' row failed"
    SKIPPED=$((SKIPPED + 1))
  else
    check_status "GET /api/customers returns 403 when Modules row missing (fail-closed)" 403 "$BASE_URL/api/customers"
    restore_out=$(sqlcmd -S "$SQLCMD_SERVER" -E -d "$SQLCMD_DB" \
      -Q "SET NOCOUNT ON; INSERT INTO Modules (Name, IsEnabled) VALUES ('customers', $original_enabled); SELECT COUNT(*) FROM Modules WHERE Name = 'customers'" \
      -W -h -1 -l 10 2>&1)
    restore_rc=$?
    restored_count=$(printf '%s\n' "$restore_out" | tail -1 | tr -d '[:space:]')
    if [ "$restore_rc" -eq 0 ] && [ "$restored_count" = "1" ]; then
      pass "Modules row restored with original IsEnabled=$original_enabled"
    else
      fail "Modules row restore failed (rc=$restore_rc, output='$restore_out')"
    fi
    if [ "$original_enabled" = "1" ]; then
      check_status "GET /api/customers returns 200 after row restored" 200 "$BASE_URL/api/customers"
    else
      check_status "GET /api/customers returns 403 after row restored (original IsEnabled=0)" 403 "$BASE_URL/api/customers"
    fi
  fi
else
  log "SKIP: sqlcmd not available; fail-closed Modules-row scenario not run"
  SKIPPED=$((SKIPPED + 1))
fi

log "-- Persistence across restart"
check_status "POST marker customer returns 201" 201 \
  -X POST "$BASE_URL/api/customers" -H "Content-Type: application/json" \
  -d "{\"name\":\"Marker\",\"email\":\"$MARKER_EMAIL\"}"
stop_instance

log "== Starting instance #2"
start_instance
body=$(curl -s "$BASE_URL/api/customers")
check_body_contains "Marker customer survives restart" "$body" "$MARKER_EMAIL"

log "-- Restore state"
sql "DELETE FROM Customers WHERE Email IN ('$MARKER_EMAIL', 'script-check@mrt.local')"
sql "DELETE FROM Products WHERE Name = 'Script Product'"
check_status "PATCH products enabled again returns 200" 200 \
  -X PATCH "$BASE_URL/api/modules/products" -H "Content-Type: application/json" \
  -d '{"isEnabled":true}'
stop_instance

log "== Summary: $PASSED passed, $FAILED failed, $SKIPPED skipped"
[ "$FAILED" -eq 0 ]
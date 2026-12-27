#!/usr/bin/env bash
# Integration checks for the ModularRoutingTest API (backend/Api).
# Starts an isolated instance on port 5090 and verifies endpoints,
# module blocking (403), Sales plugin discovery + startup upsert
# (decision 13) and its lifecycle (decision 9 migrations, decision 15
# disable), frontend asset discovery/serving (decision 18), validation,
# persistence across a restart, the isDetected field (task 08, decision
# 12 — registered modules vs. an orphan Modules row) and the admin
# gate on PATCH /api/modules/{id} (spec decision 45: Development
# environment + Modules:AdminPanelEnabled, enforced on the API).
# Requirements: Git Bash, curl, dotnet SDK, node/npm (Sales web build),
# taskkill/netstat (Windows); sqlcmd is optional: without it the fail-closed
# scenario is skipped and counted in the summary ("N skipped"), the test-data
# cleanup and the pre-start 'sales' row reset are skipped too; the
# upsert-default proof is gated on that reset and is then skipped — determinism
# rests on the normalization PATCH in the sales section.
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
SALES_ROW_RESET=0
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
  # Args: environment name, then optional extra env assignments (e.g. gate flags).
  # Runs from the build directory: ContentRoot defaults to the working directory, and the
  # appsettings.json copied there carries the Modules:* config (task 08: AdminPanelEnabled).
  # exec keeps $! the actual host process for stop_instance. Absolute Plugins path: the
  # Sales plugin artifacts must be discovered deterministically from any working directory.
  local env_name="$1"; shift
  (
    cd "$BUILD_DIR" || exit 1
    exec env ASPNETCORE_ENVIRONMENT="$env_name" ASPNETCORE_URLS="$BASE_URL" \
      Modules__PluginsPath="$WIN_PLUGINS_DIR" "$@" "$EXE"
  ) >"$BUILD_DIR/instance.log" 2>&1 &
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

# True upsert proof (task 07 review): drop the 'sales' Modules row before instance #1
# starts, so the startup upsert (decision 13) must recreate it — the sales section then
# captures /api/modules BEFORE any PATCH, proving the row was created disabled by default
# (decisions 13/14). SALES_ROW_RESET gates that proof on the reset actually having run;
# the normalization PATCH keeps the suite deterministic without it. The
# SalesItems table and its migration state deliberately persist (intended installed
# state, decision 15): the migration proof stays exact on a fresh database and acts as a
# regression check on re-runs.
if command -v sqlcmd >/dev/null 2>&1; then
  if sqlcmd -S "$SQLCMD_SERVER" -E -d "$SQLCMD_DB" \
    -Q "DELETE FROM Modules WHERE Name = 'sales'" -W -l 10 >/dev/null 2>&1; then
    SALES_ROW_RESET=1
    log "Reset 'sales' Modules row before instance #1 — the startup upsert must recreate it"
  else
    log "WARN: sqlcmd reset of the 'sales' row failed — expected on a fresh DB (the Modules table does not exist yet); the upsert-default proof is skipped for this run"
  fi
else
  log "NOTE: sqlcmd not available; 'sales' row not reset — the upsert-default proof is skipped for this run"
fi

log "== Starting instance #1"
start_instance Development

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

log "-- Sales plugin (discovered, upserted, fail-closed)"
# Default-at-creation proof (task 07 review, finding M1): when the pre-start reset ran,
# the row was absent at startup, so its state in /api/modules BEFORE any PATCH is exactly
# what the upsert created — disabled by default (decisions 13/14). Without the reset (no
# sqlcmd) the row may pre-date this startup, so the proof is skipped and determinism
# rests on the normalization PATCH below.
if [ "$SALES_ROW_RESET" = "1" ]; then
  upsert_body=$(curl -s "$BASE_URL/api/modules")
  check_body_contains "Startup upsert created the 'sales' row disabled by default" \
    "$upsert_body" \
    '"id":"sales","isEnabled":false'
fi
# Normalization (task 07 review): force the row to disabled before asserting, so a
# leftover from a previous run or a manual toggle cannot break determinism. With the
# reset above, the PATCH 200 also proves THIS startup's upsert created the row —
# SetEnabled answers 404 for a missing row.
check_status "PATCH sales normalized to disabled returns 200 (row present)" 200 \
  -X PATCH "$BASE_URL/api/modules/sales" -H "Content-Type: application/json" \
  -d '{"isEnabled":false}'
# Decision 13 (task 07): the upsert default is fail-closed (decision 14) — the API answers
# 403 until an admin enables the module. A 404 here would mean the catalog has no 'sales'
# route at all, i.e. discovery never loaded the plugin assembly; a missing Modules row
# still yields 403 (fail-closed), never 404.
check_status "GET /api/sales/items returns 403 when the sales module is not enabled" 403 "$BASE_URL/api/sales/items"
modules_body=$(curl -s "$BASE_URL/api/modules")
# Decision 18: /api/modules lists every registered module — 'sales' now comes from its
# upserted row (decision 13) with the discovered web entry point attached.
check_body_contains "GET /api/modules lists detected 'sales' as disabled with its web entry point" \
  "$modules_body" \
  '"id":"sales","isEnabled":false,"webEntryPoint":"/modules-static/sales/index.js"'
check_body_contains "GET /api/modules lists modules without web assets with webEntryPoint null" \
  "$modules_body" \
  '"id":"customers","isEnabled":true,"webEntryPoint":null'
# Task 08 (decision 12): isDetected marks the ids the host registers in this run —
# 'sales' comes from a discovered plugin, 'customers' from the built-in list.
check_body_contains "GET /api/modules marks discovered 'sales' as detected" \
  "$modules_body" \
  '"id":"sales","isEnabled":false,"webEntryPoint":"/modules-static/sales/index.js","isDetected":true'
check_body_contains "GET /api/modules marks built-in 'customers' as detected" \
  "$modules_body" \
  '"id":"customers","isEnabled":true,"webEntryPoint":null,"isDetected":true'

log "-- Sales lifecycle (decision 9 migrations, decision 15 disable)"
# The row's existence was proved by the normalization PATCH above. The GET 200 proves the
# SalesItems table with its seed data exists — on a fresh database that means THIS startup
# ran the module migration (decision 9); on re-runs the table deliberately persists
# (decision 15) and the check acts as a regression check. The scenario ends with sales
# disabled again — the upsert default (decision 14).
check_status "PATCH sales enabled returns 200" 200 \
  -X PATCH "$BASE_URL/api/modules/sales" -H "Content-Type: application/json" \
  -d '{"isEnabled":true}'
check_status "GET /api/sales/items returns 200 once enabled (SalesItems table present)" 200 "$BASE_URL/api/sales/items"
sales_body=$(curl -s "$BASE_URL/api/sales/items")
check_body_contains "GET /api/sales/items serves the migration seed data" "$sales_body" "Licencja"
# Sales panel parity task (.scratch/sales-panel): the detail-page endpoint (GET by id,
# mirrored on the built-in modules) and the add-sale POST the /sales/new form calls.
# The item id comes from the seeded list captured above.
first_item_id=$(printf '%s\n' "$sales_body" | grep -o '"id":[0-9]*' | head -1 | cut -d: -f2)
if [ -n "$first_item_id" ]; then
  check_status "GET /api/sales/items/{id} returns 200 for an existing item" 200 \
    "$BASE_URL/api/sales/items/$first_item_id"
  item_body=$(curl -s "$BASE_URL/api/sales/items/$first_item_id")
  check_body_contains "GET /api/sales/items/{id} serves the item fields" \
    "$item_body" "\"id\":$first_item_id,\"name\""
else
  fail "sales lifecycle: could not parse an item id from the list (empty SalesItems?)"
fi
check_status "GET /api/sales/items/999999 returns 404 for a missing item" 404 "$BASE_URL/api/sales/items/999999"
check_status "POST /api/sales/items valid returns 201 (the /sales/new form path)" 201 \
  -X POST "$BASE_URL/api/sales/items" -H "Content-Type: application/json" \
  -d '{"name":"Script Sale","price":9.99}'
check_status "PATCH sales disabled returns 200" 200 \
  -X PATCH "$BASE_URL/api/modules/sales" -H "Content-Type: application/json" \
  -d '{"isEnabled":false}'
check_status "GET /api/sales/items returns 403 when disabled again" 403 "$BASE_URL/api/sales/items"
check_status "GET sales item by id returns 403 when disabled" 403 "$BASE_URL/api/sales/items/1"

log "-- Sales web assets (static serving, decision 18)"
# Serving is status-independent by design (task 06, decision D5): assets are not
# sensitive; API routes and frontend route registration stay fail-closed.
check_status "GET /modules-static/sales/index.js returns 200 while sales is disabled" 200 \
  "$BASE_URL/modules-static/sales/index.js"
served_body=$(curl -s "$BASE_URL/modules-static/sales/index.js")
# Decision 17 regression guards: the artifact must read ALL FOUR bridge halves — a single
# reference would still pass when one specifier leaked back to node_modules — and stay
# small, because bundling React would blow past the cap (spike: 68 kB vs ~2 kB). A leaked
# react-router is small enough to slip under the size cap, so its needle is checked too.
check_body_contains "Served asset reads the react half of the bridge global" \
  "$served_body" "globalThis.__MRT_HOST__.react"
check_body_contains "Served asset reads the jsx half of the bridge global" \
  "$served_body" "globalThis.__MRT_HOST__.jsx"
check_body_contains "Served asset reads the router half of the bridge global" \
  "$served_body" "globalThis.__MRT_HOST__.router"
check_body_contains "Served asset reads the ui half of the bridge global" \
  "$served_body" "globalThis.__MRT_HOST__.ui"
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
start_instance Development
body=$(curl -s "$BASE_URL/api/customers")
check_body_contains "Marker customer survives restart" "$body" "$MARKER_EMAIL"
# Task 07 review: the restart upsert must leave the existing disabled 'sales' row untouched
# (decision 13: existing rows are never modified) — an upsert that reset or re-inserted rows
# would flip this 403 to 200.
check_status "GET /api/sales/items returns 403 after restart (upsert left the disabled row untouched)" 403 "$BASE_URL/api/sales/items"

log "-- Orphan Modules row (task 08, decision 12)"
# A Modules row the host does not register (synthetic probe — never a seed row) must keep
# its stored status but arrive with isDetected=false, so the admin panel can flag it stale.
# Self-healing: the probe is normalized to enabled=1 on insert and deleted in cleanup, so
# a crashed earlier run cannot break determinism.
if command -v sqlcmd >/dev/null 2>&1; then
  if sqlcmd -S "$SQLCMD_SERVER" -E -d "$SQLCMD_DB" \
    -Q "IF NOT EXISTS (SELECT 1 FROM Modules WHERE Name = 'orphanprobe') INSERT INTO Modules (Name, IsEnabled) VALUES ('orphanprobe', 1); ELSE UPDATE Modules SET IsEnabled = 1 WHERE Name = 'orphanprobe';" \
    -W -l 10 >/dev/null 2>&1; then
    orphan_body=$(curl -s "$BASE_URL/api/modules")
    check_body_contains "GET /api/modules lists an orphan row enabled but not detected" \
      "$orphan_body" \
      '"id":"orphanprobe","isEnabled":true,"webEntryPoint":null,"isDetected":false'
  else
    # A failed probe insert is a failure, not a skip — FAILED alone keeps the summary honest.
    fail "orphan scenario: probe INSERT/UPDATE failed"
  fi
else
  log "SKIP: sqlcmd not available; orphan-row scenario not run"
  SKIPPED=$((SKIPPED + 1))
fi

log "-- Restore state"
sql "DELETE FROM Customers WHERE Email IN ('$MARKER_EMAIL', 'script-check@mrt.local')"
sql "DELETE FROM Products WHERE Name = 'Script Product'"
sql "DELETE FROM SalesItems WHERE Name = 'Script Sale'"
sql "DELETE FROM Modules WHERE Name = 'orphanprobe'"
check_status "PATCH products enabled again returns 200" 200 \
  -X PATCH "$BASE_URL/api/modules/products" -H "Content-Type: application/json" \
  -d '{"isEnabled":true}'
stop_instance

log "-- Admin gate: flag off (spec decision 45, task 08)"
start_instance Development Modules__AdminPanelEnabled=false
# The gate covers the API, not just the UI: even a well-formed PATCH answers 403, and the
# gate runs before business validation — a JSON-valid body missing isEnabled gets 403,
# never 400. (A body that fails to parse as JSON is bound before the handler and answers
# 400 regardless of the gate — see the comment in Program.cs.)
check_status "PATCH customers returns 403 when Modules__AdminPanelEnabled=false" 403 \
  -X PATCH "$BASE_URL/api/modules/customers" -H "Content-Type: application/json" \
  -d '{"isEnabled":false}'
gated_body=$(curl -s -X PATCH "$BASE_URL/api/modules/customers" \
  -H "Content-Type: application/json" -d '{"isEnabled":false}')
check_body_contains "Gated PATCH explains the refusal" "$gated_body" "Admin panel is disabled"
check_status "PATCH missing isEnabled returns 403 before business validation" 403 \
  -X PATCH "$BASE_URL/api/modules/customers" -H "Content-Type: application/json" -d '{}'
check_status "GET /api/customers returns 200 — the gated PATCH changed nothing" 200 "$BASE_URL/api/customers"
check_status "GET /api/modules stays public while the gate is closed" 200 "$BASE_URL/api/modules"
stop_instance

log "-- Admin gate: non-Development environment (spec decision 45, task 08)"
# User secrets load in Development only (ASP.NET Core behavior — verified empirically), so
# the Production host gets its connection string from the environment: the same trusted-auth
# assumption the sqlcmd checks already make (SQLCMD_SERVER / SQLCMD_DB / -E).
CONNECTION_STRING="Server=$SQLCMD_SERVER;Database=$SQLCMD_DB;Trusted_Connection=True;TrustServerCertificate=True"
start_instance Production "ConnectionStrings__ModularRoutingTest=$CONNECTION_STRING"
check_status "PATCH customers returns 403 outside the Development environment" 403 \
  -X PATCH "$BASE_URL/api/modules/customers" -H "Content-Type: application/json" \
  -d '{"isEnabled":false}'
check_status "GET /api/modules stays public in Production" 200 "$BASE_URL/api/modules"
stop_instance

log "== Summary: $PASSED passed, $FAILED failed, $SKIPPED skipped"
[ "$FAILED" -eq 0 ]
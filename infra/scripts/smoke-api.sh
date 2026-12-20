#!/usr/bin/env bash
# API smoke test for a deployed Hoss: drives the real HTTP API with curl + jq.
#   create a game -> four players join (two per team) -> all ready up -> the dealer deals ->
#   each player's view shows stage Bidding and six cards -> the SignalR hub negotiates.
# Each seat's moves and its own view carry the seat token its join returned (X-Hoss-Seat).
# Leaves one small finished-dealing game behind (players named smoke-<run id>-<n>).
#
# Usage: infra/scripts/smoke-api.sh https://<fqdn>
# Env:   GITHUB_RUN_ID (tags the player names; default "local"), GITHUB_STEP_SUMMARY (the game id is
#        written there), SMOKE_RETRIES / SMOKE_RETRY_SECONDS (retries for the first database call and
#        the reads, default 8 x 15 s: a free serverless database may still be resuming).
# Fails with a GitHub ::error:: naming the step, the HTTP status and the response body.
set -euo pipefail

BASE_URL="${1:-}"
if [ -z "$BASE_URL" ]; then
  echo "::error::smoke-api.sh: usage: smoke-api.sh <base url>, e.g. https://app.example.com"
  exit 2
fi
BASE_URL="${BASE_URL%/}"
RUN_TAG="smoke-${GITHUB_RUN_ID:-local}"
RETRIES="${SMOKE_RETRIES:-8}"
RETRY_SECONDS="${SMOKE_RETRY_SECONDS:-15}"
BODY="$(mktemp)"
trap 'rm -f "$BODY" "$BODY.err"' EXIT

fail() {
  echo "::error::$1"
  exit 1
}

# Each call leaves the response body in $BODY (read it with `cat "$BODY"`), never in a subshell, so
# LAST_CODE / LAST_ERROR survive for the retry decision and the error message.
# call_once <step> <method> <path> [json body]: returns non-zero unless the answer is 2xx. With SEAT set
# (SEAT=<token> call ...), the call carries that seat's token in X-Hoss-Seat (docs/decisions/0005-seat-tokens.md).
call_once() {
  local step="$1" method="$2" path="$3" data="${4:-}"
  local args=(-sS -o "$BODY" -w '%{http_code}' --max-time 60 -X "$method" -H 'Accept: application/json')
  if [ -n "${SEAT:-}" ]; then
    args+=(-H "X-Hoss-Seat: ${SEAT}")
  fi
  if [ -n "$data" ]; then
    args+=(-H 'Content-Type: application/json' --data "$data")
  elif [ "$method" = POST ]; then
    args+=(--data '')
  fi
  : > "$BODY"
  LAST_CODE=$(curl "${args[@]}" "${BASE_URL}${path}" 2> "$BODY.err") || true
  LAST_CODE="${LAST_CODE:-000}"
  if [ "${LAST_CODE:0:1}" != 2 ]; then
    LAST_ERROR="${step}: ${method} ${BASE_URL}${path} answered HTTP ${LAST_CODE}: $(head -c 500 "$BODY")$(head -c 300 "$BODY.err")"
    return 1
  fi
}

# call: one attempt, fails the script on anything but 2xx.
call() {
  call_once "$@" || fail "$LAST_ERROR"
}

# call_retrying: only for calls that are safe to repeat, creating a game (a retry at worst leaves one
# more empty lobby) and reads. Retries on no answer (000), 5xx (database resuming) and 409 (game code
# collision); any other status fails at once.
call_retrying() {
  local attempt
  for attempt in $(seq 1 "$RETRIES"); do
    call_once "$@" && return 0
    case "$LAST_CODE" in
      000 | 5* | 409) ;;
      *) break ;;
    esac
    if [ "$attempt" -lt "$RETRIES" ]; then
      echo "  $1: HTTP $LAST_CODE (attempt $attempt/$RETRIES), retrying in ${RETRY_SECONDS}s"
      sleep "$RETRY_SECONDS"
    fi
  done
  fail "$LAST_ERROR"
}

json() { jq -er "$1" 2>/dev/null <<< "$2"; }

echo "API smoke test against ${BASE_URL}"

call_retrying "Create game" POST /api/games
game=$(cat "$BODY")
game_id=$(json '.gameId' "$game") || fail "Create game: no gameId in $game"
echo "  game $game_id created"
[ -n "${GITHUB_STEP_SUMMARY:-}" ] &&
  echo "Smoke game ${game_id} (players \`${RUN_TAG}-1..4\`) created at ${BASE_URL}" >> "$GITHUB_STEP_SUMMARY"

player_ids=()
declare -A seat_tokens
for n in 1 2 3 4; do
  team=NorthSouth
  [ $((n % 2)) = 0 ] && team=EastWest
  call "Join player $n" POST "/api/games/${game_id}/players" "{\"name\":\"${RUN_TAG}-${n}\",\"team\":\"${team}\"}"
  joined=$(cat "$BODY")
  id=$(json '.playerId' "$joined") || fail "Join player $n: no playerId in $joined"
  seat_tokens[$id]=$(json '.seatToken' "$joined") || fail "Join player $n: no seatToken in $joined"
  player_ids+=("$id")
done
echo "  four players joined: ${player_ids[*]}"

for id in "${player_ids[@]}"; do
  SEAT="${seat_tokens[$id]}" call "Ready up player $id" POST "/api/games/${game_id}/players/${id}/ready"
done
echo "  everyone ready"

call_retrying "Read the game" GET "/api/games/${game_id}"
lobby=$(cat "$BODY")
dealer_seat=$(json '.dealer' "$lobby") || fail "Read the game: no dealer after everyone readied up: $lobby"
dealer=$(json ".players[] | select(.seat == ${dealer_seat}) | .playerId" "$lobby") ||
  fail "Read the game: nobody sits in the dealer's seat ${dealer_seat}: $lobby"
SEAT="${seat_tokens[$dealer]}" call "Deal" POST "/api/games/${game_id}/hands" "{\"playerId\":${dealer}}"
echo "  player $dealer (seat $dealer_seat) dealt"

for id in "${player_ids[@]}"; do
  SEAT="${seat_tokens[$id]}" call_retrying "Read player ${id}'s view" GET "/api/games/${game_id}?playerId=${id}"
  view=$(cat "$BODY")
  stage=$(json '.stage' "$view") || fail "Read player ${id}'s view: no stage in $view"
  cards=$(json '.hand | length' "$view") || fail "Read player ${id}'s view: no hand in $view"
  [ "$stage" = Bidding ] || fail "After the deal: expected stage Bidding, got ${stage}"
  [ "$cards" = 6 ] || fail "After the deal: expected player ${id} to hold 6 cards, got ${cards}"
done
echo "  stage Bidding, every player holds 6 cards"

call "SignalR negotiate" POST "/hubs/game/negotiate?negotiateVersion=1"
negotiate=$(cat "$BODY")
if ! json '.connectionId' "$negotiate" > /dev/null || ! json '.connectionToken' "$negotiate" > /dev/null; then
  fail "SignalR negotiate: no connectionId/connectionToken in $negotiate"
fi
echo "  SignalR hub negotiated"

echo "API smoke test passed (game ${game_id})"

#!/usr/bin/env bash
# A per-read digest of the capture build's session probes (issue #1061), so each blocked issue's read is pulled from
# one small file instead of a search of the message log. Reads, each line with its session time and the map last read:
#   taken (#950)       "capture pickup" lines, only a unit's first and its taken changes, and every "capture chest".
#   locks (#702)       "capture locks", the lock and action words on every change.
#   battle-items (#937) "capture battle-items", the count, each row's two ints and the focused one.
#   formation (#922)   "request via=BattlePartyScreen formation-row", the bit beside the name and row said.
#   archetype (#935)   "capture archetype-rank", what R3's rank read.
# The last three show the first spoken line from transcript.txt from 0.25 s before (a row is said inside the
# input that logs it) to 1.5 s after, on the same clock as the message
# log (src/Metaphor.Hooks/ModEntryPoint.cs). The map is the one the last locks line read.
#
# Usage: session-probes.sh SESSION_FOLDER
# Reads SESSION_FOLDER/message-log.txt (and transcript.txt when there is one), writes SESSION_FOLDER/session-probes.txt
# and prints its name. Refuses a folder inside a git repository, so the digest never lands in the repo. Lines are
# scrubbed of absolute user paths.
set -uo pipefail

usage() { echo "usage: session-probes.sh SESSION_FOLDER" >&2; exit 2; }
[ "$#" -eq 1 ] || usage
folder="$1"
[ -d "$folder" ] || { echo "session-probes: no such folder" >&2; exit 2; }
log="$folder/message-log.txt"
[ -f "$log" ] || { echo "session-probes: no message-log.txt in the folder" >&2; exit 2; }
if git -C "$folder" rev-parse --is-inside-work-tree >/dev/null 2>&1; then
  echo "session-probes: the folder is inside a git repository; pick one outside it" >&2
  exit 2
fi

out="$folder/session-probes.txt"
transcript="$folder/transcript.txt"
[ -f "$transcript" ] || transcript=/dev/null
# The path goes through ENVIRON, not -v, which would read a Windows path's backslashes as escapes (#1096).
SESSION_TRANSCRIPT="$transcript" awk -v cap=30 -v window=1500 -v lead=250 '
  BEGIN { tfile = ENVIRON["SESSION_TRANSCRIPT"] }
  function scrub(s) {
    gsub(/[A-Za-z]:[\\\/]+Users[\\\/]+[^\\\/ ]+/, "<user-path>", s)
    gsub(/\/(home|Users)\/[^\/ ]+/, "<user-path>", s)
    return s
  }
  function field(s, key,   v) {
    if (!match(s, " " key "=[^ ]*")) return "?"
    v = substr(s, RSTART + length(key) + 2, RLENGTH - length(key) - 2)
    return v
  }
  function keep(read, ms, text) {
    count[read]++
    if (count[read] > cap) return
    n[read]++; at[read, n[read]] = ms; row[read, n[read]] = "map=" map " " text
  }
  BEGIN {
    map = "?"
    order[1] = "taken"; title["taken"] = "taken (#950): pickups (first and taken changes) and chests"
    order[2] = "locks"; title["locks"] = "locks (#702): lock and action words on each change"
    order[3] = "battle-items"; title["battle-items"] = "battle-items (#937): count, rows id:quantity candidate and the focused row"
    order[4] = "formation"; title["formation"] = "formation (#922): Formation bit beside the name and row said"
    order[5] = "archetype"; title["archetype"] = "archetype (#935): R3 rank read"
    said["battle-items"] = said["formation"] = said["archetype"] = 1
  }
  { sub(/\r$/, "") }
  $2 != "ms" { next }
  $3 == "capture" && $4 == "locks" {
    map = field($0, "map"); text = $0; sub(/^[0-9]+ ms capture locks /, "", text); sub(/ map=[^ ]*$/, "", text)
    keep("locks", $1, text); next
  }
  $3 == "capture" && $4 == "pickup" {
    unit = field($0, "unit"); taken = field($0, "taken")
    if (!(unit in last) || last[unit] != taken) {
      text = "unit=" unit " row=" field($0, "row") " link=" field($0, "link") " bit=" field($0, "bit")
      keep("taken", $1, text " taken=" ((unit in last) ? last[unit] ">" : "") taken)
    }
    last[unit] = taken; next
  }
  $3 == "capture" && $4 == "chest" { text = $0; sub(/^[0-9]+ ms capture /, "", text); keep("taken", $1, text); next }
  $3 == "capture" && $4 == "battle-items" {
    text = $0; sub(/^[0-9]+ ms capture battle-items /, "", text); keep("battle-items", $1, text); next
  }
  $3 == "capture" && $4 == "archetype-rank" {
    text = $0; sub(/^[0-9]+ ms capture archetype-rank /, "", text); keep("archetype", $1, text); next
  }
  $3 == "request" && $4 == "via=BattlePartyScreen" && $5 == "formation-row" {
    text = $0; sub(/^[0-9]+ ms request via=BattlePartyScreen formation-row /, "", text); keep("formation", $1, text); next
  }
  END {
    nt = 0
    while ((getline line < tfile) > 0) {
      sub(/\r$/, "", line)
      if (line !~ /^[0-9]+ ms /) continue
      nt++; tl[nt] = line; tms[nt] = line + 0
    }
    print "Session probes digest (one section per read)"
    for (o = 1; o <= 5; o++) {
      r = order[o]
      print ""
      print title[r] ": " (count[r] + 0) " lines"
      for (i = 1; i <= n[r]; i++) {
        print "  " at[r, i] " ms " scrub(row[r, i])
        if (!(r in said)) continue
        for (j = 1; j <= nt; j++) {
          if (tms[j] < at[r, i] - lead || tms[j] > at[r, i] + window) continue
          t = tl[j]; sub(/^[0-9]+ ms /, "", t); print "    said " scrub(t); break
        }
      }
      if (count[r] > cap) print "  (" count[r] - cap " more)"
    }
  }' "$log" > "$out" || { echo "session-probes: could not write the digest" >&2; exit 1; }
echo "session-probes: wrote $(basename "$out") in the session folder"

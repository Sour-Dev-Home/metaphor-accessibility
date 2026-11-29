#!/usr/bin/env bash
# The silence list of a by-ear session (#660): every focus move and screen entry the mod logged as silent
# ("silent change=... screen=... index=... count=...", #597) with no spoken line in transcript.txt within 1.5 s after it.
# Both files share one clock ("<ms> ms ", src/Metaphor.Core/ReportLog.cs, src/Metaphor.Core/Announcements/TranscriptAnnouncer.cs), so each entry is
# "<ms> ms <change> <screen> index=<n> count=<n>", never game text.
#
# Usage: session-silence.sh SESSION_FOLDER
# Writes SESSION_FOLDER/session-silence.txt and prints its name. Refuses a folder inside a git repository.
set -uo pipefail

usage() { echo "usage: session-silence.sh SESSION_FOLDER" >&2; exit 2; }
[ "$#" -eq 1 ] || usage
folder="$1"
[ -d "$folder" ] || { echo "session-silence: no such folder" >&2; exit 2; }
# The silent lines are the report log's (ReportLog.Silent), not the Debug-only message log's (#1096).
log="$folder/report-log.txt"
[ -f "$log" ] || { echo "session-silence: no report-log.txt in the folder" >&2; exit 2; }
if git -C "$folder" rev-parse --is-inside-work-tree >/dev/null 2>&1; then
  echo "session-silence: the folder is inside a git repository; pick one outside it" >&2
  exit 2
fi

out="$folder/session-silence.txt"
transcript="$folder/transcript.txt"
[ -f "$transcript" ] || transcript=/dev/null
# The path goes through ENVIRON, not -v, which would read a Windows path's backslashes as escapes (#1096).
SESSION_TRANSCRIPT="$transcript" awk -v window=1500 '
  BEGIN { tfile = ENVIRON["SESSION_TRANSCRIPT"] }
  function field(s, key) {
    if (!match(s, " " key "=[^ ]*")) return "?"
    return substr(s, RSTART + length(key) + 2, RLENGTH - length(key) - 2)
  }
  { sub(/\r$/, ""); if ($2 == "ms" && $3 == "silent" && $4 ~ /^change=/) { ns++; sms[ns] = $1 + 0; srow[ns] = $0 } }
  END {
    while ((getline line < tfile) > 0) {
      sub(/\r$/, "", line)
      if (line !~ /^[0-9]+ ms /) continue
      nt++; tms[nt] = line + 0
    }
    for (i = 1; i <= ns; i++) {
      spoken = 0
      for (j = 1; j <= nt; j++) if (tms[j] >= sms[i] && tms[j] <= sms[i] + window) { spoken = 1; break }
      if (spoken) { late++; continue }
      kept++
      rows[kept] = "  " sms[i] " ms " field(srow[i], "change") " " field(srow[i], "screen") " index=" field(srow[i], "index") " count=" field(srow[i], "count")
    }
    print "Session silence list (focus moves and screen entries with no spoken line within " window " ms)"
    print ""
    print kept + 0 " silent, " late + 0 " spoken after the mod logged them"
    for (i = 1; i <= kept; i++) print rows[i]
  }' "$log" > "$out" || { echo "session-silence: could not write the list" >&2; exit 1; }
echo "session-silence: wrote $(basename "$out") in the session folder"

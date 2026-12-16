#!/usr/bin/env bash
# reads: scripts/release/check-whats-new.sh
# Black-box tests for the release check of the what's-new text (#2078): it fails while the text is unapproved, for
# another version, missing, or over 40 words, and passes on approved text for the version being released.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh"
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
SCRIPT="$ROOT/scripts/release/check-whats-new.sh"

passed=0
failed=0
check() { local n="$1"; shift; if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $n"; fi; }

run() { # $1 version; the file is $WORK/w.txt
  out="$(WHATS_NEW_FILE="$WORK/w.txt" bash "$SCRIPT" "$1" 2>&1)"; status=$?
}
write() { printf 'version: %s\napproved: %s\ntext: %s\n' "$1" "$2" "$3" > "$WORK/w.txt"; }
passes() { run "$1"; [ "$status" -eq 0 ]; }
fails_with() { run "$1"; [ "$status" -ne 0 ] && grep -q -- "$2" <<< "$out"; }

write 0.2.0 yes "Moved a button. Press {help} for help."
check "approved text for the version passes" passes 0.2.0
check "a leading v on the version is ignored" passes v0.2.0

write 0.2.0 no "Moved a button."
check "text marked not approved fails" fails_with 0.2.0 "not approved"

write 0.2.0 yes "Moved a button."
check "text for another version fails" fails_with 0.3.0 "not 0.3.0"

printf 'version: 0.2.0\napproved: yes\n' > "$WORK/w.txt"
check "no text fails" fails_with 0.2.0 "no text"

words="$(printf 'word %.0s' $(seq 1 41))"
write 0.2.0 yes "$words"
check "41 words fails" fails_with 0.2.0 "41 words"
words="$(printf 'word %.0s' $(seq 1 40))"
write 0.2.0 yes "$words"
check "40 words passes" passes 0.2.0

printf '# c\r\nversion: 0.2.0\r\napproved: yes\r\ntext: Hi there.\r\n' > "$WORK/w.txt"
check "CRLF line endings pass" passes 0.2.0

rm -f "$WORK/w.txt"
check "a missing file fails" fails_with 0.2.0 "missing"

echo "check-whats-new tests: $passed passed, $failed failed"
[ "$failed" -eq 0 ]

#!/usr/bin/env bash
# The release check for the "what's new" text (#2078): fails unless src/Metaphor.Core/whats-new.txt is for the version
# being released, is marked "approved: yes" by the maintainer, and holds 1 to 40 words.
#   scripts/release/check-whats-new.sh VERSION    VERSION without the "v", such as 0.2.0
# WHATS_NEW_FILE overrides the file (the tests use it).
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
file="${WHATS_NEW_FILE:-$root/src/Metaphor.Core/whats-new.txt}"
version="${1:-}"
version="${version#v}"
max_words=40

fail() { echo "check-whats-new: $1" >&2; exit 1; }

[ -n "$version" ] || fail "usage: check-whats-new.sh VERSION"
[ -f "$file" ] || fail "$file is missing"

# A "key: value" line; comments start with #. Line endings may be CRLF.
field() { tr -d '\r' < "$file" | grep -iE "^[[:space:]]*$1[[:space:]]*:" | tail -n 1 | sed -E 's/^[^:]*:[[:space:]]*//; s/[[:space:]]+$//' || true; }

file_version="$(field version)"
approved="$(field approved)"
text="$(field text)"

[ "$file_version" = "$version" ] || fail "whats-new.txt is for version '${file_version:-none}', not $version: write this release's text"
[ -n "$text" ] || fail "whats-new.txt has no text for $version"
words="$(printf '%s' "$text" | wc -w | tr -d ' ')"
[ "$words" -le "$max_words" ] || fail "the text is $words words; the most is $max_words"
[ "$(printf '%s' "$approved" | tr '[:upper:]' '[:lower:]')" = yes ] \
  || fail "the text for $version is not approved: the maintainer approves the words with the release notes, then sets 'approved: yes'"
echo "check-whats-new: $version has approved text of $words words"

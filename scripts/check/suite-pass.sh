# shellcheck shell=bash
# Each script suite's own recorded pass (#1120), for scripts/check/run-pester.sh and scripts/check/run-check-suites.sh.
# A suite declares the tracked paths it reads on one or more comment lines in its first 30 lines:
#
#   # reads: scripts/player/ tests/pester/install*
#
# git pathspecs from the repository root ("dir/" is everything below it). Its key is the hash of the index entries
# (`git ls-files -s`) of those paths, the suite itself and its runner's files; a pass is recorded under that key and
# reused while it matches. A suite with no declaration, or one whose declared path matches no tracked file, reads
# everything: it always runs and records nothing. Only `--reuse` turns this on (`check.sh full` passes it on a clean
# tree, and pre-push to the Pester runner outside CI), so CI and a direct run still run every suite. Sourced from the repository root; reads nothing else.
#
# Run globals: suite_reuse_tree, set by suite_reuse_start and read by suite_reuse_valid.

suite_reuse_tree=""
# suite_passes: print the file holding "<suite> <key>" lines, newest first, in the clone's common git dir, so every
# linked worktree shares it (#1607): agents each work in a fresh worktree, and a file per worktree was always empty.
# A key names the content it covers, so a pass from another worktree holds wherever the key matches.
suite_passes() { echo "$(git rev-parse --path-format=absolute --git-common-dir 2> /dev/null)/check-suite-passes"; }
# suite_reads FILE: print the pathspecs FILE declares, every `# reads:` line's on one line; nothing when it declares none.
suite_reads() {
  local line n=0 reads=""
  while [ "$n" -lt 30 ] && IFS= read -r line; do
    n=$((n + 1))
    line="${line%$'\r'}"
    [[ "$line" =~ ^#[[:space:]]+reads:[[:space:]]*(.*)$ ]] && reads="$reads ${BASH_REMATCH[1]}"
  done < "$1"
  reads="${reads#"${reads%%[![:space:]]*}"}"
  [ -z "$reads" ] || echo "$reads"
}
suite_pwsh_version="" suite_pesters=() suite_scanned=""
# suite_pwsh_scan: once, set suite_pwsh_version ("none" without pwsh) and suite_pesters (every Pester version pwsh
# finds, oldest first), from one pwsh start.
suite_pwsh_scan() {
  [ -z "$suite_scanned" ] || return 0
  suite_scanned=1 suite_pwsh_version=none suite_pesters=()
  command -v pwsh > /dev/null || return 0
  local out
  out="$(pwsh -NoProfile -Command '$PSVersionTable.PSVersion.ToString()
    Get-Module Pester -ListAvailable | Sort-Object Version -Unique | ForEach-Object { $_.Version.ToString() }' 2> /dev/null)" ||
    return 0
  mapfile -t suite_pesters <<< "${out//$'\r'/}"
  suite_pwsh_version="${suite_pesters[0]:-none}"
  suite_pesters=("${suite_pesters[@]:1}")
}
# suite_seed SHELL BASH_VERSION RUNNER_FILE...: print what every key covers: the shell the suites run in and its bash
# version (a pass in WSL doesn't serve Git Bash), the pwsh and Pester versions (suite_pwsh_scan), and the index entries
# of the runner's own files. A new bash, pwsh or Pester changes every key, so every suite runs again.
suite_seed() {
  local shell="$1" bash_version="$2"
  shift 2
  suite_pwsh_scan
  echo "shell ${shell:-unknown} bash $bash_version pwsh $suite_pwsh_version pester ${suite_pesters[*]}"
  git ls-files -s -- "$@"
}
# suite_key FILE SEED: print FILE's key, the hash of SEED and the index entries of FILE and its declared paths; exit 1
# when it declares nothing, a declared path matches no tracked file, or an untracked file (not ignored) sits under one,
# which the index can't see.
suite_key() {
  local reads entries untracked paths=()
  reads="$(suite_reads "$1")"
  [ -n "$reads" ] || return 1
  read -ra paths <<< "$reads"
  entries="$(git ls-files -s --error-unmatch -- "${paths[@]}" "$1" 2> /dev/null)" || return 1
  untracked="$(git ls-files -o --exclude-standard -- "${paths[@]}")" && [ -z "$untracked" ] || return 1
  printf '%s\n%s\n' "$2" "$entries" | git hash-object --stdin
}
# suite_reuse_start: exit 0 when the working tree matches the index (the keys read the index, the suites the working
# tree), and note the index's tree for suite_reuse_valid.
suite_reuse_start() {
  git diff --quiet 2> /dev/null && suite_reuse_tree="$(git write-tree 2> /dev/null)" && [ -n "$suite_reuse_tree" ]
}
# suite_reuse_valid: exit 0 when nothing changed since suite_reuse_start, so the keys taken then still hold.
suite_reuse_valid() {
  [ -n "$suite_reuse_tree" ] && git diff --quiet 2> /dev/null && [ "$(git write-tree 2> /dev/null)" = "$suite_reuse_tree" ]
}
# suite_cached SUITE KEY: exit 0 when SUITE passed under KEY.
suite_cached() {
  local file
  file="$(suite_passes)"
  [ -f "$file" ] && grep -qxF -- "$1 $2" "$file"
}
# suite_record SUITE KEY...: record each SUITE KEY pair given as one word "SUITE KEY"; keep the last 3000 (every
# worktree writes here, about 60 suites a run). The temporary file is this process's own, so two worktrees recording
# at once can drop each other's lines (a later run records them again) but never mix one file into the other.
suite_record() {
  local file
  file="$(suite_passes)"
  { printf '%s\n' "$@"; cat "$file" 2> /dev/null || true; } | head -n 3000 > "$file.new.$$" &&
    mv "$file.new.$$" "$file" || rm -f "$file.new.$$"
}

#!/usr/bin/env bash
# The code-smell report (#1052): a report, not a gate. It lists what to split out of band, in small refactor-only
# changes (judgement rule 6 in docs/coding-standards.md), so no task is pushed into a refactor mid-way.
#
#   bash scripts/dev/smells.sh [report] [--tsv FILE] [--build-log FILE]
#       print the smells in src/: files over the line threshold, the members the .NET code-metrics rules flag (CA1502
#       cyclomatic complexity, CA1506 class coupling, at their default thresholds), and parameter lists longer than
#       SMELL_MAX_PARAMS. The metrics come from a build of every src/ project into a temporary folder with those two rules
#       on, or from FILE's MSBuild output with --build-log. --tsv also writes the findings, one per line:
#       kind<TAB>path<TAB>value<TAB>line<TAB>symbol, kind being lines, complexity, coupling or params.
#   bash scripts/dev/smells.sh file TSV
#       the weekly workflow's step (.github/workflows/smells.yml): one refactor: issue in GITHUB_REPOSITORY for each file
#       over the line threshold or with a member over CA1502's, filed once, labelled refactor-when-touched, at most 5 new
#       ones a run (the worst first). Later runs comment on it only when its figures change. It never edits an issue's body, reopens or closes one: a closed issue stays closed and its file
#       isn't filed again. Only issues and comments by GitHub Actions count, so a marker someone else writes is ignored.
#
# Settings: SMELL_MAX_LINES (400, in scripts/check/size.sh, which check.sh's no-growth ratchet shares) and
# SMELL_MAX_PARAMS (5). Duplication isn't measured here: the slow suite's jscpd report covers it (scripts/check.sh slow,
# docs/raw-sources/code-smell-metrics-2026-11-28.md says what was checked). The build restores packages as any build
# does; the only other network use is `gh`, in `file`.
# Exit 0 on success, 1 when gh fails, 2 on a usage error or when the build or a file can't be read.
set -uo pipefail

here="${BASH_SOURCE[0]%/*}"
[ "$here" != "${BASH_SOURCE[0]}" ] || here=.
# shellcheck source=../check/size.sh
source "$here/../check/size.sh" || exit 2
max_params="${SMELL_MAX_PARAMS:-5}"
[[ "$max_params" =~ ^[0-9]+$ ]] || max_params=5
top=10
# The logins GitHub gives the workflow token's issues and comments.
bot_logins=(app/github-actions "github-actions[bot]" github-actions)

die() { echo "smells: $1" >&2; exit 2; }
usage() { die "usage: smells.sh [report] [--tsv FILE] [--build-log FILE] | smells.sh file TSV"; }

tmp="$(mktemp -d)" || die "could not create a temporary folder"
trap 'rm -rf "$tmp"' EXIT

# native PATH: PATH as dotnet reads it (Windows form under Git Bash).
native() { if command -v cygpath > /dev/null; then cygpath -w "$1"; else printf '%s' "$1"; fi; }

# build_log OUT: build every src/ project into a temporary artifacts folder with CA1502 and CA1506 on as warnings, and
# warnings not errors, so the repository's own bin/ and obj/ stay as they are. The rules ship in the SDK's
# NetAnalyzers but no AnalysisLevel turns them on; an analyzer config passed as EditorConfigFiles does.
build_log() {
  local out="$1" proj config targets
  command -v dotnet > /dev/null || die "the metrics need the .NET SDK (dotnet) on PATH, or pass --build-log"
  config="$tmp/metrics.globalconfig" targets="$tmp/metrics.targets"
  printf 'is_global = true\nglobal_level = 100\ndotnet_diagnostic.CA1502.severity = warning\ndotnet_diagnostic.CA1506.severity = warning\n' \
    > "$config"
  printf '<Project><ItemGroup><EditorConfigFiles Include="%s" /></ItemGroup></Project>\n' "$(native "$config")" > "$targets"
  : > "$out"
  while IFS= read -r proj; do
    DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 dotnet build "$proj" --artifacts-path "$(native "$tmp/build")" \
      -p:TreatWarningsAsErrors=false "-p:CustomAfterMicrosoftCommonTargets=$(native "$targets")" -nologo \
      -clp:NoSummary >> "$out" 2>&1 || { tail -n 20 "$out" >&2; die "the build of $proj failed"; }
  done < <(git ls-files -- 'src/*.csproj')
}

# metric_rows LOG: the CA1502 and CA1506 warnings for tracked src/ files, as TSV rows, once each.
metric_rows() {
  local -A tracked=()
  local path rule value line symbol
  while IFS= read -r path; do tracked[$path]=1; done < <(git ls-files -- 'src/*.cs')
  sed -nE "s/^[[:space:]]*(.+)\(([0-9]+),[0-9]+\): warning (CA1502|CA1506): '([^']*)' (has a cyclomatic complexity of|is coupled with) '([0-9]+)'.*/\3\t\1\t\6\t\2\t\4/p" \
    "$1" | while IFS=$'\t' read -r rule path value line symbol; do
    path="${path//\\//}"
    path="src/${path##*/src/}"
    [ -n "${tracked[$path]:-}" ] || continue
    [ "$rule" = CA1502 ] && rule=complexity || rule=coupling
    printf '%s\t%s\t%s\t%s\t%s\n' "$rule" "$path" "$value" "$line" "$symbol"
  done | sort -u
}

# source_rows: each tracked src/ file over max_lines, and each declaration with more than max_params parameters. The
# count is a heuristic: a line shaped like a declaration (see the awk below) opens a parameter list, read across lines
# up to its ")", skipping strings and counting commas outside nested brackets.
source_rows() {
  local files=()
  mapfile -t files < <(git ls-files -- 'src/*.cs')
  [ "${#files[@]}" -gt 0 ] || return 0
  awk -v max_lines="$max_lines" -v max_params="$max_params" -v sq="'" '
    # scan S: read S into the open parameter list; 1 when its ")" closes it. A verbatim string (@"...") ends at a lone
    # quote, "" being its escape; a default value (after "=") treats "<" and ">" as operators, not type brackets.
    function scan(s,   i, ch) {
      for (i = 1; i <= length(s); i++) {
        ch = substr(s, i, 1)
        if (quote != "") {
          if (verbatim) {
            if (ch == "\"") { if (substr(s, i + 1, 1) == "\"") i++; else { quote = ""; verbatim = 0 } }
          } else if (esc) esc = 0; else if (ch == "\\") esc = 1; else if (ch == quote) quote = ""
          continue
        }
        if (ch == "\"" || ch == sq) {
          quote = ch
          verbatim = ch == "\"" && substr(s, i > 2 ? i - 2 : 1, i > 2 ? 2 : i - 1) ~ /@/
          if (depth == 1) seen = 1
          continue
        }
        if (ch ~ /[([{]/ || (ch == "<" && !dflt)) { depth++; if (depth > 1) seen = 1; continue }
        if (ch ~ /[])}]/ || (ch == ">" && !dflt)) { if (--depth == 0) return 1; continue }
        if (depth == 1 && ch == ",") { commas++; dflt = 0 }
        else if (depth == 1 && ch == "=") { dflt = 1; seen = 1 }
        else if (depth == 1 && ch !~ /[ \t]/) seen = 1
      }
      return 0
    }
    function emit() {
      n = seen ? commas + 1 : 0
      if (n > max_params) printf "params\t%s\t%d\t%d\t%s\n", FILENAME, n, start, name
      open = 0
    }
    FNR == 1 { open = 0 }
    { count[FILENAME] = FNR }
    open { if (scan($0)) emit(); else if (FNR - start > 30) open = 0; next }
    # A declaration: attributes, modifiers, a return type (a tuple, or a name that is no statement keyword) unless
    # modifiers stand before a constructor, then a name, maybe dotted (an explicit interface member) or generic, and "(".
    {
      rest = $0
      sub(/^[ \t]+/, "", rest)
      while (match(rest, /^\[[^]]*\][ \t]*/)) rest = substr(rest, RLENGTH + 1)
      mods = 0
      while (match(rest, /^(public|private|protected|internal|static|override|virtual|abstract|sealed|async|extern|unsafe|partial|readonly|file|required|delegate|implicit|explicit|operator)[ \t]+/)) {
        rest = substr(rest, RLENGTH + 1); mods = 1
      }
      if (match(rest, /^\([^()]*\)\??[ \t]+/)) rest = substr(rest, RLENGTH + 1)
      else if (match(rest, /^[A-Za-z_][A-Za-z0-9_.]*(<[^()=;]*>)?(\[[ ,]*\])*\??[ \t]+/)) {
        word = rest
        sub(/[^A-Za-z0-9_].*/, "", word)
        if (word ~ /^(return|await|throw|else|case|yield|using|lock|if|while|foreach|for|switch|catch|when|in|is|not|and|or|goto|var|new|typeof|nameof|sizeof|default|checked|unchecked|fixed|from|select|where|let|join|orderby|group)$/) next
        rest = substr(rest, RLENGTH + 1)
      } else if (!mods) next
      if (!match(rest, /^[A-Za-z_][A-Za-z0-9_.]*[ \t]*(<[^()=;]*>)?[ \t]*\(/)) next
      paren = length($0) - length(rest) + RLENGTH
      name = substr(rest, 1, RLENGTH)
      sub(/[ \t]*(<.*)?\($/, "", name)
      sub(/.*\./, "", name)
      start = FNR; depth = 0; commas = 0; seen = 0; quote = ""; esc = 0; verbatim = 0; dflt = 0; open = 1
      if (scan(substr($0, paren))) emit()
    }
    END { for (f in count) if (count[f] > max_lines) printf "lines\t%s\t%d\t-\t-\n", f, count[f] }
  ' "${files[@]}"
}

# section TITLE KIND ROWS: the TOP largest of one kind, or nothing when there are none.
section() {
  local rows
  rows="$(grep "^$2"$'\t' <<< "$3" | sort -t $'\t' -k3,3nr -k2,2 | head -n "$top")" || return 0
  echo "$1"
  while IFS=$'\t' read -r _ path value line symbol; do
    if [ "$line" = - ]; then echo "  $value $path"; else echo "  $value $path:$line $symbol"; fi
  done <<< "$rows"
}

report() {
  local tsv="" log=""
  while [ $# -gt 0 ]; do
    case "$1" in
      --tsv) [ $# -ge 2 ] || usage; tsv="$2"; shift 2 ;;
      --build-log) [ $# -ge 2 ] || usage; log="$2"; shift 2 ;;
      *) usage ;;
    esac
  done
  if [ -n "$log" ]; then
    [ -f "$log" ] || die "no build log at $log"
  else
    log="$tmp/build.log"
    build_log "$log"
  fi
  local rows
  rows="$({ source_rows && metric_rows "$log"; } | sort -u)" || die "could not read src/"
  if [ -n "$tsv" ]; then
    { [ -z "$rows" ] || printf '%s\n' "$rows"; } > "$tsv" || die "could not write $tsv"
  fi
  echo "Code smells in src/ (scripts/dev/smells.sh, #1052), the worst $top of each:"
  section "Files over $max_lines lines:" lines "$rows"
  section "Members over CA1502's cyclomatic complexity default (25):" complexity "$rows"
  section "Members over CA1506's class coupling defaults (40 a member, 95 a type):" coupling "$rows"
  section "Declarations with more than $max_params parameters (a heuristic count):" params "$rows"
  echo "Duplication: the slow suite's jscpd report (scripts/check.sh slow)."
}

# finding KIND VALUE LINE SYMBOL: one finding as an issue's bullet.
finding() {
  case "$1" in
    lines) echo "- $2 lines (the threshold is $max_lines)" ;;
    complexity) echo "- \`$4\` at line $3: cyclomatic complexity $2 (over CA1502's default, 25)" ;;
    coupling) echo "- \`$4\` at line $3: class coupling $2 (over CA1506's default)" ;;
    params) echo "- \`$4\` at line $3: $2 parameters (more than $max_params)" ;;
  esac
}

file_issues() {
  local tsv="${1:-}" repo="${GITHUB_REPOSITORY:-}"
  [ -n "$tsv" ] && [ $# -eq 1 ] || usage
  [ -n "$repo" ] || die "file needs GITHUB_REPOSITORY (owner/name)"
  [ -f "$tsv" ] || die "no findings at $tsv"
  local -A open=() closed=() bodies=() split=() offending=() lines_of=() cx_of=()
  local kind path value line symbol number state author
  # The findings, as data: only well-formed rows, and symbols reduced to identifier characters.
  while IFS=$'\t' read -r kind path value line symbol; do
    [[ "$kind" =~ ^(lines|complexity|coupling|params)$ && "$path" =~ ^src/[A-Za-z0-9_./-]+\.cs$ && "$path" != *..* &&
      "$value" =~ ^[0-9]+$ && "$line" =~ ^([0-9]+|-)$ ]] || continue
    symbol="${symbol//[^A-Za-z0-9_.]/}"
    bodies[$path]+="$(finding "$kind" "$value" "$line" "$symbol")"$'\n'
    case "$kind" in
      lines) split[$path]=1 offending[$path]=1 lines_of[$path]=$(( 10#$value > ${lines_of[$path]:-0} ? 10#$value : ${lines_of[$path]:-0} )) ;;
      complexity) offending[$path]=1 cx_of[$path]=$(( 10#$value > ${cx_of[$path]:-0} ? 10#$value : ${cx_of[$path]:-0} )) ;;
    esac
  done < "$tsv"

  local listing
  listing="$(gh issue list --repo "$repo" --state all --limit 5000 --json number,state,author,body --jq \
    '.[] | select(.body | contains("<!-- smell-report: ")) |
      [.number, .state, .author.login, (.body | capture("<!-- smell-report: (?<p>[^ ]+) -->").p)] | @tsv')" ||
    { echo "smells: could not list the issues in $repo" >&2; return 1; }
  while IFS=$'\t' read -r number state author path; do
    [[ "$number" =~ ^[0-9]+$ ]] && is_bot "$author" || continue
    case "$state" in
      OPEN) [ -n "${open[$path]:-}" ] || open[$path]="$number" ;;
      *) [ -n "${closed[$path]:-}" ] || closed[$path]="$number" ;;
    esac
  done <<< "$listing"

  # At most max_new new issues a run, the worst first: the longest file, then the most complex member. Updates to
  # existing issues aren't counted.
  local code=0 sha last marks mark filed=0 max_new=5
  while IFS= read -r path; do
    [ -n "$path" ] || continue
    sha="$(printf '%s' "${bodies[$path]}" | sha256sum)" sha="${sha%% *}"
    if [ -n "${open[$path]:-}" ]; then
      number="${open[$path]}"
      # The body's sha (the issue's author was checked above), then each comment's author and sha; a comment counts
      # only from the bot, so a marker someone else writes can't hold back an update. The body's line is labelled "-",
      # which no GitHub login can be (logins can't start with a hyphen).
      marks="$(gh issue view "$number" --repo "$repo" --json body,comments --jq \
        '"-\t" +((.body | capture("<!-- smell-sha: (?<h>[0-9a-f]{64}) -->").h) // ""),
          (.comments[] | select(.body | test("<!-- smell-sha: [0-9a-f]{64} -->"))
            | .author.login + "\t" + (.body | capture("<!-- smell-sha: (?<h>[0-9a-f]{64}) -->").h))')" ||
        { echo "smells: could not read #$number" >&2; code=1; continue; }
      last=""
      while IFS=$'\t' read -r author mark; do
        [ "$author" = - ] || is_bot "$author" || continue
        [[ "$mark" =~ ^[0-9a-f]{64}$ ]] && last="$mark"
      done <<< "$marks"
      if [ "$last" = "$sha" ]; then
        echo "$path: #$number unchanged"
        continue
      fi
      printf '<!-- smell-sha: %s -->\nThis week'"'"'s smell report for `%s`:\n\n%s' "$sha" "$path" "${bodies[$path]}" \
        > "$tmp/comment.md"
      gh issue comment "$number" --repo "$repo" --body-file "$tmp/comment.md" > /dev/null &&
        echo "$path: commented on #$number" || { echo "smells: could not comment on #$number" >&2; code=1; }
    elif [ -n "${closed[$path]:-}" ]; then
      echo "$path: #${closed[$path]} is closed; not reopened or filed again (reopen it by hand to track it)"
    elif [ "$filed" -ge "$max_new" ]; then
      echo "$path: over the cap of $max_new new issues a run; filed next week if still over"
    else
      filed=$((filed + 1))
      local verb=simplify
      [ -z "${split[$path]:-}" ] || verb=split
      {
        printf '<!-- smell-report: %s -->\n<!-- smell-sha: %s -->\n' "$path" "$sha"
        printf '> *Filed by the weekly smell report (`scripts/dev/smells.sh`, #1052). It comments here when the figures '
        printf 'change, and never edits or closes this issue. Keep the hidden markers at the top of this body when '
        printf 'editing it: without them the report files a new issue.*\n\n'
        printf '`%s` is over the smell thresholds:\n\n%s\n' "$path" "${bodies[$path]}"
        printf 'Reshape it in a refactor-only change, with the tests green before and after '
        printf '([judgement rule 6](https://github.com/%s/blob/main/docs/coding-standards.md#judgement-rules)).\n\n' "$repo"
        printf 'Labelled `refactor-when-touched`: whichever lane next changes this file does the refactor first, as '
        printf 'its own commit (preparatory refactoring); it is not queued for an agent on its own.\n'
      } > "$tmp/issue.md"
      gh issue create --repo "$repo" --title "refactor: $verb $path" --body-file "$tmp/issue.md" \
        --label refactor-when-touched > /dev/null && echo "$path: filed" ||
        { echo "smells: could not file an issue for $path" >&2; code=1; }
    fi
  done < <(for path in "${!offending[@]}"; do
    printf '%s\t%s\t%s\n' "${lines_of[$path]:-0}" "${cx_of[$path]:-0}" "$path"
  done | sort -t$'\t' -k1,1nr -k2,2nr -k3,3 | cut -f3)
  return "$code"
}

is_bot() { local login; for login in "${bot_logins[@]}"; do [ "$1" != "$login" ] || return 0; done; return 1; }

root="$(git rev-parse --show-toplevel)" || die "not in a git repository"
cd "$root" || die "could not enter $root"
command="${1:-report}"
[ $# -eq 0 ] || shift
case "$command" in
  report | --tsv | --build-log)
    [ "$command" = report ] || set -- "$command" "$@"
    report "$@" ;;
  file) file_issues "$@" ;;
  *) usage ;;
esac

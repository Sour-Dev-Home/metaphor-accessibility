# shellcheck shell=bash
# The MSBuild cap for local check runs (#2316). Uncapped, a solution build on a 16-core desktop started 16 MSBuild nodes
# of about 130 MB each, plus the compiler server, and node reuse kept them after the build; two check slots and other
# work on the same PC then ran short of memory. Sourced by check.sh and by each script of the check that runs dotnet.
#
#   dotnet_capped build|test|restore ARGS...   dotnet with -maxCpuCount:N -nodeReuse:false after ARGS (before a
#                                              `--`, which ends dotnet's own options), N from METAPHOR_BUILD_NODES
#                                              (default 4). In CI (GITHUB_ACTIONS=true) it adds nothing.
#   bash scripts/check/dotnet-cap.sh build|test|restore ARGS...   the same, as a command: timed_step (run.sh) execs its
#                                              command, which a function can't be.
#   dotnet_cap_check                           exit status 0 when METAPHOR_BUILD_NODES is unset or a whole number
#                                              from 1 to 9999; otherwise says so on stderr and returns 2.
#
# tests/bash/test-dotnet-cap.sh fails when a script of the check runs dotnet build, test or restore without it.

dotnet_cap_check() {
  local nodes="${METAPHOR_BUILD_NODES-4}"
  [[ "$nodes" =~ ^[1-9][0-9]{0,3}$ ]] && return 0
  echo "METAPHOR_BUILD_NODES must be a whole number from 1 to 9999, the MSBuild nodes a check's build may use; it is" \
    "'$nodes'. Unset it for the default, 4." >&2
  return 2
}

dotnet_capped() {
  local sub="$1"
  shift
  case "$sub" in
    build | test | restore) ;;
    *) echo "dotnet_capped: only build, test or restore, not '$sub'" >&2; return 2 ;;
  esac
  if [ "${GITHUB_ACTIONS:-}" = true ]; then
    dotnet "$sub" "$@"
    return
  fi
  dotnet_cap_check || return 2
  local cap=(-maxCpuCount:"${METAPHOR_BUILD_NODES-4}" -nodeReuse:false) args=() arg placed=""
  for arg in "$@"; do
    if [ -z "$placed" ] && [ "$arg" = -- ]; then args+=("${cap[@]}"); placed=1; fi
    args+=("$arg")
  done
  [ -n "$placed" ] || args+=("${cap[@]}")
  dotnet "$sub" "${args[@]}"
}

if [ "${BASH_SOURCE[0]}" = "$0" ]; then
  dotnet_capped "$@"
  exit
fi

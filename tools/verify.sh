#!/usr/bin/env bash
# One verification chain for a unit of work, printing only summary lines. Run from anywhere; nothing here changes directory.
#
#   tools/verify.sh [--lower] [--games N] [--copies N] [--no-tests]
#
# Builds ConsoleUtility (which builds the engine and the IR), runs the engine tests, re-lowers the corpus and runs the
# lowering tests when --lower is given (grammar or lowering changed; about 5 minutes), then the interpret report and
# N simulated games (default 100), and with --copies N, the lookahead copy check over N corpus games (about 2.5 s a game;
# see LOOKAHEAD.md; the engine tests already check copies over the fixture cards). Outputs go to the working corpus directory below; the summary is what to read.
# CORPUS_OUT names another output directory (one per worktree, so parallel checkouts don't overwrite each other's corpus); it's created if missing.
set -u
# The interpreter's Run is one large method, so in a Debug build effects nested a dozen deep can outgrow a default 1 MB thread
# stack, and the test host crashed now and then with a stack overflow. Threads get 16 MB here (hexadecimal; the duel server runs matches on
# 64 MB threads). Run plain `dotnet test` of the engine the same way: DOTNET_DefaultStackSize=1000000 dotnet test ...
export DOTNET_DefaultStackSize=1000000
repo="$(cd "$(dirname "$0")/.." && pwd)"
out="${CORPUS_OUT:-/c/Users/James/source/forge-study/lower-r15}"
mkdir -p "$out"
dll="$repo/ConsoleUtility/bin/Debug/net10.0/ConsoleUtility.dll"
lower=0; games=100; copies=0; tests=1
while [ $# -gt 0 ]; do
  case "$1" in
    --lower) lower=1 ;;
    --games) games="$2"; shift ;;
    --copies) copies="$2"; shift ;;
    --no-tests) tests=0 ;;
    *) echo "unknown argument $1"; exit 2 ;;
  esac
  shift
done

echo "== build"
build="$(dotnet build "$repo/ConsoleUtility/ConsoleUtility.csproj" 2>&1)"
echo "$build" | grep -E " error |Error\(s\)"
echo "$build" | grep -q " 0 Error(s)" || { echo "BUILD FAILED"; exit 1; }

if [ $tests = 1 ]; then
  echo "== engine tests"
  dotnet test "$repo/MTGEngine.Tests/MTGEngine.Tests.csproj" 2>&1 | grep -E "^\s+Failed |Passed!|Failed!| error |Stack overflow" | head -30
fi

if [ $lower = 1 ]; then
  echo "== lower"
  dotnet "$dll" lower "$out" every > "$out/lower-log.txt" 2>&1
  grep -E "^(Cards|Lines):" "$out/lower-log.txt"
  if [ $tests = 1 ]; then
    echo "== lowering tests"
    dotnet test "$repo/MTGRulesIR.Tests/MTGRulesIR.Tests.csproj" 2>&1 | grep -E "^\s+Failed |Passed!|Failed!| error |Stack overflow" | head -30
  fi
fi

echo "== interpret"
dotnet "$dll" interpret "$out/rules.jsonl" "$out" > "$out/interpret-log.txt" 2>&1
head -2 "$out/interpret-report.txt"

if [ "$games" -gt 0 ]; then
  echo "== simulate $games"
  # A game that hasn't ended after 60 s is an engine loop that emits nothing; the watchdog dumps its last events to $out/dump and stops.
  SIMULATE_TIMEOUT=60 SIMULATE_DUMP="$out/dump" dotnet "$dll" simulate "$out/rules.jsonl" "$games" 29 2>&1 | grep -E "games:|threw|Skipped|not over|^\s+[0-9]" | head -12
fi
if [ "$copies" -gt 0 ]; then
  echo "== copycheck $copies"
  dotnet "$dll" copycheck "$out/rules.jsonl" "$copies" 29 2>&1 | grep -E "games,|^seed|^  " | head -12
fi
echo "== done"

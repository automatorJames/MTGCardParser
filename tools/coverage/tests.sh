#!/bin/bash
# tests.sh [ir]: builds, then runs the engine suite (and with "ir" the rules IR suite) in shards side by side; every test runs once.
# Run it from the repository root. The builds go one at a time; only the finished binaries run together.
out=$(mktemp -d)
# The rules IR suite is one run, since every class waits for the same grammar, and an optimized build makes that quicker; only the test
# that builds a grammar of its own (without the card-specific glyphs that say what they mean) runs beside it.
# (A build that fails ends the run: the tests would be those of the build before it.)
build() { dotnet build "$1" -c "$2" > "$out/build.txt" 2>&1; local ok=$?; grep -E " error |Build succeeded" "$out/build.txt" | sort -u; [ $ok = 0 ] || { echo "BUILD FAILED, no tests run: $1"; wait; exit 1; }; }
shard() { DOTNET_gcServer=${5:-0} dotnet test "$2" -c "$3" --no-build --filter "$4" > "$out/$1.log" 2>&1 & }
# The longest run (the grammar takes two minutes to build) starts first, before the engine's build.
[ "$1" = ir ] && build MTGRulesIR.Tests Release && shard rules-ir MTGRulesIR.Tests Release "FullyQualifiedName!~caught_up" 1 && shard rules-ir-caught-up MTGRulesIR.Tests Release "FullyQualifiedName~caught_up" 1
build MTGEngine.Tests Debug
shard engine-rounds MTGEngine.Tests Debug "FullyQualifiedName~EngineRound"
shard engine-units MTGEngine.Tests Debug "FullyQualifiedName!~EngineRound&FullyQualifiedName~CoverageUnit"
shard engine-rest MTGEngine.Tests Debug "FullyQualifiedName!~EngineRound&FullyQualifiedName!~CoverageUnit"
wait
for log in "$out"/*.log; do echo "$(basename "$log" .log): $(grep -E "Passed!|Failed!" "$log" | cut -c1-120)"; grep -E "^  Failed |Error Message" -A2 "$log" | cut -c1-260; done
cat "$out"/*.log | grep -oE "Total: +[0-9]+" | awk '{n+=$2} END {print n " tests run"}'

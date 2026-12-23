#!/bin/bash
# Every line in MTGRulesIR/Overrides becomes a card's own class (ICardSpecific) in MTGGlyphs. Run from the repository root, with MTGGlyphs
# committed, and RULES naming a lowering made with those overrides. See README.md.
export WORK=${WORK:-C:/tmp/overrides}; mkdir -p "$WORK"; D=tools/overrides-to-classes; C=ConsoleUtility/bin/Release/net10.0
P="/c/Users/James/AppData/Local/Programs/Python/Python312/python.exe -X utf8"
[ -z "$(git status --short MTGGlyphs)" ] || { echo "commit or undo what's changed in MTGGlyphs first"; exit 1; }
build() { dotnet build ConsoleUtility -c Release --nologo -v q 2>&1 | grep " error " | sort -u | cut -c1-240; [ "${PIPESTATUS[0]}" = 0 ]; }
build && $P $D/lines.py && dotnet $C/ConsoleUtility.dll lowerlines "$WORK/in-l.tsv" "$WORK/out-l.jsonl" > /dev/null && $P $D/cut.py "$WORK/out-l.jsonl" "$WORK/cut-l.json" \
  && $P $D/convert.py "$WORK/cut-l.json" && build && dotnet $C/ConsoleUtility.dll lowerlines "$WORK/in-l.tsv" "$WORK/out-c.jsonl" > /dev/null && $P $D/same.py "$WORK/out-c.jsonl"
echo "read $WORK/notsame.json; then: python $D/unmove.py --do"

#!/bin/bash
# stay.sh: starts lowerstay (ConsoleUtility/LowerStay.cs) from its own copy of the current Release build, which reads the corpus and the
# overridden lines once (about two and a half minutes) and stays; tools/coverage/settle.py then lowers them again in seconds after each
# build of the rules. Run it in the background from the repository root. After a change to the grammar or the parser, run it again.
S=/c/tmp/cov/stay; L=/c/tmp/ag/heavy.lock; mkdir -p $S /c/tmp/ag
[ -f $S/ready.txt ] && { touch $S/stop.txt; for i in $(seq 20); do [ -f $S/ready.txt ] || break; sleep 1; done; }
# One heavy run at a time; the lock is given back once the cards are read.
until mkdir $L 2>/dev/null; do sleep 3; done
rm -rf /c/tmp/cov/staybin; cp -r ConsoleUtility/bin/Release/net10.0 /c/tmp/cov/staybin
/c/Users/James/AppData/Local/Programs/Python/Python312/python.exe -I -X utf8 tools/coverage/settle.py lines C:/tmp/cov/ovall.tsv
rm -f $S/ready.txt $S/failed.txt; s=$(date +%s)
dotnet C:/tmp/cov/staybin/ConsoleUtility.dll lowerstay C:/tmp/cov/stay C:/tmp/cov/ovall.tsv & p=$!
while kill -0 $p 2>/dev/null && [ ! -f $S/ready.txt ]; do sleep 1; done
rmdir $L; [ -f $S/ready.txt ] && echo "ready after $(( $(date +%s)-s ))s" || touch $S/failed.txt # what waits for the one stops at the other
wait $p

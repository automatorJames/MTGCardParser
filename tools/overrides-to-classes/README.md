# Overrides to classes

Overrides in JSON are quick to write and fine for a burst of work, but their home is the card's own glyph class: the class holds the
words (`Nibs`) and what they mean (`Means`, an `Ir.IrNode`). These scripts move them, and moved the last 2,189 on 2026-12-23.

1. `bash tools/overrides-to-classes/run.sh` reads each overridden line by grammar alone and decides what a class has to hold: only the
   clause the grammar doesn't read (`[Fallback]`), or the whole line (`[WholeLine]`). It writes the classes, builds, and reads every
   line again. `notsame.json` lists the lines that came out otherwise.
2. A clause that came out otherwise can be held as a whole line instead: put `["card", "line"]`, in lower case, into `$WORK/whole.json`,
   undo MTGGlyphs and run it again.
3. `python tools/overrides-to-classes/unmove.py --do` takes the lines that read the same out of the JSON files.
4. Lower the whole corpus, delete `bin/**/Overrides` first (old copies stay there), and compare with the lowering before.

What to look for in step 4: a card with cleave is read without its square brackets, so its class mustn't have them. And a class is found by its words,
not its card: a line that means nothing on one card (a mode folded into the line above) must not take the same words on another.

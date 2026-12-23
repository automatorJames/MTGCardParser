# The order glyphs are tried in

Status: done (2026-12-23). The glyph source alone decides the order. There are no numbers, no pattern lengths and no order file.

## How it works
The tokenizer takes the first glyph that fits. Who goes first is said by the glyphs, in two ways:

- **Named places**, first to last: `[WholeLine]` (a card's whole line, never part of one nor what fills a slot), ordinary glyphs (no attribute),
  `[Fallback]` (clauses held as literals), `[Dependent]` glyphs, `[LastResort]` (its open slots only take what can stand by itself).
- **`[YieldsTo(typeof(Other), …)]`** within a place: where both fit a text, the other reads it. It can name a glyph, a marker interface, or `Glyph` for
  every other glyph, which is how the 16 general frames (`TriggeredAbility`, `WhereXIs`, `ThenSequence` …) say they come last. Marks that go
  around in a circle, or that name a glyph of another place, are an error at startup.

What neither settles goes by class name. That must never decide a meaning, and a check sees to it.

## The check
`ConsoleUtility ordercheck [every] [out-file]` reads the whole corpus. Wherever two glyphs of one place fit a text and no mark
says which reads it, it reads and lowers the line again with the other one. A pair by which any line comes to mean something else is printed with its
lines, and the exit code is 1. Run it after adding or widening a glyph; give one of the two a `[YieldsTo]`, or make a pattern tighter. The line overrides are left
out, so it sees what the grammar itself makes of their lines. It takes two to three minutes on a busy machine, a third of it reading the corpus; `DOTNET_gcServer=1` helps.

## Why not a score
The first idea was to take the glyph that accounts for the most of a text itself, by weights for literal words, typed slots and open slots. A dry run
over the corpus (2026-12-23) spoke against it:

- Of 53 differences judged by hand with today's marks kept, 8 were better, 25 worse and 20 the same. With only the fallbacks kept apart, of 46: 0 better, 32 worse, 14 the same.
- Reading took 1.3 to 4 times as long, as every glyph that fits has to be tried.
- Few glyphs conflict: the order of 348 pairs changed the meaning of any line, and 108 marks settle them all.

Length was no better a guide: 42 of the 486 pattern lengths didn't fit an int and had wrapped around, 31 of them to below nothing, and putting that right changed 3 lines.

## Still open: X in one step or in all
"A, then B, where X is …" is read as A, then (B, where X is …), which is right where only B has an X. `ThenSequence` goes before `WhereXIs` for that, and
the other order is no better: it is wrong where the later step changes what X counts. Read wrongly today are the lines with an X in an earlier step as well:
Altar of the Wretched, The Gitrog, Ravenous Ride, Venom, Lethal Protector, and in a list of three Together as One. That is for the lowering to put right, not for the order.

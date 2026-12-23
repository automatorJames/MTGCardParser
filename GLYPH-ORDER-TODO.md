# To do: choose the most specific glyph by score

Status: an idea, not started (written 2026-12-23). Not to be begun without the user's word.

## Today
The tokenizer takes the first glyph that fits. `[TokenizationOrder]` sets who goes first: 0 and up, then the unmarked ones by longest regex, then -1, -2 and so on, then the dependent glyphs, then the last resorts (-100 and below, whose open slots only take what can stand by itself).

Two weaknesses: a number says when a glyph is tried but not why, and regex length only roughly means "more specific", so widening one glyph can change how unrelated lines read.

## Idea
Among the glyphs that fit the same text, keep the one that accounts for the most of it itself.

- **Score:** weights to be worked out. Literal words count most, typed slots less, open slots (`DynamicGlyph`) nothing; what fills a slot may count in part.
- **Overrides that name their reason**, for where the score is wrong: `[YieldsTo(typeof(Other))]` ("if both fit, that one wins"; a cycle is an error at startup).
- **Last resort:** the score is a heuristic, so very general glyphs still need a mark such as `[Fallback]` in place of -100.
- **Near-ties** without a mark are reported, not settled silently.

## First step (changes nothing)
A dry run over the corpus: score every glyph that fits, and count how often the best score is not today's winner. Sort the differences by shape and judge a sample. That tells whether this is a clean-up or a project, and gives examples to tune the weights on.

## To watch
- **Speed:** the first fit stops early; comparing doesn't. Measure it, and keep the start-character filter and the memo of resolved slots.
- **Changed readings:** diff every line's reading against the baseline and judge each change, as after any grammar change.
- **Goal it serves:** the glyph source itself decides the order, and the frozen glyph-order file goes away (`NEXT-STEPS.md`).

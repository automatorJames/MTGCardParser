import { hex, Pixels, type RGB } from './pixels.ts'

// What hangs over the name of someone with a temper: a drop of vinegar for a sore loser, and an open eye for those who look closely. The word always stands beside the picture, which says nothing by itself.

function drawn(rows: string[], inks: Record<string, RGB>): Pixels {
  const p = new Pixels(rows[0].length + 2, rows.length + 2)
  rows.forEach((r, y) => [...r].forEach((c, x) => { if (inks[c]) p.set(x + 1, y + 1, inks[c]) }))
  return p.outline(0.2)
}
const VINEGAR = { a: hex('#d99a2b'), b: hex('#f2c95a'), c: hex('#a8641c'), w: hex('#fff6d8') }, EYE = { w: hex('#f7f1e0'), g: hex('#c9c3bb'), i: hex('#4f9a8a'), j: hex('#8fd8c4'), k: hex('#17131f') }

export const DROP = drawn(['...a...', '...a...', '..bac..', '..baa..', '.bbaac.', '.bwaac.', 'bbwaaac', 'bwbaaac', 'bbbaaac', '.baaac.', '..acc..'], VINEGAR)
export const SHARP_EYE = drawn(['...wwwww...', '.wwjiiiwww.', 'wwjikkiiwww', 'wwiikwkiwwg', '.wwiikiiwg.', '...ggggg...'], EYE)
/** What each is told to be. */
export const TEMPERS = {
  salty: { icon: DROP, word: 'Sore loser', say: (foe: string) => `${foe} may damage one of your cards after the duel, mostly after losing it. A card in a sleeve is safe.` },
  sharp: { icon: SHARP_EYE, word: 'Sharp-eyed', say: (foe: string) => `${foe} looks closely at every card you play. If you play a fake, you may be caught, and lose the duel and some coins. If your cards are real, there is nothing to fear.` },
}
export type TemperName = keyof typeof TEMPERS

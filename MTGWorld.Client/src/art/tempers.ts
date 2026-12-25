import { hex, Pixels, type RGB } from './pixels.ts'

// What hangs over the name of someone with a temper: a drop of vinegar for the salty, and an open eye for those who look closely.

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
  salty: { icon: DROP, word: 'Salty', say: 'Has been known to take it out on a card. A sleeve would take it instead.' },
  sharp: { icon: SHARP_EYE, word: 'Sharp-eyed', say: 'Looks at every card, and then looks at it again.' },
}
export type TemperName = keyof typeof TEMPERS

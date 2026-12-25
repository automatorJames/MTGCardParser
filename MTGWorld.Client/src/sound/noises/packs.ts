import type { Noises } from './index.ts'

// Packs and drafting. force is how far along the tear is, how good the card, or how many.

export const PACKS: Noises = {
  /** One tooth of the foil after another, higher as it goes. */
  packTear: (s, h) => { s.hiss({ from: 2600 + h.force * 2600, to: 3600 + h.force * 3000, q: 2.2, long: 0.05, vol: 0.16 }); s.hiss({ from: 900, q: 1, long: 0.03, vol: 0.07 }) },
  /** The last of it goes, and there is a breath of new cards. */
  packOpen: s => { s.hiss({ from: 5200, to: 1500, q: 1.1, long: 0.22, vol: 0.2 }); s.hiss({ from: 700, to: 300, q: 0.8, long: 0.3, vol: 0.09, at: 0.05 }); [523, 784].forEach((f, i) => s.bell(f, 0.5, 0.05, 0.08 + i * 0.07)) },
  cardTurn: (s, h) => { s.hiss({ from: 1700, to: 3200, q: 1.3, long: 0.06, vol: 0.13 }); s.tone({ type: 'triangle', from: 230 + h.force * 60, to: 150, long: 0.05, vol: 0.06, at: 0.03 }) },
  cardSlide: s => s.hiss({ from: 2300, to: 1100, q: 0.9, long: 0.11, vol: 0.09 }),
  /** Several at once: a pack passed on, a pool gathered up. */
  cardsPass: s => { for (let i = 0; i < 4; i++) s.hiss({ from: 1500 + i * 260, q: 1.4, long: 0.05, vol: 0.06, at: i * 0.035 }) },
  /** An uncommon or a rare turns up: the better, the more there is of it. */
  cardFine: (s, h) => { const notes = h.force > 2 ? [523, 659, 784, 1047, 1319, 1568] : h.force > 1 ? [523, 659, 784, 1047] : [659, 988]; notes.forEach((f, i) => s.bell(f, h.force > 1 ? 1.1 : 0.5, h.force > 1 ? 0.09 : 0.05, i * 0.075)); if (h.force > 1) s.hiss({ from: 5000, to: 9000, q: 0.7, long: 0.8, vol: 0.03, at: 0.1 }) },
  prize: s => { [[392, 0], [523, 0.14], [659, 0.28], [784, 0.42], [659, 0.6], [784, 0.72], [1047, 0.86]].forEach(([f, at]) => { s.tone({ type: 'triangle', from: f, long: 0.3, vol: 0.12, at }); s.bell(f * 2, 0.6, 0.04, at) }) },
}

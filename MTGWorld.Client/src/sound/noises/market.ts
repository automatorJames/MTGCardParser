import type { Noises } from './index.ts'

// The night market: lamps coming on one after another, a bowl of soup, something changing hands, and the lamps going out.

const C = 523.25, note = (n: number) => C * 2 ** (n / 12)

export const MARKET: Noises = {
  // The sundial's hand coming back, all at once.
  dialback: s => { for (let i = 0; i < 12; i++) s.tone({ type: 'triangle', from: i % 2 ? 1200 : 900, long: 0.025, vol: 0.09, at: i * 0.035 }); s.tone({ type: 'triangle', from: 240, to: 1300, long: 0.4, vol: 0.16, at: 0.42 }) },
  lanterns: s => { [0, 4, 7, 11, 14].forEach((n, i) => { s.hiss({ from: 900, to: 2600, q: 1.2, long: 0.12, vol: 0.05, attack: 0.02, at: i * 0.16 }); s.bell(note(n), 0.7, 0.08, 0.05 + i * 0.16) }) },
  lampsout: s => { [14, 11, 7, 4, 0].forEach((n, i) => s.bell(note(n - 12), 0.4, 0.07, i * 0.2)) },
  // Blown upon, sipped, and one bubble.
  slurp: s => { s.hiss({ from: 700, to: 500, q: 0.8, long: 0.3, vol: 0.05, attack: 0.08 }); s.hiss({ from: 900, to: 2600, q: 5, long: 0.32, vol: 0.12, attack: 0.05, at: 0.38 }); s.tone({ from: 220, to: 420, long: 0.09, vol: 0.12, at: 0.78 }) },
  dealt: s => { s.tone({ from: 200, to: 120, long: 0.07, vol: 0.16 }); s.bell(note(16), 0.2, 0.08, 0.06); s.bell(note(21), 0.3, 0.07, 0.13) },
}

import type { Noises } from './index.ts'

// The night's noises: each robber's blow is told beforehand, by a sound that rises and then a small clear ting just before it lands.

const C = 523.25, note = (n: number) => C * 2 ** (n / 12)

export const NIGHT: Noises = {
  windup: s => { s.tone({ type: 'triangle', from: 130, to: 330, long: 0.55, vol: 0.13, attack: 0.08, waver: [13, 0.03] }) },
  glint: s => { s.bell(note(24), 0.35, 0.15); s.bell(note(31), 0.25, 0.08, 0.03) },
  strike: s => { s.hiss({ from: 500, to: 1900, q: 0.9, long: 0.2, vol: 0.2, attack: 0.03 }); s.tone({ from: 240, to: 90, long: 0.16, vol: 0.14, at: 0.05 }) },
  // A squeaky toy, sat upon.
  ouch: s => { s.tone({ from: 190, to: 70, long: 0.14, vol: 0.3 }); s.tone({ type: 'triangle', from: 880, to: 1500, long: 0.08, vol: 0.13, at: 0.03 }); s.tone({ type: 'triangle', from: 1400, to: 640, long: 0.2, vol: 0.13, at: 0.11 }) },
  snatch: s => { [19, 16, 12, 7].forEach((n, i) => s.bell(note(n), 0.18, 0.07, 0.08 + i * 0.05)) },
  back: s => { [0, 4, 7, 12, 16].forEach((n, i) => s.bell(note(n + 7), 0.3, 0.09, i * 0.055)) },
  nabbed: s => { s.tone({ from: 520, to: 190, long: 0.16, vol: 0.24 }) },
  // Down a little slide.
  dizzy: s => { s.tone({ from: 760, to: 300, long: 0.5, vol: 0.11, attack: 0.02, waver: [9, 0.06] }) },
  flung: s => { s.tone({ type: 'triangle', from: 300, to: 1100, long: 0.28, vol: 0.16 }) },
  beaten: s => { [0, 7, 12, 19].forEach((n, i) => s.tone({ type: 'triangle', from: note(n), long: 0.16, vol: 0.13, at: 0.1 + i * 0.08 })) },
  gotaway: s => { [7, 4, 0].forEach((n, i) => s.tone({ type: 'triangle', from: note(n - 12), long: 0.2, vol: 0.12, at: i * 0.16 })) },
  faint: s => { [12, 10, 7, 3, 0].forEach((n, i) => s.tone({ type: 'triangle', from: note(n - 12), to: note(n - 13), long: 0.24, vol: 0.15, at: 0.2 + i * 0.17 })) },
  // What is about in the wild after dark, and not to be seen.
  owl: s => { [[0, 0.16], [0.42, 0.14], [0.6, 0.5]].forEach(([at, long]) => s.tone({ from: 370, to: 340, long, vol: 0.09, attack: 0.05, at, waver: [7, 0.012] })) },
  howl: s => { s.tone({ from: 270, to: 520, long: 1, vol: 0.05, attack: 0.5, waver: [5, 0.01] }); s.tone({ from: 515, to: 300, long: 2.2, vol: 0.05, attack: 0.3, at: 0.8, waver: [5.5, 0.018] }) },
  twig: s => { s.hiss({ from: 2600, to: 900, q: 2, long: 0.05, vol: 0.2 }); s.hiss({ from: 1700, to: 500, q: 2, long: 0.09, vol: 0.13, at: 0.07 }); s.hiss({ from: 900, q: 0.7, long: 0.5, vol: 0.03, attack: 0.2, at: 0.5 }) },
  gust: s => { s.hiss({ from: 220, to: 900, q: 1.8, long: 2.6, vol: 0.1, attack: 1.1 }); s.hiss({ from: 700, to: 260, q: 2.2, long: 2.2, vol: 0.06, attack: 0.8, at: 1.3 }) },
  whisper: s => { [0, 0.17, 0.3, 0.62, 0.74].forEach((at, i) => s.hiss({ from: 2300 + (i * 733) % 1500, to: 3100, q: 3, long: 0.13, vol: 0.06, attack: 0.05, at })) },
  // A bolt that is shot, and a knock that nobody answers.
  barred: s => { s.tone({ from: 120, to: 60, long: 0.2, vol: 0.25 }); s.hiss({ from: 1200, to: 500, q: 3, long: 0.18, vol: 0.16, at: 0.12 }); s.tone({ from: 160, to: 80, long: 0.14, vol: 0.25, at: 0.3 }) },
  starfall: s => { for (let i = 0; i < 9; i++) s.bell(note(36 - i * 2), 0.3, 0.05, i * 0.12) },
  starland: s => { s.tone({ from: 150, to: 60, long: 0.16, vol: 0.22 }); [24, 28, 31].forEach((n, i) => s.bell(note(n), 0.6, 0.08, 0.05 + i * 0.04)) },
  'found-star': s => { [12, 16, 19, 24, 28].forEach((n, i) => s.bell(note(n), 0.5, 0.1, i * 0.06)) },
  'found-odd': s => { s.bell(note(12), 0.25, 0.1); s.bell(note(9), 0.3, 0.09, 0.09) },
  'found-flower': s => { s.bell(note(16), 0.3, 0.09); s.bell(note(19), 0.4, 0.08, 0.07) },
  'found-heart': s => { [7, 11, 14].forEach((n, i) => s.tone({ from: note(n), long: 0.16, vol: 0.13, attack: 0.015, at: i * 0.07 })) },
}

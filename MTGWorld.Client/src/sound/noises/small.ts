import type { Noises } from './index.ts'

/** What the small things sound like: hats going on and off, and one that has been won. */
export const SMALL: Noises = {
  hat: s => { s.hiss({ from: 900, to: 400, type: 'bandpass', long: 0.09, vol: 0.16 }); s.tone({ type: 'sine', from: 300, to: 190, long: 0.08, vol: 0.2, at: 0.05 }) },
  unhat: s => s.tone({ type: 'sine', from: 190, to: 420, long: 0.09, vol: 0.16 }),
  pet: s => { s.tone({ type: 'sine', from: 520, to: 880, long: 0.12, vol: 0.13 }); s.tone({ type: 'sine', from: 700, to: 1180, long: 0.14, vol: 0.12, at: 0.13 }) },
  dig: s => s.hiss({ from: 700, to: 260, type: 'bandpass', long: 0.08, vol: 0.12 }),
  paper: s => { s.hiss({ from: 2600, to: 1500, type: 'bandpass', long: 0.14, vol: 0.14 }); s.hiss({ from: 1800, to: 3000, type: 'bandpass', long: 0.1, vol: 0.12, at: 0.13 }) },
  cast: s => { s.hiss({ from: 500, to: 2600, type: 'bandpass', long: 0.22, vol: 0.14 }); s.tone({ type: 'sine', from: 900, to: 1500, long: 0.3, vol: 0.03, at: 0.12 }) },
  plop: s => { s.tone({ type: 'sine', from: 260, to: 620, long: 0.09, vol: 0.2 }); s.hiss({ from: 1200, to: 600, type: 'bandpass', long: 0.12, vol: 0.08 }) },
  nibble: s => s.tone({ type: 'sine', from: 420, to: 560, long: 0.05, vol: 0.12 }),
  bite: s => { s.tone({ type: 'sine', from: 520, to: 130, long: 0.2, vol: 0.28 }); s.hiss({ from: 1500, to: 500, type: 'bandpass', long: 0.22, vol: 0.16 }) },
  haul: s => { s.hiss({ from: 600, to: 2400, type: 'bandpass', long: 0.35, vol: 0.22 }); s.tone({ type: 'triangle', from: 180, to: 540, long: 0.3, vol: 0.12 }) },
  caught: s => [392, 494, 587, 784].forEach((f, i) => s.tone({ type: 'triangle', from: f, long: 0.14, vol: 0.14, at: i * 0.07 })),
  junk: s => { s.tone({ type: 'triangle', from: 330, to: 320, long: 0.16, vol: 0.14 }); s.tone({ type: 'triangle', from: 247, to: 220, long: 0.34, vol: 0.14, at: 0.17 }) },
  coindrop: s => { s.tone({ type: 'triangle', from: 1900, to: 1700, long: 0.08, vol: 0.09 }); s.tone({ type: 'triangle', from: 1500, to: 1350, long: 0.08, vol: 0.05, at: 0.35 }); s.tone({ type: 'sine', from: 240, to: 560, long: 0.12, vol: 0.2, at: 1 }) },
  welled: s => [147, 185, 220, 294].forEach((f, i) => { s.tone({ type: 'sine', from: f, to: f * 1.01, long: 1.1, vol: 0.09, attack: 0.15, at: i * 0.12 }) }),
  dive: s => { s.hiss({ from: 400, to: 2200, type: 'bandpass', long: 0.7, vol: 0.14 }); s.tone({ type: 'sine', from: 260, to: 780, long: 0.75, vol: 0.12 }) },
  splosh: s => { s.tone({ type: 'sine', from: 520, to: 90, long: 0.3, vol: 0.28 }); s.hiss({ from: 1800, to: 300, type: 'bandpass', long: 0.45, vol: 0.2 }) },
  balloon: s => { s.hiss({ from: 260, to: 520, type: 'lowpass', long: 1.1, vol: 0.2 }); s.tone({ pulse: 0.3, from: 170, to: 260, long: 0.35, vol: 0.06 }) },
  snatched: (s, h) => { const f = 392 * 2 ** (((h.force ?? 1) * 2 - 2) / 12); s.hiss({ from: 2400, to: 3800, type: 'bandpass', long: 0.07, vol: 0.14 }); s.tone({ type: 'triangle', from: f, long: 0.22, vol: 0.13 }) },
  untap: s => { [262, 330, 392, 523, 659].forEach((f, i) => s.tone({ type: 'triangle', from: f, to: f * 1.01, long: 0.5, vol: 0.12, at: i * 0.09 })); s.hiss({ from: 300, to: 3000, type: 'bandpass', long: 0.7, vol: 0.12 }) },
  orbdown: s => { s.tone({ type: 'sine', from: 170, to: 48, long: 0.32, vol: 0.4 }); s.hiss({ from: 900, to: 240, type: 'bandpass', long: 0.22, vol: 0.2 }); for (let i = 0; i < 4; i++) s.tone({ type: 'triangle', from: 900 - i * 140, long: 0.05, vol: 0.07, at: 0.08 + i * 0.05 }) },
  destroyed: s => { s.tone({ type: 'triangle', from: 700, to: 150, long: 0.5, vol: 0.18 }); s.hiss({ from: 2000, to: 400, type: 'bandpass', long: 0.3, vol: 0.14 }) },
  poof: s => s.hiss({ from: 1400, to: 300, type: 'bandpass', long: 0.18, vol: 0.16 }),
  newhat: s => [523, 659, 784, 1047].forEach((f, i) => s.tone({ type: 'triangle', from: f, long: 0.16, vol: 0.14, at: i * 0.075 })),
  crow: s => { for (const [f, to, at, long] of [[620, 760, 0, 0.12], [640, 820, 0.16, 0.12], [780, 1050, 0.32, 0.22], [1040, 560, 0.54, 0.5]] as const) s.tone({ pulse: 0.3, from: f, to, long, vol: 0.09, at }) },
}

import type { Noises } from './index.ts'

/** What the small things sound like: hats going on and off, and one that has been won. */
export const SMALL: Noises = {
  hat: s => { s.hiss({ from: 900, to: 400, type: 'bandpass', long: 0.09, vol: 0.16 }); s.tone({ type: 'sine', from: 300, to: 190, long: 0.08, vol: 0.2, at: 0.05 }) },
  unhat: s => s.tone({ type: 'sine', from: 190, to: 420, long: 0.09, vol: 0.16 }),
  pet: s => { s.tone({ type: 'sine', from: 520, to: 880, long: 0.12, vol: 0.13 }); s.tone({ type: 'sine', from: 700, to: 1180, long: 0.14, vol: 0.12, at: 0.13 }) },
  dig: s => s.hiss({ from: 700, to: 260, type: 'bandpass', long: 0.08, vol: 0.12 }),
  paper: s => { s.hiss({ from: 2600, to: 1500, type: 'bandpass', long: 0.14, vol: 0.14 }); s.hiss({ from: 1800, to: 3000, type: 'bandpass', long: 0.1, vol: 0.12, at: 0.13 }) },
  poof: s => s.hiss({ from: 1400, to: 300, type: 'bandpass', long: 0.18, vol: 0.16 }),
  newhat: s => [523, 659, 784, 1047].forEach((f, i) => s.tone({ type: 'triangle', from: f, long: 0.16, vol: 0.14, at: i * 0.075 })),
  crow: s => { for (const [f, to, at, long] of [[620, 760, 0, 0.12], [640, 820, 0.16, 0.12], [780, 1050, 0.32, 0.22], [1040, 560, 0.54, 0.5]] as const) s.tone({ pulse: 0.3, from: f, to, long, vol: 0.09, at }) },
}

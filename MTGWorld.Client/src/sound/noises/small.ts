import type { Noises } from './index.ts'

/** What the small things sound like: hats going on and off, and one that has been won. */
export const SMALL: Noises = {
  hat: s => { s.hiss({ from: 900, to: 400, type: 'bandpass', long: 0.09, vol: 0.16 }); s.tone({ type: 'sine', from: 300, to: 190, long: 0.08, vol: 0.2, at: 0.05 }) },
  unhat: s => s.tone({ type: 'sine', from: 190, to: 420, long: 0.09, vol: 0.16 }),
  newhat: s => [523, 659, 784, 1047].forEach((f, i) => s.tone({ type: 'triangle', from: f, long: 0.16, vol: 0.14, at: i * 0.075 })),
  crow: s => { for (const [f, to, at, long] of [[620, 760, 0, 0.12], [640, 820, 0.16, 0.12], [780, 1050, 0.32, 0.22], [1040, 560, 0.54, 0.5]] as const) s.tone({ pulse: 0.3, from: f, to, long, vol: 0.09, at }) },
}

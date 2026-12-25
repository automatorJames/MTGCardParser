import type { Noises } from './index.ts'

/** What the small one's talents sound like. */
export const TALENTS: Noises = {
  climb: s => { s.hiss({ from: 1900, to: 3200, type: 'bandpass', long: 0.16, vol: 0.09 }); [523, 659, 784].forEach((f, i) => s.tone({ type: 'triangle', from: f, long: 0.08, vol: 0.1, at: i * 0.08 })) },
  bowl: s => { s.tone({ type: 'sine', from: 190, to: 70, long: 0.16, vol: 0.32 }); s.hiss({ from: 2400, to: 700, type: 'bandpass', long: 0.24, vol: 0.2, at: 0.02 }) },
  sniff: s => { for (const at of [0, 0.12, 0.24]) s.hiss({ from: 1100, to: 2300, type: 'bandpass', long: 0.07, vol: 0.16, at }) },
  zap: s => { s.tone({ pulse: 0.25, from: 1700, to: 420, long: 0.13, vol: 0.09 }); s.tone({ type: 'sine', from: 2093, long: 0.35, vol: 0.12, at: 0.05 }) },
  loom: s => { s.tone({ type: 'sawtooth', from: 74, to: 49, long: 0.9, vol: 0.13, attack: 0.05 }); s.hiss({ from: 180, to: 420, type: 'lowpass', long: 0.9, vol: 0.2 }) },
  eep: s => s.tone({ type: 'sine', from: 900, to: 1750, long: 0.09, vol: 0.13 }),
}

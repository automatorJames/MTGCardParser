import type { Synth } from '../synth.ts'
import type { Noises } from './index.ts'

/** A note as the hive has it: many small voices that are very nearly one. */
const many = (s: Synth, f: number, long: number, vol: number, at = 0) => { for (const k of [0.992, 1, 1.009]) s.tone({ type: 'triangle', from: f * k, to: f * k * 1.02, long, vol: vol / 2, at, attack: 0.02 }) }

/** What is heard of the hive (world/dungeons/hive.ts). A bud's note is its make's, and they go together. */
export const HIVE: Noises = {
  lid: s => { s.tone({ type: 'sine', from: 170, to: 90, long: 0.16, vol: 0.34 }); s.tone({ type: 'sine', from: 150, to: 84, long: 0.14, vol: 0.24, at: 0.16 }); many(s, 110, 1.4, 0.13, 0.35) },
  settle: s => { s.tone({ type: 'sine', from: 240, to: 110, long: 0.5, vol: 0.2, attack: 0.02 }); s.hiss({ from: 700, to: 260, type: 'bandpass', long: 0.35, vol: 0.1 }) },
  yawn: s => many(s, 196, 0.16, 0.1),
  ow: s => s.tone({ pulse: 0.3, from: 620, to: 330, long: 0.16, vol: 0.06 }),
  chitter: s => { for (let i = 0; i < 5; i++) s.hiss({ from: 2600 + (i % 2) * 900, type: 'bandpass', long: 0.03, vol: 0.12, at: i * 0.05 }) },
  bud0: s => { many(s, 220, 0.7, 0.18); s.hiss({ from: 500, to: 1500, type: 'bandpass', long: 0.3, vol: 0.12 }) },
  bud1: s => { many(s, 277, 0.7, 0.18); s.hiss({ from: 700, to: 1900, type: 'bandpass', long: 0.3, vol: 0.12 }) },
  bud2: s => { many(s, 330, 0.7, 0.18); s.hiss({ from: 900, to: 2300, type: 'bandpass', long: 0.3, vol: 0.12 }) },
}

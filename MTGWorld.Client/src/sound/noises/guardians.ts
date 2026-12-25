import type { Noises } from './index.ts'

/** A guardian's fall, from the thump to the fanfare, and the crier's bell. */
export const GUARDIANS: Noises = {
  felled: s => {
    s.tone({ from: 150, to: 38, long: 0.7, vol: 0.5 }); s.hiss({ from: 900, to: 200, q: 0.7, long: 0.35, vol: 0.3 })
    // Down the stairs, one after the other.
    for (const [i, f] of [392, 349, 311, 233].entries()) s.tone({ type: 'triangle', from: f, to: f * 0.94, long: 0.26, vol: 0.16, at: 0.25 + i * 0.17 })
  },
  rumble: s => { s.hiss({ from: 90, to: 130, q: 1.2, long: 1.2, vol: 0.7, attack: 0.4 }); for (let i = 0; i < 6; i++) s.tone({ from: 58 + (i % 2) * 7, to: 44, long: 0.2, vol: 0.28, at: i * 0.15 }) },
  unveil: s => {
    // Two trumpets and a drum, and bells to end on.
    const horn = (f: number, at: number, long: number, vol = 0.13) => { s.tone({ pulse: 0.3, from: f, long, vol, attack: 0.02, at, held: true, soft: f * 5 }); s.tone({ type: 'triangle', from: f / 2, long, vol: vol * 0.9, attack: 0.02, at, held: true }) }
    for (const [f, at, long] of [[392, 0, 0.13], [392, 0.15, 0.13], [392, 0.3, 0.13], [523, 0.45, 0.42], [494, 0.9, 0.2], [523, 1.1, 0.2], [659, 1.3, 0.2], [784, 1.5, 1.1]]) { horn(f, at, long); horn(f * 0.75, at, long, 0.07) }
    for (const at of [0, 0.45, 0.9, 1.5]) { s.tone({ from: 110, to: 46, long: 0.3, vol: 0.4, at }); s.hiss({ from: 5200, type: 'highpass', long: at === 1.5 ? 1.1 : 0.12, vol: 0.09, at }) }
    for (const [i, f] of [1047, 1319, 1568, 2093].entries()) s.bell(f, 0.9, 0.07, 1.55 + i * 0.09)
  },
  oyez: s => { for (const at of [0, 0.24, 0.48, 0.72]) s.bell(at % 0.48 ? 988 : 880, 0.5, 0.11, at) },
}

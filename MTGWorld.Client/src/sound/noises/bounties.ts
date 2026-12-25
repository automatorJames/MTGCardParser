import type { Synth } from '../synth.ts'

/** A lost thing is found: four notes going up, the last one held, and a little dust shaken off. */
export function fetched(s: Synth) {
  s.hiss({ from: 5200, to: 2400, q: 0.8, long: 0.16, vol: 0.05 })
  ;[523.25, 659.25, 783.99, 1046.5].forEach((f, i) => {
    s.tone({ type: 'triangle', from: f, long: i === 3 ? 0.9 : 0.22, vol: 0.13, at: 0.05 + i * 0.085 })
    s.bell(f * 2, i === 3 ? 1.1 : 0.3, 0.035, 0.05 + i * 0.085)
  })
}

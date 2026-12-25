import type { Place } from './place.ts'

/** A gate between two lands, shut until its guardian is beaten. */
export const pass: Place = {
  kind: 'pass', tall: 4.4, reach: 2.1, mark: { small: 6, large: 7, shape: 'gate' },
  prompt: (_, s) => `Try ${s.name}`,
  enter: (sim, s) => { sim.notice = `${s.name} is shut. Beat its guardian in a duel to open it.` },
}

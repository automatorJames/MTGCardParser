import type { Place } from './place.ts'

/** A sight worth a walk. */
export const landmark: Place = { kind: 'landmark', mark: { small: 2.5, large: 3, fill: '#7fe0d0' }, prompt: (_, s) => `Look at ${s.name}`, enter: (sim, s) => { sim.notice = `${s.name}.` } }

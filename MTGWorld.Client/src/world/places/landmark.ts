import type { Place } from './place.ts'
import { lookAt } from '../sim/places.ts'

/** A sight worth a walk. What there is to do at each is in world/toys/sights, which the system of that name sees to. */
export const landmark: Place = { kind: 'landmark', around: true, click: 1.9, mark: { small: 2.5, large: 3, fill: '#7fe0d0' }, prompt: (_, s) => `Look at ${s.name}`, enter: (sim, s) => (s.act ?? lookAt)(sim, s) }

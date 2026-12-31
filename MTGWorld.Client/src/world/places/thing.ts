import type { Site } from '../area.ts'
import type { Place } from './place.ts'
import { lookAt, openChest } from '../sim/places.ts'

export const chestPrompt = (s: Site, open: boolean) => `${open ? 'Look in the empty' : 'Open the'} ${s.name.toLowerCase()}`

/** Something that stands about, to be looked at if it has nothing else to do (Site.act). Chests all work alike. */
export const thing: Place = {
  kind: 'thing', around: true, reach: 1.35, click: 0.8, tall: 2.3, near: 0,
  enter: (sim, s) => (s.act ?? (s.piece === 'chest' ? openChest : lookAt))(sim, s),
  prompt: (sim, s) => s.piece === 'chest' ? chestPrompt(s, sim.chestOpen) : `${s.verb ?? 'Look at'} the ${s.name.toLowerCase().replace(/^the /, '')}`,
}

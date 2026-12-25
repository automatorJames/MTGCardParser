import { goInside } from '../sim/places.ts'
import { ownShopOf } from '../systems/ownshop.ts'
import type { Place } from './place.ts'

/** The empty shop of a town, which is for sale to its friends, or the player's own (systems/ownshop.ts). */
export const shopfront: Place = {
  kind: 'shopfront', click: 1.1, tall: 2.9, near: 5,
  enter(sim, site) {
    const own = ownShopOf(sim), { town } = sim
    if (own.isOurs(sim)) { goInside(sim, site); return }
    if (!own.known || !town) sim.notice = 'Shut. There is a chair in there, and nobody on it.'
    else sim.wants.push({ kind: 'open', screen: 'owndeed', with: { town: town.id, name: town.name, land: town.region } })
  },
  prompt: (sim, s) => (ownShopOf(sim).isOurs(sim) ? `Enter ${s.name}` : 'Read the sign'),
}

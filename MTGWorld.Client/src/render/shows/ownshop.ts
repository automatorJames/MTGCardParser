import * as THREE from 'three'
import { boardModel, forSaleModel } from '../../art/ownshop.ts'
import { groundAt } from '../../world/area.ts'
import { STEP } from '../../world/sim.ts'
import { ownShopOf, SHOPFRONT } from '../../world/systems/ownshop.ts'
import type { Show } from './show.ts'

/** The sign over the player's shop, or the board that says a shop is for sale. */
export const ownShopFront = (): Show => {
  let at: { x: number; y: number; up: number } | null = null, was = '', sign: THREE.Group | null = null
  return {
    name: 'ownshop',
    load(area) {
      const s = area.kind === 'town' && area.sites.find(o => o.id === SHOPFRONT && o.kind === 'shopfront')
      at = s ? { x: s.x, y: s.y, up: groundAt(area, s.ex, s.ey) * STEP } : null
      was = ''; sign = null
    },
    frame(sim, kit) {
      if (!at) return
      const own = ownShopOf(sim), shop = own.isOurs(sim) ? own.shop : null, now = shop ? `${shop.name}/${shop.emblem}/${shop.paint}` : 'sale'
      if (now === was) return
      was = now
      if (sign) kit.group.remove(sign)
      sign = new THREE.Group()
      sign.position.set(shop ? at.x : at.x + 0.95, at.up + (shop ? 1.62 : 0), at.y + (shop ? 0.26 : 0.75))
      kit.add(shop ? boardModel(shop) : forSaleModel(), sign, sim.area.sites.find(o => o.id === SHOPFRONT))
      kit.group.add(sign)
    },
  }
}

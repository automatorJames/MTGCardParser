import * as THREE from 'three'
import { paintBeast } from '../../art/bestiary.ts'
import { basketModel, binModel, caseModel, counterModel, cratesModel, cushionModel, dragonModel, frameModel, norbertModel, paperPixels, windowModel } from '../../art/ownshop.ts'
import type { Model } from '../../art/models.ts'
import { paintSwag } from '../../art/swag/index.ts'
import type { Area } from '../../world/area.ts'
import { trophyOf } from '../../world/ownshop/look.ts'
import type { OwnShop } from '../../world/ownshop/types.ts'
import { OWN } from '../../world/rooms/ownshop.ts'
import { ownShopOf } from '../../world/systems/ownshop.ts'
import { FurnishedRoom } from './furnished.ts'
import { type InsideKind, Kit, pixelated, type Skins } from './inside.ts'

// The player's own shop: whatever is in it is put up anew each time there is something new about it.

const PIECES = ['own counter', 'own case 0', 'own case 1', 'own case 2', 'own window', 'own norbert', 'own basket', 'own cushion', 'own bin']

/** Everything in it, as the shop is now; and what of that breathes. */
function fill(kit: Kit, area: Area, shop: OwnShop): { sleeper: THREE.Group | null } {
  const at = (x: number, y: number, z: number) => { const g = new THREE.Group(); g.position.set(x, y, z); kit.group.add(g); return g }
  const stand = (piece: string, model: Model) => { const s = area.sites.find(o => o.piece === piece)!, g = at(s.x, 0, s.y); kit.add(model, g, s); return g }
  stand('own counter', counterModel(shop))
  for (let n = 0; n < 3; n++) stand(`own case ${n}`, n < shop.cases ? caseModel(shop, n) : cratesModel())
  stand('own window', windowModel(shop.guards.includes('lock')))
  stand('own norbert', norbertModel())
  stand('own basket', basketModel(shop.guards.includes('dog')))
  stand('own cushion', cushionModel())
  stand('own bin', binModel())
  const sleeper = shop.guards.includes('dragon') ? stand('own cushion', dragonModel()) : null
  if (sleeper) sleeper.position.y = 0.14
  const picture = (map: THREE.Texture, w: number, h: number) => new THREE.Mesh(kit.keep(new THREE.PlaneGeometry(w, h)), kit.keep(new THREE.MeshLambertMaterial({ map, alphaTest: 0.5 })))
  // The paper goes up between the posts, over the boards.
  const paper = kit.keep(pixelated(paperPixels(shop.paper)))
  paper.wrapS = paper.wrapT = THREE.RepeatWrapping
  paper.repeat.set(area.w - 2, 1.7)
  const wall = picture(paper, area.w - 2, 1.7)
  wall.position.set(area.w / 2, 1.7, 1.02)
  wall.receiveShadow = true
  kit.group.add(wall)
  const mat = shop.mat && paintSwag('mats', shop.mat)
  if (mat) {
    const lies = picture(kit.keep(pixelated(mat)), 1.3, (1.3 * mat.h) / mat.w)
    lies.rotation.x = -Math.PI / 2
    lies.position.set(8.25, 0.806, 4.5)
    kit.group.add(lies)
  }
  shop.trophies.slice(0, 4).forEach((key, i) => {
    const t = trophyOf(key)
    if (!t) return
    const g = at([2.35, 5.05, 7.75, 9.72][i], 2.12, 1.1), p = paintBeast(t.look, 'front', 0), k = 0.56 / Math.max(p.w, p.h), face = picture(kit.keep(pixelated(p)), p.w * k, p.h * k)
    kit.add(frameModel(), g)
    face.position.z = 0.05
    g.add(face)
  })
  return { sleeper }
}

class OwnRoom extends FurnishedRoom {
  constructor(area: Area, skins: Skins) {
    super(area, skins, {
      without: PIECES,
      more: kit => {
        let was: OwnShop | null = null, live: Kit | null = null, sleeper: THREE.Group | null = null
        const down = () => { if (!live) return; kit.group.remove(live.group); for (const m of live.built) kit.built.splice(kit.built.indexOf(m), 1); live.dispose(); live = null }
        kit.keep({ dispose: down })
        return (sim, clock) => {
          const { shop } = ownShopOf(sim)
          if (shop && shop !== was) { down(); was = shop; live = new Kit(skins, 0); sleeper = fill(live, area, shop).sleeper; kit.group.add(live.group); kit.built.push(...live.built) }
          if (sleeper) { const breath = Math.sin(clock * 1.1); sleeper.scale.set(1 + breath * 0.012, 1 + breath * 0.035, 1) }
        }
      },
    })
  }
}

export const ownShopInside: InsideKind = { plan: OWN, make: (area, skins) => new OwnRoom(area, skins) }

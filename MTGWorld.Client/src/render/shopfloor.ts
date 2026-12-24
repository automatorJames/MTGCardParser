import * as THREE from 'three'
import { shellModel } from '../art/cottage.ts'
import type { Skin } from '../art/models.ts'
import { shopPiece } from '../art/shop.ts'
import type { Area } from '../world/area.ts'
import type { Piece } from '../world/room.ts'
import { STEP } from '../world/sim.ts'
import { shaft } from './interior.ts'

/** Whether a room is a card shop. */
export const isShop = (area: Area): boolean => area.sites.some(s => s.piece === 'counter')

/** The inside of a card shop as it is drawn. The people in it are drawn with everyone else. */
export class ShopFloor {
  readonly group = new THREE.Group()
  /** What can be pointed at, each knowing by userData.site what it is. */
  readonly built: THREE.Mesh[] = []
  private readonly lamps = [4, 7].map(x => { const l = new THREE.PointLight(0xffc070, 9, 7, 1.5); l.position.set(x, 1.7, 3.6); return l })
  private readonly own: { dispose(): void }[] = []

  constructor(area: Area, skins: Record<Skin, THREE.Material>) {
    const region = area.region[0], { group } = this
    group.position.y = STEP
    const add = (model: ReturnType<typeof shellModel>, piece?: Piece) => {
      const site = piece && area.sites.find(s => s.piece === piece)
      for (const { skin, geometry } of model.build()) {
        const m = new THREE.Mesh(geometry, skins[skin])
        m.castShadow = m.receiveShadow = skin !== 'glow'
        this.own.push(geometry)
        group.add(m)
        if (site) { m.userData.site = site; this.built.push(m) }
      }
    }
    add(shellModel(region, true))
    for (const p of ['boxes', 'counter', 'landbox', 'cabinet', 'duel1', 'duel2', 'fern'] as Piece[]) add(shopPiece(p, region), p)
    group.add(...this.lamps)
    // Dust in the light over the tables, from the window in the west.
    const soft = new THREE.MeshBasicMaterial({ vertexColors: true, transparent: true, opacity: 0.12, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide })
    this.own.push(soft)
    for (const d of [0, 0.3, 0.6]) {
      const g = shaft([[1.1, 1.7, 5.5 + d], [1.1, 1.05, 5.5 + d]], [[3.6, 0.03, 5.9 + d], [2.6, 0.03, 5.9 + d]], '#ffe9b8')
      this.own.push(g)
      group.add(new THREE.Mesh(g, soft))
    }
  }

  frame(clock: number) { this.lamps.forEach((l, i) => { l.intensity = 9 + Math.sin(clock * 1.3 + i * 2) * 0.35 }) }

  dispose() { for (const o of this.own) o.dispose() }
}

import * as THREE from 'three'
import { shellModel } from '../../art/cottage.ts'
import type { Model } from '../../art/models.ts'
import { pieceArt } from '../../art/pieces/index.ts'
import { roomModel } from '../../art/room.ts'
import type { Area } from '../../world/area.ts'
import { planOf } from '../../world/rooms/index.ts'
import { type Furnished, ROOM_H, ROOM_W } from '../../world/rooms/plan.ts'
import { type Sim, STEP } from '../../world/sim.ts'
import { Chest } from './chest.ts'
import { type Inside, Kit, type Skins } from './inside.ts'

/** What a furnished room may have to itself: its walls, the pieces it draws in a manner of its own and are left out, and whatever else there is in it, with what moves of that. */
export interface Fittings {
  shell?(region: number, w: number, h: number, seed: number): Model
  without?: string[]
  more?(kit: Kit, area: Area): void | ((sim: Sim, clock: number, dt: number) => void)
}

/** Any room that is told by a list of furniture: its walls, each piece where the plan has it, its lamps, and its chest, if it has one. */
export class FurnishedRoom implements Inside {
  readonly group: THREE.Group
  readonly built: THREE.Mesh[]
  private readonly kit: Kit
  private readonly lamps: { light: THREE.PointLight; strong: number }[]
  private chest: Chest | null = null
  private readonly more: void | ((sim: Sim, clock: number, dt: number) => void)

  constructor(area: Area, skins: Skins, { shell, without = [], more }: Fittings = {}) {
    const kit = (this.kit = new Kit(skins, STEP)), region = area.region[0], { furniture, lamps } = planOf(area.plan!) as Furnished
    this.group = kit.group
    this.built = kit.built
    kit.add(shell?.(region, area.w, area.h, area.seed) ?? (area.w === ROOM_W && area.h === ROOM_H ? shellModel(region) : roomModel(region, area.w, area.h)))
    furniture.forEach(({ piece, at: [x, y], turn }, id) => {
      const site = area.sites.find(s => s.id === id && s.piece === piece)
      if (without.includes(piece)) return
      if (piece === 'chest' && site) { this.chest = new Chest(kit, site, region, area.prize !== undefined); return }
      const { at = [0, 0], model } = pieceArt(piece), g = new THREE.Group()
      g.position.set(x - at[0], 0, y - at[1])
      if (turn) g.rotation.y = turn
      kit.add(model(region, area.seed), g, site)
      this.group.add(g)
    })
    this.lamps = lamps.map(({ x, y, up, color = 0xffc070, strong = 9, far = 7 }) => { const light = new THREE.PointLight(color, strong, far, 1.5); light.position.set(x, up, y); this.group.add(light); return { light, strong } })
    this.more = more?.(kit, area)
  }

  frame(sim: Sim, clock: number, dt: number) {
    this.lamps.forEach(({ light, strong }, i) => { light.intensity = strong * (1 + Math.sin(clock * 1.3 + i * 2) * 0.039) })
    this.chest?.frame(sim.chestOpen, clock, dt, sim.player)
    this.more?.(sim, clock, dt)
  }

  dispose() { this.kit.dispose() }
}

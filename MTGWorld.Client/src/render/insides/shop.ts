import * as THREE from 'three'
import { type Manner, houseModel, UP } from '../../art/stores/house.ts'
import { oddParts } from '../../art/stores/odds/index.ts'
import { ringParts } from '../../art/stores/rings.ts'
import { pieceArt } from '../../art/pieces/index.ts'
import { type Area, groundAt } from '../../world/area.ts'
import type { Lamp } from '../../world/rooms/plan.ts'
import { roomAt, type Shop, siteId, type Stand } from '../../world/shops/house.ts'
import { type Sim, STEP } from '../../world/sim.ts'
import { type Going, going, setUp } from '../parts.ts'
import { type Inside, Kit, type Skins } from './inside.ts'

// The inside of a card shop: its rooms on one or two stories (art/stores/house.ts), all that stands in them, and lamps, of which
// only those are lit that are near the player.

/** What a land's shop has moving in it is told in tiles of the room with the counter, as its land tells that room: X and Z say where they are in the shop. */
export interface Rooms { area: Area; shop: Shop; room: Stand; w: number; h: number; X(x: number): number; Z(z: number): number }
export interface ShopFittings {
  manner(seed: number): Manner
  /** The pieces that are drawn by what moves. */
  without?: string[]
  more?(kit: Kit, rooms: Rooms): void | ((sim: Sim, clock: number, dt: number) => void)
}

/** Where the camera looks: at the room the player is in, and on the stairs at where they are of them, leaning a little their way. */
export function watching(area: Area, x: number, y: number): [number, number, number] {
  const r = roomAt(area.shop!, x, y), wide = Math.max(0, r.w / 2 - 6), mid = r.x + r.w / 2, deep = r.y + r.h / 2 + 0.2
  return [mid + Math.max(-wide, Math.min(wide, (x - mid) * 0.8)) + (x - mid) * 0.22, groundAt(area, x, y) * STEP + 0.7, deep + (y - deep) * 0.3]
}

/** So many lamps burn at a time, always as many: another number of them would have everything in view drawn by other rules, which have to be made first. */
const LIT = 8
interface Burning { light: THREE.PointLight; lamp: Lamp | null; up: number }

export class ShopInside implements Inside {
  readonly group: THREE.Group
  readonly built: THREE.Mesh[]
  private readonly kit: Kit
  private readonly shop: Shop
  private readonly lit: Burning[]
  private readonly moving: Going[] = []
  private readonly more: void | ((sim: Sim, clock: number, dt: number) => void)
  private fresh = true

  constructor(area: Area, skins: Skins, { manner, without = [], more }: ShopFittings) {
    const kit = (this.kit = new Kit(skins, STEP)), shop = (this.shop = area.shop!), { region, tone } = shop
    this.group = kit.group
    this.built = kit.built
    kit.add(houseModel(shop, manner(tone)))
    shop.furniture.forEach(({ piece, at: [x, y], on, turn }, n) => {
      if (without.includes(piece)) return
      const site = area.sites.find(s => s.id === siteId(n) && s.piece === piece), up = on[1] < shop.ground ? UP : 0
      // The scenes of any shop have moving parts of their own (art/stores/odds), and so has what a land's players have in the middle of their hall.
      const parts = piece.startsWith('odd ') ? oddParts(piece.slice(4), region, tone) : piece === 'hall ring' ? ringParts(region) : null
      if (parts) this.moving.push(...setUp(kit, parts, [x, up, y], site))
      // Those of a scene have what keeps still among them; the middle of a land's contest has it as its model.
      if (parts && piece !== 'hall ring') return
      const { at = [0, 0], model } = pieceArt(piece), g = new THREE.Group()
      g.position.set(x - at[0], up, y - at[1])
      if (turn) g.rotation.y = turn
      kit.add(model(region, tone), g, site)
      this.group.add(g)
    })
    this.lit = Array.from({ length: LIT }, () => { const light = new THREE.PointLight(0xffffff, 0, 7, 1.5); this.group.add(light); return { light, lamp: null, up: 0 } })
    const room = shop.rooms.find(r => r.counter)!
    this.more = more?.(kit, { area, shop, room, w: room.w, h: room.h, X: x => (shop.mirrored ? room.x + room.w - x : room.x + x), Z: z => room.y + z })
  }

  frame(sim: Sim, clock: number, dt: number) {
    this.light(sim, clock, dt)
    going(this.moving, clock)
    this.more?.(sim, clock, dt)
  }

  /** Those of the room the player is in burn, and then the nearest of the others. One goes out before it is another. */
  private light(sim: Sim, clock: number, dt: number) {
    const { shop, lit } = this, p = sim.player, room = roomAt(shop, p.x, p.y), upstairs = room.level > 1
    const far = (l: Lamp) => Math.hypot(Math.max(room.x - l.x, 0, l.x - room.x - room.w), Math.max(room.y - l.y, 0, l.y - room.y - room.h)) * 3 + Math.hypot(l.x - p.x, l.y - p.y) + ((l.y < shop.ground) === upstairs ? 0 : 4)
    const want = [...shop.lamps].sort((a, b) => far(a) - far(b)).slice(0, LIT)
    for (const b of lit) {
      if (b.lamp && !want.includes(b.lamp) && !this.fresh) { b.up -= dt * 3; if (b.up <= 0) b.lamp = null }
      if (!b.lamp) {
        b.up = 0; b.lamp = want.find(l => !lit.some(o => o.lamp === l)) ?? null
        if (b.lamp) { const { x, y, up, color = 0xffc070, far: reach = 7 } = b.lamp; b.light.color.set(color); b.light.distance = reach; b.light.position.set(x, up, y) }
      } else if (want.includes(b.lamp)) b.up = Math.min(1, b.up + dt * 2.5)
      if (this.fresh && b.lamp) b.up = 1
      b.light.intensity = b.lamp ? (b.lamp.strong ?? 9) * b.up * (1 + Math.sin(clock * 1.3 + b.lamp.x * 2) * 0.039) : 0
    }
    this.fresh = false
  }

  dispose() { this.kit.dispose() }
}

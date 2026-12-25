import * as THREE from 'three'
import { Model } from '../../art/models.ts'
import { COLOR_ACCENT } from '../../art/palette.ts'
import { heightOf } from '../../art/bestiary.ts'
import { hex, lit } from '../../art/pixels.ts'
import { type Area, Black, floorAt, Ground } from '../../world/area.ts'
import { abroadFor } from '../../world/factions/folk.ts'
import { type Sim, STEP } from '../../world/sim.ts'
import { linksOf } from '../../world/systems/links.ts'
import type { Kit } from '../insides/inside.ts'
import type { Show } from './show.ts'

// Whose the land is, for all to see: banners where the roads come into a patch, a pennant over those who are abroad for their side,
// and a flag by the towns that are friends, or in trouble.

/** How far apart the banners of one patch stand at the least, and how many it has at the most. */
const APART = 9, MOST = 6
interface Flag { x: number; y: number; cloth: THREE.Object3D }

/** Where a patch's banners stand: beside the roads, just within its border. */
function posts(a: Area, id: number): { x: number; y: number }[] {
  const { w, h, territory, ground, blocked, hurdle } = a, found: { x: number; y: number }[] = []
  const road = (k: number) => ground[k] === Ground.Road, t = a.territories![id - 1], far = Math.ceil(Math.sqrt(t.size))
  for (let y = Math.max(2, t.y - far); y < Math.min(h - 2, t.y + far) && found.length < MOST; y++) for (let x = Math.max(2, t.x - far); x < Math.min(w - 2, t.x + far) && found.length < MOST; x++) {
    const k = y * w + x
    if (territory![k] !== id || road(k) || ground[k] || blocked[k] || hurdle[k] || a.level[k] === 0 || ![k - 1, k + 1, k - w, k + w].some(road)) continue
    if (![k - 3, k + 3, k - 3 * w, k + 3 * w].some(o => territory![o] !== id) || found.some(p => Math.hypot(p.x - x, p.y - y) < APART) || a.sites.some(s => Math.hypot(s.x - x, s.y - y) < 4)) continue
    found.push({ x: x + 0.5, y: y + 0.5 })
  }
  return found
}

const pole = (tall: number): Model => { const m = new Model(), wood = hex('#6b4d2c'); m.box(-0.05, 0, -0.05, 0.1, tall, 0.1, wood); m.box(-0.09, tall, -0.09, 0.18, 0.12, 0.18, hex('#e2b33c')); return m }
/** A cloth hanging from a bar, forked below, with the sign of its side on it. */
function banner(color: string): Model {
  const m = new Model(), c = hex(color), ink = lit(c, color === COLOR_ACCENT[Black] ? 1.7 : 0.55)
  m.box(-0.04, 1.86, -0.03, 0.86, 0.06, 0.06, hex('#6b4d2c'))
  m.box(0.08, 0.98, -0.015, 0.68, 0.88, 0.03, c)
  for (const s of [0, 1]) m.tri([0.08 + s * 0.34, 0.98, 0.01], [0.42 + s * 0.34, 0.98, 0.01], [s ? 0.76 : 0.08, 0.72, 0.01], c)
  m.box(0.08, 1.74, -0.02, 0.68, 0.06, 0.045, ink)
  for (const [u, v, r] of [[0.42, 1.36, 0.13]] as const) { m.box(u - r, v - r / 2, -0.022, r * 2, r, 0.05, ink); m.box(u - r / 2, v - r, -0.022, r, r * 2, 0.05, ink) }
  return m
}

export function territories(): Show {
  let flags: Flag[] = [], stood = new THREE.Group(), changes = -1, friends = ''
  /** Each kind of pole and banner there is, of which all that stand are copies. */
  const kinds = new Map<string, THREE.Group>()
  const copy = (kit: Kit, kind: string, make: () => Model): THREE.Group => {
    let one = kinds.get(kind)
    if (!one) { kinds.set(kind, (one = new THREE.Group())); kit.add(make(), one) }
    return one.clone()
  }
  const plant = (a: Area, kit: Kit, at: { x: number; y: number }, color: string, tall = 1.95) => {
    const post = copy(kit, `${tall}`, () => pole(tall)), cloth = copy(kit, color, () => banner(color))
    post.position.set(at.x, Math.max(1, floorAt(a, Math.floor(at.x), Math.floor(at.y))) * STEP, at.y)
    cloth.position.y = tall - 1.95
    post.add(cloth)
    stood.add(post)
    flags.push({ ...at, cloth })
  }
  const raise = (sim: Sim, kit: Kit) => {
    const a = sim.world, { towns, threat } = linksOf(sim)
    stood.removeFromParent()
    stood = new THREE.Group()
    flags = []
    for (const t of a.territories ?? []) if (!t.heart) for (const p of posts(a, t.id)) plant(a, kit, p, COLOR_ACCENT[t.owner])
    for (const s of a.sites) if (s.kind === 'town' && (towns.has(s.id) || threat?.town === s.id)) plant(a, kit, { x: s.ex - 1.75, y: s.ey + 0.1 }, threat?.town === s.id ? '#d8321f' : '#ff8fa8', 2.5)
    kit.group.add(stood)
  }
  return {
    name: 'territories',
    load() { changes = -1; flags = []; kinds.clear() },
    frame(sim, kit, clock) {
      if (sim.area !== sim.world) return
      const { towns, threat } = linksOf(sim), now = `${[...towns.keys()].join()}/${threat?.town}`
      if (changes !== (sim.world.changes?.length ?? 0) || friends !== now) { changes = sim.world.changes?.length ?? 0; friends = now; raise(sim, kit) }
      for (const f of flags) if (Math.abs(f.x - sim.player.x) + Math.abs(f.y - sim.player.y) < 50) f.cloth.rotation.y = Math.sin(clock * 1.7 + f.x) * 0.24 + Math.sin(clock * 3.1 + f.y) * 0.09
    },
    overlay(sim, over, view) {
      if (sim.area !== sim.world) return
      const { g } = over
      for (const a of sim.actors) {
        const side = abroadFor(a)
        if (side === undefined || Math.hypot(a.x - sim.player.x, a.y - sim.player.y) > 24) continue
        const p = view.project(a.x, a.y, a.z + heightOf(a.look) * a.size + 0.35)
        if (!p) continue
        const x = Math.round(p.x), y = Math.round(p.y) - 30, wave = Math.round(Math.sin(sim.time * 5 + a.id) * 1.5)
        g.fillStyle = '#1d1426'; g.fillRect(x - 2, y - 1, 5, 25); g.fillRect(x + 1, y - 2, 18, 15 + wave)
        g.fillStyle = '#d8b26a'; g.fillRect(x, y, 1, 23)
        g.fillStyle = COLOR_ACCENT[side]; g.fillRect(x + 3, y, 14, 11 + wave)
      }
    },
    happened(h, over) {
      if (h.kind !== 'linked') return
      over.burst(h.x, h.y + 1, 40, hex('#ff8fa8'), 2.6, 5, 7, 1)
      for (const [u, v] of [[-1, 0], [0.9, 0.12], [0, 0.25]]) over.cry('\u2665', h.x + u, h.y + 1, { up: 2.6 + v, size: 30, color: '#ff8fa8' })
    },
  }
}

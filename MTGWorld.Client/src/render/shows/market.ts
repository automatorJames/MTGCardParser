import * as THREE from 'three'
import { lanternModel, poleModel, POT, stallModel } from '../../art/market.ts'
import { hex, Pixels } from '../../art/pixels.ts'
import { groundAt } from '../../world/area.ts'
import { POLE, STALLS } from '../../world/market/ground.ts'
import { STEP } from '../../world/sim.ts'
import { marketOf } from '../../world/systems/market.ts'
import { texture } from '../skins.ts'
import type { Show } from './show.ts'

/** How far the light on the grass reaches, in tiles, at sixteen pixels to a tile like the ground it lies on. */
const WIDE = 14, DEEP = 10, BAYER = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5]
/** Light on the ground, which thins out pixel by pixel toward its edge. */
function pool(): Pixels {
  const p = new Pixels(WIDE * 16, DEEP * 16)
  p.rect(0, 0, p.w, p.h, (x, y) => { const d = Math.hypot((x + 0.5) / p.w - 0.5, (y + 0.5) / p.h - 0.5) * 2; return (1 - d) * 1.5 > (BAYER[(y % 4) * 4 + (x % 4)] + 0.5) / 16 ? [255, 214, 138] : null })
  return p
}
/** How many puffs of steam stand over the pot at once. */
const PUFFS = 7

/** The night market (world/systems/market.ts): stalls, strings of lamps, light on the grass, and steam. */
export function market(): Show {
  let all: THREE.Group | null = null, lanterns: { it: THREE.Group; x: number; y: number }[] = [], glow: THREE.MeshBasicMaterial, puffs: THREE.Mesh[] = []
  return {
    name: 'market',
    load(area, kit) {
      all = null; lanterns = []; puffs = []
      if (area.kind !== 'world') return
      const g = (all = new THREE.Group()), at = (o: THREE.Object3D, x: number, z: number, y = 0) => { o.position.set(x, y, z); g.add(o); return o }
      for (const s of STALLS) {
        const it = new THREE.Group()
        kit.add(stallModel(s.key), it)
        at(it, s.x, s.y)
        const l = new THREE.Group()
        kit.add(lanternModel(), l)
        at(l, s.x + (s.x < 0 ? 0.7 : -0.7), s.y - 0.36, s.key === 'fence' ? 1.98 : 2.2)
        lanterns.push({ it: l, x: s.x, y: s.y })
      }
      const pole = new THREE.Group()
      kit.add(poleModel(STALLS.map(s => ({ x: s.x - POLE.x, y: s.y - POLE.y }))), pole)
      at(pole, POLE.x, POLE.y)
      glow = kit.keep(new THREE.MeshBasicMaterial({ map: kit.keep(texture(pool().canvas())), transparent: true, opacity: 0.14, depthWrite: false, blending: THREE.AdditiveBlending }))
      const flat = kit.keep(new THREE.PlaneGeometry(1, 1).rotateX(-Math.PI / 2))
      const light = new THREE.Mesh(flat, glow)
      light.scale.set(WIDE, 1, DEEP)
      at(light, 0, 0.2, 0.04)
      const puff = kit.keep(new THREE.PlaneGeometry(1, 1)), soft = new Pixels(12, 12)
      soft.ellipse(6, 6, 4.6, 4.6, (x, y) => (y < 5 && x < 7 ? [255, 255, 255] : [226, 230, 240]))
      const map = kit.keep(texture(soft.canvas()))
      for (let i = 0; i < PUFFS; i++) { const m = new THREE.Mesh(puff, kit.keep(new THREE.MeshBasicMaterial({ map, transparent: true, depthWrite: false }))); g.add(m); puffs.push(m) }
      g.visible = false
      kit.group.add(g)
    },
    lamps(sim) {
      const { since, next } = marketOf(sim)
      return since === null || !next ? [] : [{ x: next.x - 2.4, y: next.y + 0.4 }, { x: next.x + 2.4, y: next.y + 0.4 }, { x: next.x, y: next.y - 1 }]
    },
    frame(sim, _, clock) {
      const m = marketOf(sim)
      if (!all) return
      all.visible = m.since !== null && sim.area === sim.world
      if (!all.visible || !m.next) return
      const { x, y } = m.next
      all.position.set(x, groundAt(sim.world, x, y) * STEP, y)
      // Up out of the grass, one after another, as the lamps come on.
      all.scale.setScalar(Math.min(1, 0.3 + m.since! * 1.4))
      glow.opacity = 0.14 + Math.sin(clock * 2.1) * 0.015 + Math.sin(clock * 5.3) * 0.01
      lanterns.forEach((l, i) => { l.it.rotation.z = Math.sin(clock * 1.3 + i * 1.9) * 0.11; l.it.rotation.x = Math.sin(clock * 0.9 + i) * 0.06 })
      const pot = STALLS.find(s => s.key === 'soup')!
      puffs.forEach((p, i) => {
        const t = (clock * 0.24 + i / PUFFS) % 1
        p.position.set(pot.x + POT - t * 0.35 + Math.sin(clock * 0.8 + i * 2.2) * 0.12 * (1 + t * 2), 1.3 + t * 1.6, pot.y + 0.02)
        p.scale.setScalar(0.22 + t * 0.5)
        ;(p.material as THREE.MeshBasicMaterial).opacity = Math.sin(Math.min(1, t * 1.3) * Math.PI) * 0.42
      })
    },
    happened(h, over) {
      if (h.kind === 'lanterns') for (const s of STALLS) over.burst(h.x + s.x, h.y + s.y, 8, hex('#ffd68a'), 1.4, 3.2, 5, 1.6)
      if (h.kind === 'lampsout') for (const s of STALLS) over.burst(h.x + s.x, h.y + s.y, 6, [170, 166, 186], 0.8, 2.2, 6, 1.6)
      if (h.kind === 'slurp') over.burst(h.x, h.y + 0.4, 9, [240, 242, 248], 0.8, 2.6, 6, 1)
      if (h.kind === 'dealt') over.burst(h.x, h.y, 10, hex('#ffd34a'), 1.4, 3.4, 5, 0.9)
    },
  }
}

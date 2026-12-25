import * as THREE from 'three'
import { tinBoxModel } from '../../art/nooks/signs.ts'
import { groundAt, type Site } from '../../world/area.ts'
import { gloom } from '../../world/day.ts'
import { type Hide, INSIDE } from '../../world/nooks/hides.ts'
import { type NookKey, nookOf } from '../../world/nooks/lay.ts'
import { STEP, SURFACE } from '../../world/sim.ts'
import { nooksOn } from '../../world/systems/nooks.ts'
import { type Kit, shaft } from '../insides/inside.ts'
import * as dry from '../nooks/dry.ts'
import { type Now, type Scene, Stand, type Stuff, stuff } from '../nooks/scene.ts'
import { crabs, letters } from '../nooks/shore.ts'
import { type Marked, type Paint, paint, sign } from '../nooks/signs.ts'
import type { Show } from './show.ts'

const SCENES: Record<NookKey, Scene> = { ...dry, crabs, letters }
/** How near one is made, a little before it comes into view, and how far off it is left out again. */
const AHEAD = 40, GONE = 32, MARKS = 26
/** Those with a light at night, and where. */
const LAMPS: Partial<Record<NookKey, [number, number]>> = { hollow: [0, 1], picnic: [2.8, -2], camp: [1.9, 0.6], grotto: [0, 1.4] }

/** The nooks, and whatever marks where something is hidden (world/nooks). Each is made as one comes near it. */
export function nooks(): Show {
  let ahead: Site[] = [], up: { site: Site; key: NookKey; group: THREE.Group; run: (now: Now) => void }[] = [], marks = new Map<string, { h: Hide; group: THREE.Group; run: Marked; age: number }>(), things: Stuff, colors: Paint, wait = 0
  let tin: { group: THREE.Group; lid: THREE.Group; rays: THREE.Mesh } | null = null, shown = { id: '', age: 99 }
  const tinUp = (kit: Kit) => {
    const { box, lid } = tinBoxModel(), group = new THREE.Group(), top = new THREE.Group(), rays = kit.soft(shaft([[-0.15, 0.16, 0], [0.15, 0.16, 0]], [[-0.55, 1.35, 0], [0.55, 1.35, 0]], '#ffe7a0'), 0.8)
    kit.add(box, group); kit.add(lid, top); top.position.set(0, 0.16, -0.14); group.add(top, rays); kit.group.add(group)
    return { group, lid: top, rays }
  }
  return {
    name: 'nooks',
    load(area, kit) {
      ahead = []; up = []; marks = new Map(); tin = null; shown = { id: '', age: 99 }; wait = 0
      if (area.kind !== 'world') return
      things = stuff(kit); colors = paint(kit, things)
      ahead = area.sites.filter(s => s.kind === 'nook')
      tin = tinUp(kit); tin.group.visible = false
    },
    lamps: sim => up.flatMap(o => { const l = o.group.visible && LAMPS[o.key]; return l && !(o.key === 'camp' && (nooksOn(sim).since.camp ?? 99) < 1) ? [{ x: o.site.x + l[0], y: o.site.y + l[1] }] : [] }),
    frame(sim, kit, clock, dt) {
      if (sim.area !== sim.world || !tin) return
      const n = nooksOn(sim), a = sim.world, p = sim.player, far = (o: { x: number; y: number }) => Math.max(Math.abs(o.x - p.x), Math.abs(o.y - p.y)), dark = gloom(sim.hour)
      if ((wait -= dt) <= 0) {
        wait = 0.3
        for (const s of ahead) {
          if (far(s) > AHEAD) continue
          const at = new Stand(kit, s, things), { key } = nookOf(s)
          at.group.position.set(s.x, groundAt(a, s.x, s.y) * STEP, s.y)
          const run = SCENES[key](at)
          kit.group.add(at.group)
          up.push({ site: s, key, group: at.group, run })
        }
        ahead = ahead.filter(s => !up.some(o => o.site === s))
        // One at a time, so that no picture has to wait for two of them.
        const next = n.hides.find(h => h.sign !== 'nook' && h.since <= sim.released && !marks.has(h.id) && far(h) < MARKS + 6)
        if (next) {
          const group = new THREE.Group(), y = groundAt(a, next.x, next.y) * STEP
          group.position.set(next.x, y, next.y)
          marks.set(next.id, { h: next, group, run: sign(next, group, kit, things, colors, SURFACE - y), age: n.taken.has(next.id) ? (n.opened?.id === next.id ? n.opened.ago : 999) : -1 })
          kit.group.add(group)
        }
        for (const o of up) o.group.visible = far(o.site) < GONE
        for (const m of marks.values()) m.group.visible = far(m.h) < MARKS
      }
      for (const o of up) if (o.group.visible) o.run({ sim, n, clock, dt, dark, empty: n.taken.has(`nook/${o.key}`) })
      for (const m of marks.values()) if (m.group.visible) { m.age = !n.taken.has(m.h.id) ? -1 : m.age < 0 ? 0 : m.age + dt; m.run({ sim, clock, dt, age: m.age }) }
      // The tin comes up into the light, and opens.
      const { opened } = n
      if (opened && opened.ago < 0.3 && opened.id !== shown.id) {
        shown = { id: opened.id, age: 0 }
        const h = n.hides.find(h => h.id === opened.id)!
        if (h.nook && INSIDE.has(h.nook)) shown.age = 99
        else tin.group.position.set(h.x, Math.max(SURFACE, groundAt(a, h.x, h.y) * STEP), h.y + (h.sign === 'heart' ? 0.5 : 0.12))
      }
      shown.age += dt
      const t = shown.age, on = t < 4.2
      tin.group.visible = on
      if (!on) return
      const base = Math.max(SURFACE, groundAt(a, tin.group.position.x, tin.group.position.z) * STEP), rise = Math.min(1, t / 0.45), away = Math.min(1, Math.max(0, (t - 3.6) / 0.6))
      tin.group.position.y = base - 0.18 + rise * 0.24 + Math.sin(rise * Math.PI) * 0.3
      tin.group.scale.setScalar((0.6 + rise * 0.6) * (1 - away)); tin.group.rotation.y = Math.sin(t * 2) * 0.06
      const open = Math.min(1, Math.max(0, (t - 0.45) / 0.3)); tin.lid.rotation.x = -open * 1.9 - Math.sin(open * Math.PI) * 0.4
      tin.rays.scale.set(1 + Math.sin(clock * 3) * 0.06, open * (1 + Math.sin(clock * 5) * 0.05) + 0.001, 1); tin.rays.rotation.x = -0.25
    },
    happened(h, over, sim) {
      const at = nooksOn(sim)
      switch (h.kind) {
        case 'uncover': over.burst(h.x, h.y + 0.1, 22, [255, 226, 130], 1.7, 4.6, 5, 2.4); break
        case 'ahem': over.cry('ahem', h.x, h.y, { up: 2.7, size: 22, color: '#e8e4d8' }); break
        case 'crabclack': over.cry('clack', h.x, h.y, { up: 0.8, size: 17, color: '#ffd9c0' }); break
        case 'rib': { const i = (h.force ?? 1) - 1; over.cry(['\u266a', '\u2669', '\u266b', '\u266a', '\u266c', '\u2669', '\u266b'][i], h.x + (i % 2 ? 1.5 : -1.5), h.y, { up: 2.3, size: 26 + i * 2, color: ['#ffd1c0', '#ffe3a8', '#f4f0a8', '#c4eeb0', '#a8e4ea', '#b4c8ff', '#dcb8ff'][i] }); if (at.rib.run > 1) over.ripple(h.x, h.y, 1 + i * 0.4); break }
        case 'whalesong': over.ripple(h.x, h.y, 5); over.ripple(h.x, h.y, 8); break
        case 'shipbell': over.cry('ding', h.x + 1.3, h.y - 0.4, { up: 1.6, size: 26, color: '#ffe28a' }); over.cry('ding', h.x + 1.9, h.y - 0.4, { up: 2.1, size: 20, color: '#ffe28a' }); break
        case 'doorbell': over.cry('ting-a-ling', h.x + 0.7, h.y, { up: 1.6, size: 20, color: '#ffe28a' }); break
        case 'tinhat': over.cry('squeak', h.x, h.y - 1.6, { up: 1.9, size: 18, color: '#d4dfe8' }); break
        case 'boneknock': over.cry('tok', h.x, h.y - 3.2, { up: 1.6, size: 24, color: '#f4ecd4' }); break
      }
    },
  }
}

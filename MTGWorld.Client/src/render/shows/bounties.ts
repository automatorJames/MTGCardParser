import * as THREE from 'three'
import { heightOf } from '../../art/bestiary.ts'
import { hex, lit, mix, Pixels, type RGB } from '../../art/pixels.ts'
import { groundAt } from '../../world/area.ts'
import type { Fetch, Hunt } from '../../world/bounties/written.ts'
import { STEP } from '../../world/sim.ts'
import { type Bounties, bountyOf } from '../../world/systems/bounties.ts'
import { type Kit, pixelated } from '../insides/inside.ts'
import type { Show } from './show.ts'

/** How many pixels there are to a tile, and how much taller than wide things are drawn, as they are seen from above. */
const PX = 16, TALL = 1.15

/** What is left of a ship: the ribs of her bow, a mast that leans, and a rag of sail. */
function wreck(): Pixels {
  const p = new Pixels(58, 46), wood = hex('#7a4f33'), dark = lit(wood, 0.55), pale = hex('#a8794f'), sail = hex('#e9dfc6'), moss = hex('#5f8a4c')
  const plank = (x: number, y: number): RGB => { const c = y % 4 === 3 ? dark : (x * 7 + Math.floor(y / 4) * 13) % 17 === 0 ? dark : (x + Math.floor(y / 4) * 9) % 23 < 9 ? mix(wood, pale, 0.45) : wood; return y > 38 && (x + y) % 3 ? mix(c, moss, 0.5) : c }
  p.line(30, 34, 40, 3, lit(wood, 0.8), 3)
  p.line(27, 14, 47, 19, dark, 1)
  p.poly([[37, 14], [47, 19], [45, 27], [42, 24], [40, 30], [36, 25], [34, 28]], (x, y) => ((x + y * 2) % 11 === 0 ? lit(sail, 0.75) : x > 42 ? lit(sail, 0.85) : sail))
  // The hull lies over on its side, open to the front where the planks are gone.
  p.poly([[3, 20], [14, 25], [40, 29], [54, 24], [51, 40], [44, 45], [12, 45], [6, 36]], plank)
  p.poly([[17, 30], [38, 32], [36, 42], [21, 41]], hex('#2a1c1c'))
  for (const x of [20, 25, 30, 35]) p.line(x, 28, x - 1, 43, pale, 2)
  p.line(3, 20, 14, 25, pale, 1); p.line(14, 25, 40, 29, pale, 1); p.line(40, 29, 54, 24, pale, 1)
  p.line(3, 20, 0, 12, wood, 2)
  p.outline()
  return p
}

function thing(of: Fetch): Pixels {
  const p = new Pixels(20, 20)
  of.picture.rows.forEach((row, y) => [...row].forEach((c, x) => { const k = of.picture.palette[c]; if (k) p.set(x + 2, y + 2, hex(k)) }))
  p.outline()
  return p
}

interface Shown { id: number; it: THREE.Mesh; rays: THREE.Mesh; blob: THREE.Mesh; up: number; x: number; y: number }

/** A small notice, folded once, over the head and the name of somebody. */
function paper(g: CanvasRenderingContext2D, at: { x: number; y: number } | null, alpha: number) {
  if (!at) return
  const x = Math.round(at.x) - 8, y = Math.round(at.y) - 52
  g.save()
  g.globalAlpha = alpha
  for (const [color, ...box] of [['#3a2a20', -2, -2, 20, 24], ['#f3e8cc', 0, 0, 16, 20], ['#d9c9a0', 0, 10, 16, 2], ['#a03325', 6, 2, 4, 4], ['#6b5240', 3, 8, 10, 2], ['#6b5240', 3, 14, 7, 2]] as const) { g.fillStyle = color; g.fillRect(x + box[0], y + box[1], box[2], box[3]) }
  g.restore()
}

/** Lost things where they lie, a wreck where there is one, and the names of the hunted. */
export function bounties(): Show {
  let shown: Shown[] = []
  const wrecks = new Set<number>()
  const upright = (kit: Kit, p: Pixels, size: number) => {
    const g = kit.keep(new THREE.PlaneGeometry((p.w / PX) * size, (p.h / PX) * size * TALL)), map = kit.keep(pixelated(p))
    g.translate(0, (p.h / PX) * size * TALL * 0.5, 0)
    const m = new THREE.Mesh(g, kit.keep(new THREE.MeshLambertMaterial({ map, alphaTest: 0.5, side: THREE.DoubleSide })))
    m.castShadow = true
    return m
  }
  return {
    name: 'bounties',
    load() { shown = []; wrecks.clear() },

    frame(sim, kit, clock) {
      const { lying } = sim.system<Bounties>('bounties')
      for (const s of shown.filter(s => !lying.some(l => l.held.id === s.id))) { kit.group.remove(s.it, s.rays, s.blob); shown.splice(shown.indexOf(s), 1) }
      for (const { held, area, site, spot } of lying) if (area === sim.area && !shown.some(s => s.id === held.id)) {
        const up = groundAt(area, site.x, site.y) * STEP, it = upright(kit, thing(held.bounty as Fetch), 0.95)
        ;(it.material as THREE.MeshLambertMaterial).emissive.set('#ffffff'); (it.material as THREE.MeshLambertMaterial).emissiveMap = (it.material as THREE.MeshLambertMaterial).map; (it.material as THREE.MeshLambertMaterial).emissiveIntensity = 0.28
        const rays = new THREE.Mesh(kit.keep(new THREE.RingGeometry(0.42, 0.5, 24)), kit.keep(new THREE.MeshBasicMaterial({ color: '#ffe58a', transparent: true, depthWrite: false })))
        rays.rotation.x = -Math.PI / 2
        const blob = new THREE.Mesh(kit.keep(new THREE.CircleGeometry(0.34, 18)), kit.keep(new THREE.MeshBasicMaterial({ color: '#20182a', transparent: true, opacity: 0.35, depthWrite: false })))
        blob.rotation.x = -Math.PI / 2
        kit.group.add(it, rays, blob)
        shown.push({ id: held.id, it, rays, blob, up, x: site.x, y: site.y })
        if (spot.about === 'wreck' && !wrecks.has(held.id)) {
          wrecks.add(held.id)
          const w = upright(kit, wreck(), 1.05)
          // Her keel is in the shallows, to the north of what was in her.
          w.position.set(site.x - 0.3, up - 0.55, site.y - 1.15)
          kit.group.add(w)
        }
      }
      for (const s of shown) {
        const t = clock * 2 + s.id, ring = (clock * 0.55 + s.id * 0.3) % 1
        s.it.position.set(s.x, s.up + 0.16 + Math.sin(t) * 0.06, s.y)
        s.blob.position.set(s.x, s.up + 0.03, s.y)
        s.rays.position.set(s.x, s.up + 0.04, s.y)
        s.rays.scale.setScalar(0.7 + ring * 1.5)
        ;(s.rays.material as THREE.MeshBasicMaterial).opacity = (1 - ring) * 0.6
      }
    },

    happened(h, over) { if (h.kind === 'fetched') { over.burst(h.x, h.y, 30, [255, 224, 138], 2, 5, 6, 0.6); over.burst(h.x, h.y, 12, [255, 255, 255], 1, 6, 5, 0.6) } },

    overlay(sim, over, view) {
      const all = sim.system<Bounties>('bounties'), p = sim.player
      if (sim.encounter) return
      // Whoever has something to ask holds a paper up: one in a town, and it is only there to be seen by who comes near.
      const asks = all.asker && !sim.speech ? sim.actors.find(a => a.soul === all.asker!.soul) : null, near = asks ? Math.hypot(asks.x - p.x, asks.y - p.y) : 99
      if (asks && near < 15) paper(over.g, view.project(asks.x, asks.y, asks.z + heightOf(asks.look) * asks.size), Math.min(1, (15 - near) / 4) * 0.92)
      if (!all.held.length) return
      over.g.textAlign = 'center'
      for (const a of sim.actors) {
        const id = bountyOf(a), d = id === null ? 99 : Math.hypot(a.x - p.x, a.y - p.y)
        if (d > 11) continue
        const b = all.held.find(h => h.id === id)?.bounty as Hunt | undefined, at = b?.kind === 'hunt' ? view.project(a.x, a.y, a.z + heightOf(a.look) * a.size) : null
        if (!at || !b) continue
        // Over the pips of its strength, and over what it shows when it is after somebody.
        const y = at.y - (a.mood === 'notice' || a.mood === 'chase' || a.mood === 'fume' ? 44 : 14), alpha = Math.min(1, (11 - d) / 3)
        over.text(b.name, at.x, y - 17, 20, alpha, '#ff9a6a')
        over.text(b.title, at.x, y, 14, alpha, '#ffe0c0')
      }
    },
  }
}

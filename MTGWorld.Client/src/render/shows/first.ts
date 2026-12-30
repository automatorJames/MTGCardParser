import * as THREE from 'three'
import { heightOf } from '../../art/bestiary.ts'
import { hex, lit, Pixels } from '../../art/pixels.ts'
import { groundAt } from '../../world/area.ts'
import { rng } from '../../world/rng.ts'
import { STEP } from '../../world/sim.ts'
import { firstOf } from '../../world/systems/first.ts'
import type { Actor } from '../../world/sim/types.ts'
import { type Kit, pixelated } from '../insides/inside.ts'
import type { Show } from './show.ts'

const PX = 16, TALL = 1.15, LEAF = hex('#4f8a3c'), GOLD = '#ffe08a'

/** A tangle of brambles: canes that arch over and into the ground again, with thorns, a few leaves and berries. The back of it is darker. */
function tangle(back: boolean): Pixels {
  const p = new Pixels(46, back ? 26 : 13), r = rng(back ? 5 : 11), cane = hex(back ? '#5c3a3a' : '#8a5545'), low = p.h - 1
  for (let i = 0; i < (back ? 6 : 7); i++) {
    const from = 2 + r() * 28, wide = 10 + r() * 14, high = low * (0.55 + r() * 0.42), c = lit(cane, 0.8 + r() * 0.45)
    let was: [number, number] = [from, low]
    for (let t = 1; t <= 9; t++) {
      const at: [number, number] = [Math.min(44, from + (wide * t) / 9), low - Math.sin((t / 9) * Math.PI) * high]
      p.line(...was, ...at, c, t < 3 ? 2 : 1)
      if (t % 2) p.set(at[0], at[1] - 1, lit(c, 1.5))
      if (r() < 0.4) { const leaf = lit(LEAF, (back ? 0.62 : 0.85) + r() * 0.5); p.ellipse(at[0] + 1, at[1], 1.8, 1.2, leaf) }
      if (!back && r() < 0.2) { p.rect(at[0], at[1] + 1, 2, 2, hex('#7a2f6a')); p.set(at[0], at[1] + 1, hex('#d889c4')) }
      was = at
    }
  }
  return p.outline()
}

/** Fennel's brambles, the names of Fennel and the cousin, and a mark over Fennel's head by which one finds the way to the one and then to the other. */
export function first(): Show {
  let canes: THREE.Mesh[] = [], stirred = 0
  const card = (kit: Kit, p: Pixels) => {
    const g = kit.keep(new THREE.PlaneGeometry(p.w / PX, (p.h / PX) * TALL)), map = kit.keep(pixelated(p))
    g.translate(0, (p.h / PX) * TALL * 0.5 - 0.05, 0)
    const m = new THREE.Mesh(g, kit.keep(new THREE.MeshLambertMaterial({ map, alphaTest: 0.5, side: THREE.DoubleSide })))
    m.castShadow = true
    return m
  }
  return {
    name: 'first',
    load() { canes = [] },

    frame(sim, kit, clock) {
      const { brambles } = firstOf(sim), here = sim.area === sim.world
      if (here && brambles && !canes.length) {
        const up = groundAt(sim.area, brambles.x, brambles.y) * STEP
        canes = [card(kit, tangle(true)), card(kit, tangle(false))]
        canes[0].position.set(brambles.x, up, brambles.y - 0.22)
        canes[1].position.set(brambles.x, up, brambles.y + 0.3)
        kit.group.add(...canes)
      }
      // They shake when Fennel wriggles.
      if (Math.floor(clock / 1.7) !== stirred) stirred = Math.floor(clock / 1.7)
      const t = clock - stirred * 1.7
      for (const c of canes) { c.visible = !!brambles; c.rotation.z = t < 0.4 ? Math.sin(t * 40) * 0.035 * (1 - t / 0.4) : 0 }
    },

    happened(h, over) {
      if (h.kind !== 'snip') return
      over.burst(h.x, h.y, 34, LEAF, 3.4, 4.2, 7, 0.5)
      over.burst(h.x, h.y, 14, hex('#8a5545'), 3, 3.4, 6, 0.4)
      over.burst(h.x, h.y, 8, [255, 255, 255], 2, 4, 5, 0.6)
    },

    overlay(sim, over, view) {
      const { fennel: f, cousin, stage } = firstOf(sim), p = sim.player
      if (!stage || sim.encounter) return
      const { g } = over, { width: w, height: h } = over.canvas
      /** Writes the name of one of them, and says where over their head it is, and how far off they are. */
      const named = (a: Actor | null) => {
        const top = a && sim.actors.includes(a) ? view.project(a.x, a.y, heightOf(a.look) * a.size + 0.15 + a.z) : null, d = a ? Math.hypot(a.x - p.x, a.y - p.y) : 0
        if (top && sim.area === sim.world && d < 9 && sim.speech?.of !== a) { g.textAlign = 'center'; over.text(a!.name, top.x, top.y, 14, Math.min(0.95, 9 - d)) }
        return top && { top, d }
      }
      named(cousin)
      const at = named(f)
      if (!at || !['stuck', 'free', 'way'].includes(stage) || at.d < 3) return
      const { top, d } = at, speaking = sim.speech?.of === f
      // Off the screen, it stands at the edge and points the way.
      const edge = 46, seen = top.x > edge && top.x < w - edge && top.y > edge + 40 && top.y < h - edge
      const x = Math.max(edge, Math.min(w - edge, top.x)), y = Math.max(edge + 60, Math.min(h - edge, top.y))
      if (seen && speaking) return
      const bob = Math.sin(sim.time * 5) * 4, way = seen ? Math.PI / 2 : Math.atan2(top.y - y, top.x - x)
      arrow(g, x, seen ? y - 30 + bob : y, way, Math.min(1, (d - 3) / 2))
    },
  }
}

/** A fat little arrow, light with a dark edge. */
function arrow(g: CanvasRenderingContext2D, x: number, y: number, way: number, alpha: number) {
  g.save()
  g.translate(Math.round(x), Math.round(y))
  g.rotate(way)
  g.globalAlpha = alpha
  g.beginPath()
  for (const [u, v] of [[12, 0], [0, -11], [0, -5], [-10, -5], [-10, 5], [0, 5], [0, 11]]) g.lineTo(u, v)
  g.closePath()
  g.lineJoin = 'round'; g.lineWidth = 5; g.strokeStyle = '#1d1426'; g.stroke()
  g.fillStyle = GOLD; g.fill()
  g.restore()
}

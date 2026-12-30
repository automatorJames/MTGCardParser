import * as THREE from 'three'
import { heightOf } from '../../art/bestiary.ts'
import { Model } from '../../art/models.ts'
import { hex, lit, Pixels, type RGB } from '../../art/pixels.ts'
import type { Overlay } from '../../overlay.ts'
import { type Area, Ground, groundAt, GROWTH, Hurdle, SOLID } from '../../world/area.ts'
import { gloom } from '../../world/day.ts'
import { ANSWER, type Robbing } from '../../world/robbers/fight.ts'
import { FALLS, lookOf, type NightFind } from '../../world/robbers/finds.ts'
import { covers, type Shape } from '../../world/robbers/moves.ts'
import { type Sim, STEP } from '../../world/sim.ts'
import { gateOf } from '../../world/robbers/gates.ts'
import { LIT, type Night } from '../../world/systems/night.ts'
import { texture } from '../skins.ts'
import type { Kit } from '../insides/inside.ts'
import { shining } from '../three.ts'
import type { Show } from './show.ts'

// What is to be seen of the night: the ground a robber is about to strike and the blow that strikes it, both painted from the
// shapes the simulation asks (robbers/moves.ts), what they have hold of, what they say, what lies about and shines, the
// lanterns round the towns, and who is asleep.

/** How many blows can be shown at once, and across how many tiles, at sixteen pixels to a tile. */
const BLOWS = 3, ACROSS = 12, SIDE = ACROSS * 16
/** How many lanterns stand round a town, and how far out. */
const LANTERNS = 9, OUT = LIT - 1

const HEART = ['.##.##.', '#######', '#######', '.#####.', '..###..', '...#...']
const SACK = ['...##...', '..#..#..', '...##...', '..####..', '.######.', '########', '########', '.######.']

/** The pictures of what lies about. */
const PICTURES: Record<string, () => Pixels> = {
  star() {
    const p = new Pixels(17, 17), pts: [number, number][] = Array.from({ length: 10 }, (_, i) => { const a = -Math.PI / 2 + (i * Math.PI) / 5, r = i % 2 ? 3.4 : 7.6; return [8.5 + Math.cos(a) * r, 8.8 + Math.sin(a) * r] })
    p.poly(pts, (x, y) => (Math.hypot(x - 8, y - 8.5) < 2.6 ? [255, 255, 240] : y < 8 ? hex('#ffe98a') : hex('#ffcf4a')))
    return p.outline(0.35)
  },
  heart() { const p = new Pixels(11, 10); HEART.forEach((row, y) => [...row].forEach((c, x) => { if (c === '#') p.set(x + 2, y + 2, x < 3 && y < 2 ? hex('#ffb0a8') : y > 3 ? hex('#d63a54') : hex('#ff5c6c')) })); return p.outline() },
  flower() {
    const p = new Pixels(15, 19), stem = hex('#5a9a6a')
    p.line(7, 17, 7, 8, stem); p.line(7, 14, 3, 11, stem); p.line(7, 15, 11, 12, stem)
    for (let i = 0; i < 6; i++) { const a = (i * Math.PI) / 3; p.ellipse(7.5 + Math.cos(a) * 3.4, 6 + Math.sin(a) * 3, 2.2, 2, i % 2 ? hex('#e4f2ff') : hex('#bfdcff')) }
    p.ellipse(7.5, 6, 1.8, 1.7, hex('#fff2a8'))
    return p.outline()
  },
  sock() { const p = new Pixels(14, 14), a = hex('#d86a5a'), b = hex('#f4e6cc'); p.rect(4, 1, 5, 8, (_, y) => (Math.floor(y / 2) % 2 ? a : b)); p.ellipse(7.5, 10, 5, 2.8, (x) => (x > 9 ? b : a)); return p.outline() },
  key() { const p = new Pixels(15, 11), g = hex('#ffd05a'); p.ellipse(4, 5, 3.4, 3.4, g); p.ellipse(4, 5, 1.4, 1.4, hex('#3a2c48')); p.rect(7, 4, 7, 2, g); p.rect(10, 6, 1, 2, g); p.rect(12, 6, 2, 3, g); return p.outline() },
  paper() { const p = new Pixels(14, 13), w = hex('#f4ead2'); p.poly([[2, 2], [12, 1], [12, 11], [3, 12]], w); for (const y of [4, 6, 8]) p.line(4, y, 10, y - 0.6, hex('#8a7a86')); return p.outline() },
  bottle() { const p = new Pixels(11, 17), g = hex('#7ad0b8'); p.rect(4, 2, 3, 4, g); p.rect(4, 1, 3, 1, hex('#b0804a')); p.rect(2, 6, 7, 9, (x) => (x < 4 ? lit(g, 1.4) : g)); p.rect(4, 9, 3, 3, hex('#f4ead2')); return p.outline() },
  button() { const p = new Pixels(12, 12), g = hex('#e0a840'); p.ellipse(6, 6, 4.6, 4.6, (x, y) => (x + y < 9 ? lit(g, 1.4) : g)); for (const [x, y] of [[4, 5], [7, 5], [4, 7], [7, 7]]) p.set(x, y, hex('#4a3020')); return p.outline() },
  spoon() { const p = new Pixels(9, 17), g = hex('#d6e0f0'); p.ellipse(4.5, 4, 2.8, 3.4, (x) => (x < 4 ? [255, 255, 255] : g)); p.rect(4, 7, 1, 9, g); return p.outline() },
  // A pool of light on the ground, in rings of pixels.
  pool() { const p = new Pixels(48, 48); p.rect(0, 0, 48, 48, (x, y) => { const d = Math.hypot(x - 23.5, y - 23.5) / 23; return d < 0.38 || (d < 0.7 && (x + y) % 2 === 0) || (d < 1 && x % 2 === 0 && y % 2 === 0) ? [255, 226, 150] : null }); return p },
}

interface Lantern { x: number; y: number; it: THREE.Group; town: number }
/** Somebody looking out of the dark: where, how high and how wide the eyes stand, when they opened and until when, and in what color. */
interface Eyes { x: number; y: number; up: number; wide: number; since: number; until: number; color: string }
/** How many look at once, from how far off they do, and how near one may come before they shut. */
const EYES = { most: 5, from: 5, to: 10, shy: 3.6 }

export function night(): Show {
  const blows: { mesh: THREE.Mesh; map: THREE.CanvasTexture; pixels: Pixels; draw: CanvasRenderingContext2D }[] = []
  const pictures = new Map<string, THREE.Material>(), lying = new Map<number, { body: THREE.Mesh; pool: THREE.Mesh }>()
  let eyes: Eyes[] = [], blink = 0
  let lanterns: Lantern[] = [], clock = 0, card: THREE.BufferGeometry, flat: THREE.BufferGeometry
  /** When each robber last gave its sign, by the show's clock. */
  const signs = new Map<number, number>()
  /** Which pixels a shape covers. */
  const within = new Uint8Array(SIDE * SIDE)
  const mine = (sim: Sim) => sim.system<Night>('night')

  const picture = (name: string) => {
    let m = pictures.get(name)
    if (!m) pictures.set(name, (m = name === 'pool' ? new THREE.MeshBasicMaterial({ map: texture(PICTURES.pool().canvas()), transparent: true, opacity: 0.2, depthWrite: false, blending: THREE.AdditiveBlending }) : shining(new THREE.MeshBasicMaterial({ map: texture(PICTURES[name]().canvas()), alphaTest: 0.5, side: THREE.DoubleSide }), name === 'star' ? 0.8 : name === 'flower' || name === 'heart' ? 0.4 : 0.12)))
    return m
  }

  /** Paints what a robber is about to strike, or is striking, on the ground where it does. */
  const paint = (b: (typeof blows)[number], r: Robbing, area: Area) => {
    const { move, kind } = r, coming = r.doing === 'strike' && (r.t < move.lasts * 0.5 || !!move.leaps) && !move.strikes(Math.min(1, r.t / move.lasts), r.go), body = !coming && (r.doing === 'wind' || move.goes || move.leaps), at = body ? r.a : r.from, p = b.pixels, tint = hex(move.tint), at01 = r.doing === 'wind' ? Math.min(1, r.t / kind.move.windup) : r.t / move.lasts
    // Whole pixels of the ground, so that nothing swims as it moves.
    const ox = Math.round(at.x * 16) / 16, oy = Math.round(at.y * 16) / 16
    p.data.fill(0)
    const each = (s: Shape, ink: (d: number, way: number, x: number, y: number, edge: boolean) => RGB | null, alpha: (x: number, y: number) => number) => {
      const reach = s.far + (s.kind === 'ring' ? s.at ?? 0 : 0) + 0.1, lo = Math.max(1, Math.floor(SIDE / 2 - reach * 16)), hi = Math.min(SIDE - 1, Math.ceil(SIDE / 2 + reach * 16))
      const inside = (x: number, y: number) => within[y * SIDE + x] === 1
      within.fill(0)
      for (let y = lo; y < hi; y++) for (let x = lo; x < hi; x++) if (covers(s, r.way, (x + 0.5 - SIDE / 2) / 16 + ox - at.x, (y + 0.5 - SIDE / 2) / 16 + oy - at.y)) within[y * SIDE + x] = 1
      for (let y = lo; y < hi; y++) for (let x = lo; x < hi; x++) {
        if (!inside(x, y)) continue
        const u = (x + 0.5 - SIDE / 2) / 16, v = (y + 0.5 - SIDE / 2) / 16, c = ink(Math.hypot(u, v), Math.atan2(v, u), x, y, !inside(x + 1, y) || !inside(x - 1, y) || !inside(x, y + 1) || !inside(x, y - 1))
        if (c) p.set(x, y, c, alpha(x, y))
      }
    }
    if (r.doing === 'wind' || coming) {
      // It gathers from the robber outward; and just before the blow all of it lights up.
      const s = move.ground(r.go), sure = coming || r.t > kind.move.windup - ANSWER, far = coming || (s.kind === 'ring' && s.at) ? 99 : s.far * Math.min(1, at01 * 1.35)
      each(s, (d, _, x, y, edge) => (edge ? (sure ? [255, 250, 230] : tint) : d < far && (sure ? (x + y) % 2 === 0 : x % 2 === 0 && y % 2 === (x >> 1) % 2) ? tint : null), () => (sure ? 210 : 70 + 90 * at01))
    } else {
      const s = move.strikes(Math.min(1, at01), r.go)
      if (s) {
        const sweeps = s.kind === 'ring' && s.to - s.from < 1.2 && kind.key === 'hush', spin = kind.key === 'dennis' ? r.t * 15 : null
        each(s, (d, way, x, y, edge) => {
          let k = d / s.far
          if (sweeps) k = 1 - Math.abs(Math.atan2(Math.sin(r.way + (s as { to: number }).to - way), Math.cos(r.way + (s as { to: number }).to - way)))
          if (spin !== null) { const turn = ((((spin - way) % Math.PI) + Math.PI) % Math.PI) / Math.PI; k = 1 - turn; if (k < 0.45 && !edge && (x + y) % 2) return null }
          if (kind.key === 'lapel' && !edge && ((x * 7 + y * 13 + Math.floor(r.t * 20)) % 5) > 2) return null
          return k > 0.86 || edge ? [255, 252, 240] : k > 0.6 ? tint : (x + y) % 2 ? lit(tint, 0.72) : null
        }, () => 235)
      }
    }
    b.draw.putImageData(new ImageData(p.data, SIDE, SIDE), 0, 0)
    b.map.needsUpdate = true
    b.mesh.position.set(ox, groundAt(area, at.x, at.y) * STEP + 0.05, oy)
    b.mesh.visible = true
  }

  const shape = (over: Overlay, rows: readonly string[], x: number, y: number, s: number, fill: (c: number, r: number) => string) => {
    const { g } = over, w = rows[0].length * s, left = Math.round(x - w / 2), top = Math.round(y - rows.length * s)
    g.fillStyle = '#1d1426'
    rows.forEach((row, j) => [...row].forEach((c, i) => { if (c === '#') g.fillRect(left + i * s - s, top + j * s - s, s * 3, s * 3) }))
    rows.forEach((row, j) => [...row].forEach((c, i) => { if (c === '#') { g.fillStyle = fill(i, j); g.fillRect(left + i * s, top + j * s, s, s) } }))
  }
  const sack = (over: Overlay, x: number, y: number) => shape(over, SACK, x, y, 3, (i, j) => (j === 2 ? '#8a4a2a' : i < 3 ? '#ecc88a' : '#c89a5a'))
  /** The top of whoever it is, as it is drawn, and not of the hat it has thrown up. */
  const top = (r: Robbing) => Math.max(r.move.girth[2], heightOf(r.a.look) * 0.82) * r.a.size + r.a.z + 0.3

  /** A lantern on its post, with the pool of light at its foot. All of them are copies of one. */
  const lantern = (kit: Kit) => {
    const it = new THREE.Group(), m = new Model(), wood = hex('#6a4a34'), pool = new THREE.Mesh(flat, picture('pool'))
    m.box(-0.05, 0, -0.05, 0.1, 1.35, 0.1, wood); m.box(-0.05, 1.25, -0.05, 0.36, 0.08, 0.1, wood)
    m.box(0.15, 1.17, -0.1, 0.2, 0.04, 0.2, hex('#3a3038')); m.box(0.17, 0.92, -0.08, 0.16, 0.25, 0.16, [255, 222, 140], 'glow'); m.box(0.15, 0.88, -0.1, 0.2, 0.04, 0.2, hex('#3a3038'))
    kit.add(m, it)
    pool.position.y = 0.04
    pool.scale.setScalar(3)
    it.add(pool)
    return it
  }

  return {
    name: 'night',
    load(area, kit) {
      blows.length = 0
      lying.clear()
      lanterns = []
      eyes = []
      if (area.kind !== 'world') return
      flat = kit.keep(new THREE.PlaneGeometry(1, 1).rotateX(-Math.PI / 2))
      card = kit.keep(new THREE.PlaneGeometry(1, 1).translate(0, 0.5, 0))
      for (let i = 0; i < BLOWS; i++) {
        const pixels = new Pixels(SIDE, SIDE), map = kit.keep(new THREE.CanvasTexture(pixels.canvas()))
        map.colorSpace = THREE.SRGBColorSpace
        map.magFilter = map.minFilter = THREE.NearestFilter
        map.generateMipmaps = false
        const mesh = new THREE.Mesh(flat, kit.keep(new THREE.MeshBasicMaterial({ map, transparent: true, depthWrite: false })))
        mesh.scale.setScalar(ACROSS)
        mesh.visible = false
        kit.group.add(mesh)
        blows.push({ mesh, map, pixels, draw: (map.image as HTMLCanvasElement).getContext('2d')! })
      }
      const one = lantern(kit)
      for (const s of area.sites) {
        if (s.kind !== 'town') continue
        for (let i = 0; i < LANTERNS; i++) {
          const spot = [0, 0.12, -0.12, 0.24, -0.24].flatMap(off => [OUT, OUT - 1].map(far => { const w = (i / LANTERNS) * Math.PI * 2 + 0.3 + off; return { x: Math.floor(s.x + Math.cos(w) * far) + 0.5, y: Math.floor(s.y + Math.sin(w) * far) + 0.5 } }))
            .find(({ x, y }) => { const k = Math.floor(y) * area.w + Math.floor(x); return x > 1 && y > 1 && x < area.w - 1 && y < area.h - 1 && !area.blocked[k] && area.hurdle[k] === Hurdle.None && area.ground[k] === Ground.Natural })
          if (!spot) continue
          const it = one.clone()
          it.position.set(spot.x, groundAt(area, spot.x, spot.y) * STEP, spot.y)
          lanterns.push({ ...spot, it, town: s.id })
        }
      }
    },
    lamps(sim) {
      const p = sim.player, n = mine(sim), near = (o: Lantern) => Math.abs(o.x - p.x) + Math.abs(o.y - p.y) < 20 && gateOf(sim, { id: o.town }) !== 'shut'
      return [...lanterns.filter(near), ...n.finds.filter(f => (f.kind === 'star' && f.age > FALLS) || f.kind === 'flower'), ...n.robbers.filter(r => r.doing !== 'lurk' && !(r.kind.key === 'wick' && r.doing === 'wind')).map(r => r.a)]
    },
    frame(sim, kit, now) {
      clock = now
      if (sim.area !== sim.world) return
      const n = mine(sim), p = sim.player, dark = gloom(sim.hour) > 0.1
      for (const l of lanterns) {
        const near = dark && Math.abs(l.x - p.x) < 34 && Math.abs(l.y - p.y) < 34 && gateOf(sim, { id: l.town }) !== 'shut'
        // There are hundreds, and those that merely can't be seen would still be gone through in every frame.
        if (near !== (l.it.parent !== null)) { if (near) kit.group.add(l.it); else l.it.removeFromParent() }
      }
      watching(sim, n, now)
      let i = 0
      for (const b of blows) b.mesh.visible = false
      for (const r of n.robbers) if ((r.doing === 'wind' || r.doing === 'strike') && i < BLOWS) paint(blows[i++], r, sim.area)
      const there = new Set<number>()
      for (const f of n.finds) {
        there.add(f.id)
        let o = lying.get(f.id)
        if (!o) {
          const name = f.kind === 'odd' ? lookOf(f.what) : f.kind, { w, h } = PICTURES[name]()
          o = { body: new THREE.Mesh(card, picture(name)), pool: new THREE.Mesh(flat, picture('pool')) }
          o.body.scale.set(w / 16, (h / 16) * 1.15, 1)
          kit.group.add(o.body, o.pool)
          lying.set(f.id, o)
        }
        place(o, f, sim)
      }
      for (const [id, o] of lying) if (!there.has(id)) { kit.group.remove(o.body, o.pool); lying.delete(id) }
    },
    happened(h, over, sim) {
      const p = sim.player
      if (h.kind === 'glint') signs.set(h.actor.id, clock)
      if (h.kind === 'ouch') { over.burst(h.x, h.y, 12, hex('#ffd34a'), 3.2, 4.5, 6, 0.8); over.burst(h.x, h.y, 8, [255, 255, 255], 3.6, 2.5, 5, 0.8) }
      if (h.kind === 'back') { for (let i = 0; i < 14; i++) over.burst(h.x + (p.x - h.x) * (i / 13), h.y + (p.y - h.y) * (i / 13), 2, hex('#ffd34a'), 0.7, 3 + i * 0.1, 6, 0.6) }
      if (h.kind === 'flung') over.burst(h.x, h.y, 14, hex('#ffe08a'), 4.4, 3, 6, 0.7)
      if (h.kind === 'dizzy') over.burst(h.x, h.y, 8, [255, 246, 225], 2, 1.4, 6)
      if (h.kind === 'beaten') { over.burst(h.x, h.y, 22, hex('#ffd34a'), 2.6, 6, 6, 0.5); over.burst(h.x, h.y, 10, [255, 255, 255], 2, 5, 5, 0.5) }
      if (h.kind === 'pant') over.burst(h.x, h.y, 3, [244, 244, 250], 0.8, 1, 6, 1.2)
      if (h.kind === 'starland') { over.burst(h.x, h.y, 30, hex('#ffe98a'), 3.4, 4, 6); over.burst(h.x, h.y, 12, [255, 255, 255], 2, 6, 5) }
      if (h.kind.startsWith('found-')) over.burst(h.x, h.y, 18, h.kind === 'found-heart' ? hex('#ff8fa8') : hex('#ffe98a'), 1.6, 4.5, 5, 0.4)
      if (h.kind === 'strike' && sim.system<Night>('night').robbers.find(r => r.a === h.actor)?.kind.key === 'underwoods') over.burst(h.x, h.y, 10, [255, 246, 225], 2.4, 1, 6)
    },
    overlay(sim, over, view) {
      const n = mine(sim), { g } = over, p = sim.player, wide = over.canvas.width, high = over.canvas.height
      if (sim.area === sim.world) for (const e of eyes) {
        const at = view.project(e.x, e.y, e.up), t = clock - e.since
        if (!at || t < 0) continue
        // They open, blink now and then, and shut for good.
        const open = Math.min(1, t * 3, (e.until - clock) * 5) * ((t * 1.3 + e.wide * 9) % 3.1 < 0.14 ? 0.1 : 1), tall = Math.max(1, Math.round(5 * open))
        if (open <= 0) continue
        g.fillStyle = e.color
        for (const d of [-1, 1]) { g.globalAlpha = 0.22; g.fillRect(Math.round(at.x + d * e.wide) - 5, Math.round(at.y) - tall / 2 - 3, 10, tall + 6); g.globalAlpha = 0.95; g.fillRect(Math.round(at.x + d * e.wide) - 2, Math.round(at.y - tall / 2), 5, tall) }
        g.globalAlpha = 1
      }
      // Who is asleep.
      if (sim.area === sim.world) for (const a of sim.actors) {
        if (a.stun > 0 || Math.abs(a.x - p.x) + Math.abs(a.y - p.y) > 15 || !n.sleeps(a)) continue
        for (let i = 0; i < 2; i++) {
          const t = (clock * 0.42 + a.id * 0.37 + i * 0.5) % 1, at = view.project(a.x + 0.25 + t * 0.35, a.y, (a.mood === 'hidden' ? 0.8 : (a.traits?.girth[2] ?? 1.6) * a.size) + t * 0.75)
          if (at) over.text('z', at.x, at.y, 13 + t * 8, Math.sin(t * Math.PI) * 0.8, '#cfdcff')
        }
      }
      for (const r of n.robbers) {
        const { a, kind } = r, d = Math.hypot(a.x - p.x, a.y - p.y), at = view.project(a.x, a.y, top(r)), thief = r.doing === 'thief'
        if (!at || r.doing === 'lurk') continue
        const off = at.x < 20 || at.y < 20 || at.x > wide - 20 || at.y > high - 20
        if (thief && off) {
          // Off the picture, one still sees which way it went.
          const x = Math.max(34, Math.min(wide - 34, at.x)), y = Math.max(96, Math.min(high - 40, at.y))
          sack(over, x, y + Math.sin(clock * 9) * 3)
          continue
        }
        // Of steel while blows glance off it.
        if (d < 9 && r.doing !== 'leave') for (let i = 0; i < kind.hearts; i++) shape(over, HEART, at.x + (i - (kind.hearts - 1) / 2) * 19, at.y, 2, (x, y) => (i >= r.hearts ? '#4a3b56' : a.traits!.poise === 1 ? (y > 3 ? '#7d8aa6' : x < 3 && y < 2 ? '#ffffff' : '#b9c6de') : y > 3 ? '#c02a48' : x < 3 && y < 2 ? '#ff9a98' : '#ef4a5c'))
        if (r.loot || r.asked) {
          const y = at.y - 20 + Math.sin(clock * 11) * 3
          sack(over, at.x, y)
          if (r.loot) over.text(r.loot.card ?? `${r.loot.coins} ${r.loot.coins === 1 ? 'coin' : 'coins'}`, at.x, y - 32, 14, 1, '#ffe08a')
        }
        // Its star's line, from the rod to wherever the star has got to.
        if (kind.key === 'otherMoon' && r.doing === 'strike') {
          const t = r.t / r.move.lasts, far = t < 0.6 ? 0.4 + 4.6 * (t / 0.6) : 5 * (1 - (t - 0.6) / 0.4), c = Math.cos(r.way), s = Math.sin(r.way), from = view.project(a.x + c * 0.9, a.y + s * 0.3, 2.2), to = view.project(r.from.x + c * far, r.from.y + s * far, 0.25)
          if (from && to) {
            g.strokeStyle = 'rgba(255,255,255,.85)'; g.lineWidth = 2; g.beginPath(); g.moveTo(from.x, from.y); g.quadraticCurveTo((from.x + to.x) / 2, Math.min(from.y, to.y) - 30, to.x, to.y); g.stroke()
            star(g, to.x, to.y, 13, '#fff3b0')
          }
        }
        // The ember that goes round the player.
        if (kind.key === 'wick' && r.doing === 'wind') { const e = view.project(a.x, a.y, 1.15); if (e) { g.fillStyle = 'rgba(255,90,40,.35)'; g.fillRect(e.x - 10, e.y - 10, 20, 20); g.fillStyle = '#ff7a3a'; g.fillRect(e.x - 5, e.y - 5, 10, 10); g.fillStyle = '#ffe08a'; g.fillRect(e.x - 2, e.y - 2, 4, 4) } }
        const since = clock - (signs.get(a.id) ?? -9)
        if (since < 0.26 && r.doing === 'wind') { const q = view.project(a.x, a.y, r.move.girth[2] * a.size * 0.72); if (q) star(g, q.x, q.y, Math.sin((since / 0.26) * Math.PI) * 34, '#ffffff') }
      }
      for (const w of n.words) {
        const it = n.robbers.find(r => r.a === w.a), up = it ? top(it) + (it.loot || it.asked ? 1.35 : 0.45) : (heightOf(w.a.look) * w.a.size) + 0.3, at = view.project(w.x, w.y, up)
        if (at) say(over, it ? w.who : null, w.text, at.x, at.y, Math.min(1, w.left * 3, (w.long - w.left) * 8))
      }
    },
  }

  /** Has somebody look out of a wood or a thicket now and then, who is gone as one comes near. There is nobody there: it is only for show. */
  function watching(sim: Sim, n: Night, now: number) {
    const p = sim.player, a = sim.area, deep = gloom(sim.hour) > 0.9
    for (const e of eyes) if (!deep || Math.hypot(e.x - p.x, e.y - p.y) < EYES.shy) e.until = Math.min(e.until, now + 0.2)
    eyes = eyes.filter(e => e.until > now)
    if (!deep || now < blink || eyes.length >= EYES.most) return
    blink = now + 0.12
    const w = Math.random() * Math.PI * 2, far = EYES.from + Math.random() * (EYES.to - EYES.from), x = Math.floor(p.x + Math.cos(w) * far), y = Math.floor(p.y + Math.sin(w) * far * 0.8), k = y * a.w + x
    if (x < 1 || y < 1 || x >= a.w - 1 || y >= a.h - 1 || !(a.blocked[k] === SOLID || a.blocked[k] === GROWTH || a.hurdle[k] === Hurdle.Low) || a.sites.some(s => Math.hypot(s.x - x, s.y - y) < 4) || n.safe(sim, x, y)) return
    eyes.push({ x: x + 0.5, y: y + 0.95, up: 0.4 + Math.random() * 0.5, wide: 5 + Math.random() * 3, since: now, until: now + 3 + Math.random() * 6, color: ['#ffd84a', '#ffb03a', '#ff5a3a', '#b8ff6a'][Math.floor(Math.random() * 4)] })
  }

  function place(o: { body: THREE.Mesh; pool: THREE.Mesh }, f: NightFind, sim: Sim) {
    const ground = groundAt(sim.area, f.x, f.y) * STEP, falling = f.kind === 'star' && f.age < FALLS, left = falling ? 1 - f.age / FALLS : 0
    o.body.position.set(f.x + left * 7, ground + (falling ? left * 12 : f.kind === 'flower' || f.kind === 'odd' ? 0 : 0.12 + Math.sin(clock * 3 + f.id) * 0.07) + (f.kind === 'heart' && f.age < 0.5 ? Math.sin(f.age * 2 * Math.PI) * 0.8 : 0), f.y)
    o.body.rotation.z = falling ? clock * 9 : f.kind === 'star' ? Math.sin(clock * 1.7) * 0.15 : 0
    // A heart goes out like a lamp, and says so first.
    o.body.visible = !(f.kind === 'heart' && f.age > 11 && Math.floor(f.age * 7) % 2)
    o.pool.visible = o.body.visible
    o.pool.position.set(f.x, ground + 0.035, f.y)
    o.pool.scale.setScalar((f.kind === 'star' ? 3.4 - left * 2.4 : f.kind === 'odd' ? 1.3 : 1.9) * (1 + Math.sin(clock * 2.3 + f.id) * 0.05))
  }
}

/** Four points of light. */
function star(g: CanvasRenderingContext2D, x: number, y: number, r: number, color: string) {
  g.fillStyle = color
  g.beginPath()
  for (let i = 0; i < 8; i++) { const a = (i * Math.PI) / 4, k = i % 2 ? r * 0.18 : r; g.lineTo(x + Math.cos(a) * k, y + Math.sin(a) * k) }
  g.closePath()
  g.fill()
}

/** Something said, in at most a few short lines over whoever says it, with their name over that. It stays on the screen. */
function say(over: Overlay, who: string | null, text: string, x: number, y: number, alpha: number) {
  const { g } = over
  g.font = '700 17px Georgia, serif'
  const lines = ['']
  for (const word of text.split(' ')) { const longer = lines.at(-1) ? `${lines.at(-1)} ${word}` : word; if (g.measureText(longer).width > 250) lines.push(word); else lines[lines.length - 1] = longer }
  const half = Math.max(...lines.map(l => g.measureText(l).width)) / 2 + 8
  x = Math.max(half, Math.min(over.canvas.width - half, x))
  y = Math.max(90 + lines.length * 20, y)
  lines.forEach((l, i) => over.text(l, x, y - (lines.length - 1 - i) * 20, 17, alpha))
  if (who) over.text(who, x, y - lines.length * 20, 14, alpha, '#ffe08a')
}

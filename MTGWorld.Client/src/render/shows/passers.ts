import { CANDLES, PLUMES, STAG } from '../../art/marvels/small.ts'
import { hex, type RGB } from '../../art/pixels.ts'
import type { Sim } from '../../world/sim.ts'
import { SURFACE } from '../../world/sim/types.ts'
import { type Passer, passersOn } from '../../world/systems/passers.ts'
import { landAt } from '../../world/systems/touches.ts'
import { Flock } from '../flock.ts'
import type { Show } from './show.ts'

const FLAME: RGB = [255, 214, 120], CYAN: RGB = [150, 255, 236], GOLD: RGB = [255, 215, 106], WHITE: RGB = [255, 255, 255]
/** How many beads there are to each of the bird's five feathers, and how far each is from the last. */
const BEADS = 15, APART = 0.115
interface Bead { x: number; y: number; z: number }

/** Those who pass by. */
export function passers(): Show {
  let flock: Flock | null = null, tail: Bead[][] = [], of: Passer | null = null, spread = 0
  const hidden = (o: Passer, i: number) => o.age - o.each[i] < 1.9

  /** Five long feathers, each a chain that is drawn along behind, hangs when the bird sits, and stands up in a fan when it means to be looked at. */
  const plumes = (o: Passer, dt: number, clock: number, floor: number, left: boolean) => {
    const sits = o.doing === 'sit' || o.doing === 'fan', at = { x: o.x + (sits ? (left ? 0.36 : -0.36) : -o.vx * 0.05), y: o.y - (sits ? 0.02 : o.vy * 0.05), z: o.z + (sits ? 0.32 : -0.05) }
    spread += ((o.doing === 'fan' ? 1 : 0) - spread) * Math.min(1, dt * 3.2)
    if (!tail.length || Math.hypot(tail[0][0].x - at.x, tail[0][0].y - at.y) > 3) tail = PLUMES.map((_, n) => Array.from({ length: BEADS }, (_, i) => ({ x: at.x + (n - 2) * 0.03 * i, y: at.y + i * APART, z: at.z })))
    tail.forEach((chain, n) => {
      const side = n - 2
      chain.forEach((b, i) => {
        if (!i) { b.x = at.x + side * 0.035; b.y = at.y; b.z = at.z; return }
        const u = i / BEADS, before = chain[i - 1]
        if (sits) {
          // Down over the edge of what it sits on, or up and out, the outermost lowest.
          const a = Math.PI / 2 + side * -0.42 + Math.sin(clock * 1.6 + n + u * 3) * 0.05 * u, long = u * BEADS * APART
          const fan = { x: at.x + Math.cos(a) * long * 1.02, y: at.y - 0.06 - u * 0.05, z: at.z + Math.sin(a) * long * 0.98 - u * u * Math.abs(side) * 0.16 }
          const hang = { x: at.x + (left ? 1 : -1) * long * (0.6 + side * 0.06), y: at.y + side * 0.05 * u * 4, z: Math.max(floor + 0.04 + i * 0.002, at.z - long * 0.75 + Math.sin(clock * 1.2 + n) * 0.03 * u) }
          const k = Math.min(1, dt * (5 - u * 2))
          b.x += (hang.x + (fan.x - hang.x) * spread - b.x) * k; b.y += (hang.y + (fan.y - hang.y) * spread - b.y) * k; b.z += (hang.z + (fan.z - hang.z) * spread - b.z) * k
          return
        }
        // Each bead is held at its distance from the one before, and waves the more the further out it is.
        const wave = Math.sin(clock * 5.5 - i * 0.55 + n * 0.9) * 0.55 * u, fast = Math.hypot(o.vx, o.vy) || 1
        b.x += (-o.vy / fast) * (wave + side * 0.22) * dt; b.y += (o.vx / fast) * (wave + side * 0.22) * dt; b.z += (Math.cos(clock * 4.2 - i * 0.5 + n) * 0.45 * u - 0.25) * dt
        const u1 = b.x - before.x, v1 = b.y - before.y, w1 = b.z - before.z, d = Math.hypot(u1, v1, w1) || 1
        b.x = before.x + (u1 / d) * APART; b.y = before.y + (v1 / d) * APART; b.z = before.z + (w1 / d) * APART
      })
    })
  }

  const draw = (f: Flock, sim: Sim, o: Passer, clock: number, dt: number) => {
    const floor = landAt(sim.world, o.x, o.y), left = o.vx < -0.02, small = Math.min(1, o.age * 2)
    switch (o.key) {
      case 'bird': {
        const sits = o.doing === 'sit' || o.doing === 'fan', facing = sits ? sim.player.x < o.x : left, across = Math.abs(o.vx) > Math.abs(o.vy) * 0.9
        plumes(o, dt, clock, floor, facing)
        const beat = o.doing === 'off' ? 15 : o.vy > -3.5 ? 11 : 7, wing = Math.floor(clock * beat) % 4, body = sits ? `bird/sit${o.doing === 'fan' ? (o.since < 4.6 && Math.floor(o.since * 2.4) % 2 === 0 ? 2 : 1) : Math.sin(clock * 0.9) > 0.3 ? 1 : 0}` : across ? `bird/side${wing}` : `bird/back${wing}`
        tail.forEach((chain, n) => chain.forEach((b, i) => {
          const end = i === BEADS - 1, c = PLUMES[n]
          f.put(end ? 'eye' : 'bead', b.x, b.z, b.y - (sits ? 0.05 : 0) + n * 0.002, { tint: c, size: end ? 1.05 : 0.95 - (i / BEADS) * 0.35, middle: true, glow: end ? 0.35 : 0.12 })
          if (i % 2 === 0) { const low = landAt(sim.world, b.x, b.y); f.shade('disc', b.x, low, b.y, 0.26, { size: end ? 0.32 : 0.2 }) }
        }))
        f.put(body, o.x, o.z, o.y + (sits ? 0.02 : 0.03), { left: facing, middle: !sits })
        // Its shadow is the bird itself, larger the higher it is.
        f.shade(sits ? 'disc' : `bird/back${wing}`, o.x, floor, o.y, sits ? 0.3 : 0.36, { size: sits ? 0.7 : 1.05 + (o.z - floor) * 0.05, roll: sits ? 0 : Math.atan2(-o.vy, o.vx) - Math.PI / 2 })
        break
      }
      case 'stag': {
        const looks = o.doing === 'look', step = o.doing === 'bolt' ? Math.floor(clock * 13) % 4 : Math.floor(o.age * 3.4) % 4, facing = o.to.x < o.x, spring = o.doing === 'bolt' ? Math.abs(Math.sin(o.since * 9)) * 0.35 : 0, seen = Math.min(1, o.age / 1.2)
        f.put(looks ? 'stag/look' : `stag/${step}`, o.x, floor + spring, o.y, { left: facing, size: 0.9 })
        f.shade('disc', o.x, floor, o.y, 0.34, { size: 0.75, wide: 2.4 })
        CANDLES.forEach(([u, v], i) => {
          // When it runs they go out, one after another.
          if (o.doing === 'bolt' && o.since > 0.18 + i * 0.13) { if (o.since < 0.9 + i * 0.13) f.put('bead', o.x + ((facing ? -1 : 1) * (u - STAG.w / 2)) / 17.8 - o.vx * 0.08, floor + spring + (STAG.h - v) / 17.8 + 0.1 + (o.since - 0.18 - i * 0.13) * 0.5, o.y, { tint: [150, 140, 160], size: 0.6 }); return }
          f.put(`flame/${Math.floor(clock * 9 + i * 1.7) % 2}`, o.x + ((facing ? -1 : 1) * (u + 0.5 - STAG.w / 2)) / 17.8, floor + spring + (STAG.h - v) / 17.8 - 0.02, o.y + 0.02, { glow: 0.95 * seen, tint: FLAME, size: 0.8 + Math.sin(clock * 11 + i * 2) * 0.08, left: i % 2 === 0 })
        })
        break
      }
      case 'dragon': {
        const name = o.doing === 'sleep' ? `dragon/${Math.sin(o.age * 1.85) > 0 ? 1 : 0}` : o.doing === 'wake' ? 'dragon/up' : `dragon/fly${Math.floor(clock * 11) % 2}`, facing = o.doing === 'off' ? left : o.doing === 'wake' ? sim.player.x < o.x : o.v < 0.5
        f.put(name, o.x, o.doing === 'off' ? o.z : floor, o.y, { left: facing })
        f.shade('disc', o.x, floor, o.y, 0.32, { size: 0.5, wide: 2 })
        if (o.doing === 'sleep' && Math.sin(clock * 1.3) > 0.9) f.put('bead', o.x + (facing ? 0.16 : -0.16), floor + 0.1, o.y + 0.04, { tint: GOLD, glow: 0.9, size: 0.9, middle: true })
        break
      }
      case 'snails': {
        const u = o.to.x - o.x, v = o.to.y - o.y, d = Math.hypot(u, v) || 1
        for (let i = 0; i < 6; i++) {
          const x = o.x - (u / d) * i * 0.62, y = o.y - (v / d) * i * 0.62, low = landAt(sim.world, x, y)
          f.put(`carrier${i % 3}/${hidden(o, i) ? 2 : Math.floor(o.age * 1.6 + i * 0.7) % 2}`, x, low, y, { left: u < 0 })
          f.shade('disc', x, low, y, 0.3, { size: 0.36, wide: 2 })
          // The last of them carries the light.
          if (i === 5) f.put('bead', x + (u < 0 ? 0.38 : -0.38), low + 0.4 + Math.sin(clock * 2) * 0.02, y + 0.03, { tint: GOLD, glow: 0.8, size: 1.1, middle: true })
        }
        break
      }
      case 'plane': {
        const lies = o.doing === 'lie', bank = Math.sin(o.age * 2.2)
        f.put(lies ? 'plane/lie' : `plane/${bank > 0.4 ? 2 : bank < -0.4 ? 1 : 0}`, o.x, o.z, o.y, { left: !lies && left, roll: lies ? 0 : bank * 0.16, middle: !lies })
        f.shade('plane/1', o.x, floor, o.y, 0.3, { left })
        break
      }
      case 'whale': {
        const t = o.since, tails = o.doing === 'tail', cut = o.doing === 'up' ? 1 - Math.min(1, t / 1.5) ** 0.7 : tails ? 0 : 0.12 + Math.sin(o.age * 1.1) * 0.06
        if (!tails) f.put(`whale/${Math.sin(o.age * 1.7) > 0.93 ? 1 : 0}`, o.x, SURFACE - 0.02, o.y, { cut: Math.min(0.97, cut), size: 1.15 })
        else {
          const u = t / 3.4, down = u < 0.18 ? 1 - u / 0.18 : u > 0.6 ? Math.min(1, (u - 0.6) / 0.32) : 0
          if (u < 0.35) f.put('whale/0', o.x, SURFACE - 0.02, o.y - 0.1, { cut: Math.min(0.97, 0.2 + u * 2.3), size: 1.15 })
          if (down < 0.97) f.put(`fluke/${u < 0.3 ? 2 : u < 0.5 ? 1 : 0}`, o.x - 1.9, SURFACE - 0.02, o.y, { cut: Math.max(0, down), size: 1.05 })
        }
        // What it blows stands up as a small tree of spray and falls apart.
        if (o.doing === 'blow') for (let i = 0; i < 26; i++) {
          const born = (i / 26) * 0.9, a = t - born
          if (a < 0 || a > 1.4) continue
          const side = Math.sin(i * 12.9) * 0.62
          f.put('bead', o.x + 0.75 + side * a, SURFACE + 0.9 + a * (3.2 + Math.cos(i * 7.7) * 0.5) - a * a * 2.5, o.y + 0.02, { size: 1.1 + a * 0.8, glow: 0.12, tint: [236, 248, 255], middle: true })
        }
        break
      }
      case 'wisp': {
        const out = o.doing === 'out', bob = Math.sin(clock * 2.1) * 0.09, big = out ? 1 + o.since * 0.5 : small
        for (let i = 0; i < 6; i++) { const t = (clock * 0.7 + i / 6) % 1; f.put('bead', o.x - o.vx * t * 0.5 + Math.sin(i * 5 + clock) * 0.12, o.z + 0.75 + bob + t * 0.7, o.y - o.vy * t * 0.5 - 0.02, { tint: CYAN, glow: 0.8, size: 0.9 * (1 - t), middle: true }) }
        if (!out || Math.floor(o.since * 16) % 2) f.put(`wisp/${out ? 2 : Math.floor(clock * 6) % 2}`, o.x, o.z + 0.42 + bob, o.y, { glow: 0.85, size: big, left })
        break
      }
      case 'balloon': {
        const waves = o.doing === 'by' ? 0 : (o.doing === 'both' ? 3 : 1) + (Math.floor(o.since * 5) % 2)
        f.put(`balloon/${waves}`, o.x, o.z - 1.2, o.y, { size: 1.1, roll: Math.sin(clock * 0.8) * 0.025 })
        f.shade('disc', o.x, floor, o.y, 0.3, { size: 2.3, wide: 1.05 })
        break
      }
    }
  }

  return {
    name: 'passers',
    load(area, kit) { flock = area.region.length > 40000 ? new Flock(kit, 200, 70) : null; tail = []; of = null },
    frame(sim, _kit, clock, dt) {
      if (!flock) return
      const me = passersOn(sim)
      if (sim.area === sim.world) {
        if (me.now !== of) { of = me.now; tail = []; spread = 0 }
        if (me.now) draw(flock, sim, me.now, clock, dt)
        const f = me.feather
        if (f) {
          const low = landAt(sim.world, f.x, f.y), lies = f.z < low + 0.06
          flock.put('feather', f.x, f.z + (lies ? 0.06 + Math.sin(clock * 2) * 0.03 : 0), f.y, { tint: PLUMES[f.color], size: 1.15, roll: lies ? 0.5 : Math.sin(f.age * 2.1) * 0.9, glow: 0.3 + (Math.sin(clock * 3) > 0.8 ? 0.4 : 0) })
          flock.shade('disc', f.x, low, f.y, 0.24, { size: 0.3 })
        }
      }
      flock.done()
    },
    lamps(sim) {
      const o = sim.area === sim.world ? passersOn(sim).now : null
      return o && ((o.key === 'stag' && o.doing !== 'bolt') || o.key === 'wisp') ? [{ x: o.x, y: o.y + 0.2 }] : []
    },
    happened(h, over) {
      const cry = (text: string, up: number, size = 18, color = '#fff1c9') => over.cry(text, h.x, h.y, { up, size, color })
      if (h.kind === 'trill') cry('♪', 5.4, 24, '#ffe9a8')
      if (h.kind === 'mine') cry('Mine!', 0.9, 17, '#ffd76a')
      if (h.kind === 'hallo') cry(h.force ? 'Hallooo!' : 'Hallo!', 5, 20)
      if (h.kind === 'wingbeat') over.burst(h.x, h.y, 8, hex('#ffd76a'), 1.6, 2.4, 4, 0.5)
      if (h.kind === 'feather-found') over.burst(h.x, h.y, 16, PLUMES[h.force] ?? WHITE, 1.7, 3, 5, 0.4)
      if (h.kind === 'blows') { over.ripple(h.x, h.y, 2.2); over.ripple(h.x + 0.6, h.y, 1.4) }
      if (h.kind === 'fluke') over.ripple(h.x - 1.9, h.y, 2)
      if (h.kind === 'here') over.burst(h.x, h.y, 14, hex('#b8fff0'), 1.4, 3, 4, 0.8)
    },
  }
}

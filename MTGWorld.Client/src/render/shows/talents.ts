import * as THREE from 'three'
import { frameOf, heightOf, paintBeast } from '../../art/bestiary.ts'
import { hex } from '../../art/pixels.ts'
import { groundAt, wetAt } from '../../world/area.ts'
import { prowls } from '../../world/mobs.ts'
import { STEP, SURFACE } from '../../world/sim/types.ts'
import { companyOn } from '../../world/systems/company.ts'
import { FLAT, RISES, talentsOn } from '../../world/systems/talents.ts'
import { texture } from '../skins.ts'
import type { Show } from './show.ts'

type Spot = { x: number; y: number } | null | false

/** A thread between two spots of the screen that hangs by so much, or waves about if it is given a time. */
function thread(g: CanvasRenderingContext2D, a: Spot, b: Spot, color: string, wide: number, sag: number, waves?: number) {
  if (!a || !b) return
  for (const [w, c] of [[wide + 2, 'rgba(28,18,40,.55)'], [wide, color]] as const) {
    g.strokeStyle = c; g.lineWidth = w
    g.beginPath()
    for (let i = 0; i <= 12; i++) {
      const t = i / 12, x = a.x + (b.x - a.x) * t, y = a.y + (b.y - a.y) * t + Math.sin(t * Math.PI) * sag + (waves === undefined ? 0 : Math.sin(t * 9 - waves * 9) * 5 * Math.sin(t * Math.PI))
      if (i) g.lineTo(x, y); else g.moveTo(x, y)
    }
    g.stroke()
  }
}
/** Something soft and round, brightest in the middle. */
function glow(g: CanvasRenderingContext2D, at: Spot, r: number, rgb: string, alpha: number, squat = 1) {
  if (!at) return
  g.save()
  g.translate(at.x, at.y); g.scale(1, squat)
  const s = g.createRadialGradient(0, 0, 0, 0, 0, r)
  s.addColorStop(0, `rgba(${rgb},${alpha})`); s.addColorStop(0.45, `rgba(${rgb},${alpha * 0.45})`); s.addColorStop(1, `rgba(${rgb},0)`)
  g.fillStyle = s
  g.fillRect(-r, -r, r * 2, r * 2)
  g.restore()
}

/** What there is to be seen of what the small one is good at: its thread, its ribbons, its lamp and its fog. */
export function talents(): Show {
  let clock = 0, sent = 0, big: { look: string; mesh: THREE.Mesh; at: number } | null = null
  return {
    name: 'talents',
    load() { big = null },
    lamps(sim) { const { pet } = companyOn(sim); return talentsOn(sim).of === 'light' && pet ? [{ x: pet.x, y: pet.y }] : [] },
    frame(sim, kit, _, dt) {
      if (sim.area !== sim.world) return
      const me = talentsOn(sim), { pet } = companyOn(sim), on = me.of === 'awe' && me.shadow < 2.2 && pet
      if (on && big?.look !== pet.look) {
        if (big) kit.group.remove(big.mesh)
        const f = frameOf(pet.look), px = (1.15 / 16) * f.k * 1.25, map = kit.keep(texture(paintBeast(pet.look, 'front', 0).shadow().canvas()))
        const mesh = new THREE.Mesh(kit.keep(new THREE.PlaneGeometry(f.w * px, f.h * px).translate(0, (f.h * px) / 2, 0)), kit.keep(new THREE.MeshBasicMaterial({ map, color: 0x2a1640, transparent: true, opacity: 0, depthWrite: false, side: THREE.DoubleSide })))
        mesh.rotation.x = -0.25
        kit.group.add(mesh)
        big = { look: pet.look, mesh, at: 0 }
      }
      if (!big) return
      big.at = Math.max(0, Math.min(1, big.at + (on ? dt * 3 : -dt * 2)))
      big.mesh.visible = big.at > 0 && !!pet
      if (!pet) return
      // It comes up out of the ground behind the small one, and sways as a shadow by a fire does.
      big.mesh.position.set(pet.x + Math.sin(clock * 5) * 0.04, groundAt(sim.area, pet.x, pet.y) * STEP - kit.group.position.y, pet.y - 0.45)
      big.mesh.scale.set(1, Math.max(0.02, 1 - (1 - big.at) ** 2), 1)
      ;(big.mesh.material as THREE.MeshBasicMaterial).opacity = 0.8 * big.at
    },
    happened(h, over, sim) {
      if (h.kind === 'bowl') { over.burst(h.x, h.y, 16, hex('#7fae4a'), 3, 3.4, 6, 0.4); over.burst(h.x, h.y, 6, hex('#5c4630'), 2.2, 2.4, 5, 0.2) }
      if (h.kind === 'wriggle' && talentsOn(sim).of === 'woods') over.burst(h.x, h.y, 5, hex('#8fc05a'), 1.2, 1.6, 4, 1.3)
      if (h.kind === 'eep') over.cry('eep', h.x, h.y, { up: 1.1, size: 17, color: '#e8dcff' })
      if (h.kind === 'loom') over.burst(h.x, h.y, 12, hex('#3a2352'), 2.4, 1.2, 6)
      if (h.kind === 'climb') over.burst(h.x, h.y, 4, hex('#f2eee2'), 0.8, 1.4, 3, 0.5)
    },
    overlay(sim, over, view, dt) {
      clock += dt
      if (sim.area !== sim.world) return
      const { g } = over, me = talentsOn(sim), { pet } = companyOn(sim), p = sim.player, up = (x: number, y: number, z: number) => view.project(x, y, z)
      for (const [k, o] of me.flat) view.press(k, o.age < 0.12 ? 1 - o.age / 0.12 : o.age < FLAT ? 0 : Math.min(1, (o.age - FLAT) / RISES))
      if (!pet || !me.of) return
      const top = heightOf(pet.look) * pet.size, from = up(pet.x, pet.y, pet.z + top * 0.45), hand = up(p.x, p.y, p.z + 0.95), night = sim.hour > 19.5 || sim.hour < 5.5
      g.lineCap = 'round'
      switch (me.of) {
        case 'climb': {
          if (!me.climbing) break
          const hold = up(me.climbing.x, me.climbing.y, 0.5)
          thread(g, hand, hold, '#f6f2e4', 2, 3); thread(g, hold, from, '#f6f2e4', 2, 5)
          // Small bits of web stay on the face of the rise, hand over hand.
          for (let i = 0; i < 3; i++) { const s = up(p.x + (i % 2 ? 0.16 : -0.16), p.y, Math.max(0, p.z - i * 0.22)); if (s) { g.strokeStyle = 'rgba(250,246,234,.8)'; g.lineWidth = 2; for (let a = 0; a < 3; a++) { const w = (a * Math.PI) / 3 + i; g.beginPath(); g.moveTo(s.x - Math.cos(w) * 6, s.y - Math.sin(w) * 5); g.lineTo(s.x + Math.cos(w) * 6, s.y + Math.sin(w) * 5); g.stroke() } } }
          break
        }
        case 'swim': {
          if (!me.busy) break
          for (const [side, color] of [[-0.14, '#8fe3f2'], [0.14, '#f7f3ff']] as const) thread(g, up(p.x + side, p.y, p.z + 0.8), from, color, 3, 6, clock + side)
          if ((sent -= dt) <= 0) { sent = 0.16; over.ripple(p.x - Math.cos(me.way) * 0.3, p.y - Math.sin(me.way) * 0.3, 0.9); over.burst(pet.x, pet.y, 2, hex('#dff6ff'), 1.2, 1.8, 4, SURFACE) }
          break
        }
        case 'drift': {
          if (!me.busy) break
          for (const side of [-0.13, 0.13]) thread(g, up(p.x + side, p.y, p.z + 1.02), up(pet.x + side * 1.3, pet.y, pet.z + 0.12), '#fff3d6', 2, 0)
          // The air goes by upwards.
          for (let i = 0; i < 6; i++) { const t = (clock * 1.7 + i / 6) % 1, x = p.x + Math.sin(i * 2.4) * 0.8, a = up(x, p.y, p.z - 0.2 + t * 1.9); if (a) { g.fillStyle = `rgba(255,255,255,${0.55 * Math.sin(t * Math.PI)})`; g.fillRect(Math.round(a.x), Math.round(a.y), 2, 13) } }
          break
        }
        case 'trample': if (me.busy && (sent -= dt) <= 0) { sent = 0.05; over.burst(pet.x, pet.y, 2, hex('#c9ad84'), 1.4, 1.5, 5) } break
        case 'scent': {
          const { scent } = me
          if (!scent) break
          const nose = up(pet.x + Math.cos(pet.facing) * 0.2, pet.y, pet.z + top * 0.5), there = up(scent.x, scent.y, 0.45)
          if (nose && there) for (let i = 0; i < 14; i++) {
            const t = (i / 14 + clock * 0.22) % 1, x = nose.x + (there.x - nose.x) * (1 - t), y = nose.y + (there.y - nose.y) * (1 - t) + Math.sin(t * 11 + clock * 4) * 7 - Math.sin(t * Math.PI) * 14
            g.fillStyle = `rgba(255,150,196,${0.85 * Math.sin(t * Math.PI)})`; const s = 4 + Math.round(Math.sin(t * Math.PI) * 4); g.fillRect(Math.round(x), Math.round(y), s, Math.max(3, s - 3))
          }
          // Whoever is in there looks out, now that they are looked at, and blinks.
          if (there && clock % 2.3 > 0.16) for (const side of [-5, 4]) { g.fillStyle = '#1c1228'; g.fillRect(Math.round(there.x) + side - 2, Math.round(there.y) - 3, 6, 8); g.fillStyle = '#fff2a0'; g.fillRect(Math.round(there.x) + side - 1, Math.round(there.y) - 2, 4, 6); g.fillStyle = '#1c1228'; g.fillRect(Math.round(there.x) + side, Math.round(there.y), 2, 3) }
          break
        }
        case 'coins': for (const o of me.prints) {
          const a = up(o.x, o.y, 0.03)
          if (!a) continue
          g.save(); g.globalAlpha = Math.min(1, o.age * 8, (2.4 - o.age) * 1.2)
          g.translate(a.x, a.y); g.scale(1, 0.72); g.rotate(o.way)
          for (const [d, c] of [[2, 'rgba(70,40,10,.8)'], [0, '#ffd54a']] as const) { g.fillStyle = c; g.fillRect(-1 - d, -4 - d, 11 + d * 2, 8 + d * 2); g.fillRect(-9 - d, -3 - d, 6 + d * 2, 6 + d * 2) }
          g.fillStyle = '#fff6c2'; g.fillRect(3, -3, 4, 2)
          g.restore()
        } break
        case 'light': {
          const breathe = 1 + Math.sin(clock * 3.1) * 0.05
          glow(g, from, (night ? 120 : 34) * breathe, '255,226,150', night ? 0.42 : 0.3)
          if (night) for (let i = 0; i < 5; i++) { const t = (clock * 0.35 + i / 5) % 1, a = up(pet.x + Math.sin(i * 2.1 + clock) * 0.5, pet.y, pet.z + 0.2 + t * 1.2); if (a) { g.fillStyle = `rgba(255,240,180,${Math.sin(t * Math.PI)})`; g.fillRect(Math.round(a.x), Math.round(a.y), 3, 3) } }
          break
        }
        case 'hush': {
          if (wetAt(sim.area, p.x, p.y)) break
          for (let i = 0; i < 9; i++) { const w = i * 0.7 + clock * 0.35 * (i % 2 ? 1 : -1), far = 0.35 + (i % 3) * 0.28; glow(g, up(p.x + Math.cos(w) * far, p.y + Math.sin(w) * far * 0.8, 0.12 + Math.sin(clock + i) * 0.06), 44, night ? '120,104,168' : '74,58,110', 0.5, 0.55) }
          // Those who would have seen the player, but for it, and think that they did.
          for (const a of sim.actors) { const t = a.traits; if (!t || !prowls(t) || a.mood !== 'idle' || a.mind) continue; const d = Math.hypot(a.x - p.x, a.y - p.y); if (d < t.sight && d > t.sight * 0.4 && (clock + a.id) % 3 < 1.3) { const at = up(a.x, a.y, heightOf(a.look) * a.size + 0.3); if (at) over.text('?', at.x, at.y - Math.sin(((clock + a.id) % 3) * 2) * 4, 22, 0.9, '#cbb8ff') } }
          break
        }
        case 'gallop': if (me.busy && (sent -= dt) <= 0) { sent = 0.07; for (const o of [p, pet]) over.burst(o.x - Math.cos(me.way) * 0.25, o.y - Math.sin(me.way) * 0.25, 2, hex('#dcc59a'), 0.9, 1.3, 5) } break
        case 'ping': {
          const { poke } = me
          if (poke && poke.age < 0.28) {
            const a = up(poke.from.x, poke.from.y, poke.from.z + top * 0.6), b = up(poke.to.x, poke.to.y, poke.to.z + 0.5)
            if (a && b) for (const [w, c] of [[8, 'rgba(90,60,200,.5)'], [4, '#bfe6ff'], [2, '#ffffff']] as const) {
              g.strokeStyle = c; g.lineWidth = w; g.globalAlpha = 1 - poke.age / 0.28; g.beginPath(); g.moveTo(a.x, a.y)
              for (let i = 1; i < 6; i++) { const j = Math.sin(i * 12.9 + Math.floor(clock * 30) * 4.1) * 11; g.lineTo(a.x + ((b.x - a.x) * i) / 6 + j, a.y + ((b.y - a.y) * i) / 6 - j) }
              g.lineTo(b.x, b.y); g.stroke(); g.globalAlpha = 1
            }
          }
          if (poke && poke.age < 0.02 + dt) { over.cry('ping!', poke.to.x, poke.to.y, { up: 1.2, size: 20, color: '#bfe6ff' }); over.burst(poke.to.x, poke.to.y, 8, hex('#cfeeff'), 2.4, 2.4, 4, 0.6); poke.age += 0.02 }
          break
        }
        case 'woods': if (me.busy) glow(g, up(p.x, p.y, p.z + 0.6), 70, '180,240,130', 0.32); break
        case 'awe': break
      }
    },
  }
}

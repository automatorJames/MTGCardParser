import * as THREE from 'three'
import { caveShell, dozerModel, hollowShell, moonModel } from '../../art/pieces/nooks.ts'
import { hex } from '../../art/pixels.ts'
import { gleam } from '../../art/nooks/signs.ts'
import { gloom } from '../../world/day.ts'
import { LIT, stillness } from '../../world/rooms/nooks.ts'
import { nooksOn } from '../../world/systems/nooks.ts'
import { FurnishedRoom } from './furnished.ts'
import { type InsideKind, type Kit, pixelated, shaft } from './inside.ts'
import { INDOORS } from '../mood.ts'
import { Stand, stuff } from '../nooks/scene.ts'

// The three nooks that are the inside of something (world/rooms/nooks.ts), and what goes on in them.

const LEAN = -0.62
const specks = (kit: Kit, n: number, color: number, size = 0.12) => {
  const g = kit.keep(new THREE.PlaneGeometry(1, 1)), m = kit.keep(new THREE.MeshBasicMaterial({ map: kit.keep(pixelated(gleam())), color, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending })), all = new THREE.InstancedMesh(g, m, n), at = new THREE.Matrix4(), turn = new THREE.Quaternion().setFromEuler(new THREE.Euler(LEAN, 0, 0)), pos = new THREE.Vector3(), big = new THREE.Vector3()
  all.frustumCulled = false
  kit.group.add(all)
  return { m, put: (i: number, x: number, y: number, z: number, k: number) => { all.setMatrixAt(i, at.compose(pos.set(x, y, z), turn, big.setScalar(size * k))); all.instanceMatrix.needsUpdate = true } }
}

/** By day the moon lies in its pool and breathes, and by night there is only the sky it has gone to. */
const moon: InsideKind = {
  plan: 'nook moonpool',
  mood: () => ({ ...INDOORS, light: [150, 168, 232], sky: [104, 112, 190], bright: 0.5, fog: [10, 12, 30], mote: [214, 226, 255], moteFall: -0.12, motes: 0.7 }),
  make: (area, skins) => new FurnishedRoom(area, skins, {
    shell: (_, w, h) => caveShell(w, h, hex('#666a92'), hex('#575a80'), 21),
    more(kit) {
      const orb = new THREE.Group(), cx = 6.5, cz = 4.6
      kit.add(moonModel(), orb); kit.group.add(orb)
      const beams = Array.from({ length: 5 }, (_, i) => { const a = (i / 5) * Math.PI, c = Math.cos(a), s = Math.sin(a), m = kit.soft(shaft([[-c, 0, -s], [c, 0, s]], [[-c * 1.5, 2.6, -s * 1.5], [c * 1.5, 2.6, s * 1.5]], '#c4d4ff'), 0.13); m.position.set(cx, 0.1, cz); kit.group.add(m); return m })
      const stars = specks(kit, 42, 0xdfe8ff, 0.16), dust = specks(kit, 16, 0xe8eeff, 0.13), cot = new THREE.Mesh(kit.keep(new THREE.RingGeometry(1.0, 1.09, 40).rotateX(-Math.PI / 2)), kit.keep(new THREE.MeshBasicMaterial({ color: 0xcfe0ff, transparent: true, opacity: 0.4, depthWrite: false })))
      cot.position.set(cx, 0.06, cz); kit.group.add(cot)
      return (sim, clock) => {
        const day = 1 - gloom(sim.hour), breath = Math.sin(clock * 0.9)
        orb.visible = day > 0.02
        // It sinks a little, and comes up again; and in the evening it sinks for good.
        orb.position.set(cx, 0.02 + breath * 0.012 + day * 0.05, cz); orb.scale.set(day * (1 + breath * 0.012), 1, day * 0.78 * (1 + breath * 0.012)); orb.rotation.y = Math.sin(clock * 0.05) * 0.4
        beams.forEach((b, i) => { (b.material as THREE.MeshBasicMaterial).opacity = day * (0.1 + Math.sin(clock * 0.7 + i) * 0.03) })
        const r = (clock * 0.22) % 1; cot.scale.set(1 + r * 0.55, 1, 0.8 + r * 0.42); (cot.material as THREE.MeshBasicMaterial).opacity = (1 - r) * (0.18 + day * 0.35)
        for (let i = 0; i < 42; i++) { const a = i * 2.4, d = Math.sqrt((i + 0.5) / 42) * 1.55; stars.put(i, cx + Math.cos(a) * d, 0.07, cz + Math.sin(a) * d * 0.78, (1 - day) * (0.6 + Math.sin(clock * 2 + i * 1.9) * 0.4) * (i % 9 ? 0.75 : 1.7)) }
        for (let i = 0; i < 16; i++) { const t = (clock * 0.09 + i / 16) % 1, a = i * 1.7 + t * 2; dust.put(i, cx + Math.cos(a) * (0.5 + (i % 4) * 0.33), 0.2 + t * 2.4, cz + Math.sin(a) * (0.4 + (i % 3) * 0.25), Math.sin(t * Math.PI) * day) }
      }
    },
  }),
}

/** How many worms there are; the last of them make the ring about the third stone. */
const WORMS = 120, RING = 14, STONE = { x: 9.55, y: 0.92, z: 1.72 }
const behind: InsideKind = {
  plan: 'nook grotto',
  mood: () => ({ ...INDOORS, light: [126, 168, 190], sky: [92, 116, 150], bright: 0.34, fog: [8, 12, 20], mote: [150, 240, 220], moteFall: 0.03, motes: 0.35 }),
  make: (area, skins) => new FurnishedRoom(area, skins, {
    shell: (_, w, h) => caveShell(w, h, hex('#6a5a62'), hex('#5c4650'), 9),
    more(kit, area) {
      const worms = specks(kit, WORMS, 0x8ffff0, 0.17), { body, head, wing } = dozerModel(), bed = new THREE.Group(), face = new THREE.Group(), wings = [1, -1].map(s => { const g = new THREE.Group(); kit.add(wing, g); g.position.set(0.18, 0.32, 0.05 + s * 0.1); g.scale.z = s; bed.add(g); return g })
      kit.add(body, bed); kit.add(head, face); face.position.set(0.12, 0.04, 0.42); bed.add(face); bed.position.set(10.6, 0.05, 5.4); bed.scale.setScalar(1.12); kit.group.add(bed)
      const at = new Stand(kit, area.sites[0], stuff(kit)), ring = kit.keep(new THREE.MeshBasicMaterial({ color: 0xe8e4f0, transparent: true, depthWrite: false })), puff = new THREE.Mesh(kit.keep(new THREE.TorusGeometry(0.09, 0.022, 5, 14)), ring), steam = at.smoke(10.6, 0.15, 5.2, 4, 0xffe0c8, 0.5, 0.9, 0.18)
      kit.group.add(at.group, puff)
      // Where each hangs: on threads from the roof and all over the wall behind, and those of the ring about their stone.
      const spots = Array.from({ length: WORMS }, (_, i) => { const u = (i * 0.618) % 1, v = (i * 0.7548) % 1; if (i >= WORMS - RING) { const a = ((i - WORMS + RING) / RING) * Math.PI * 2; return { x: STONE.x + Math.cos(a) * 0.36, y: STONE.y + Math.sin(a) * 0.29, z: STONE.z + 0.16, on: 2.2 + ((i * 7) % RING) * 0.06 } } return { x: 1 + u * 11, y: 1.35 + v * 1.45, z: 1.0 + ((i * 0.33) % 1) * 0.55, on: 0.5 + ((i * 0.4142) % 1) * 1.9 } })
      // The pool has the same lights in it, upside down.
      const below = specks(kit, 26, 0x6fd8d0, 0.13)
      let glow = 0
      return (sim, clock, dt) => {
        const still = stillness(sim), done = nooksOn(sim).taken.has('nook/grotto')
        // They go out all at once, and come back one by one.
        glow = still < 0.05 ? Math.max(0, glow - dt * 5) : Math.max(glow, Math.min(1, 0.15))
        spots.forEach((s, i) => { const on = Math.max(0, Math.min(1, (still - s.on) * 1.6)), mark = i >= WORMS - RING; worms.put(i, s.x + Math.sin(clock * 0.8 + i) * 0.012, s.y, s.z, (0.1 + Math.max(on, 0) * 0.9) * (mark ? (done ? 0.4 : 1.25) * on : 1) * (0.82 + Math.sin(clock * 1.7 + i * 1.3) * 0.18)) })
        for (let i = 0; i < 26; i++) { const a = i * 2.4, d = Math.sqrt((i + 0.5) / 26) * 1.0, on = Math.max(0, Math.min(1, (still - 0.7 - (i % 9) * 0.2) * 1.4)); below.put(i, 3.4 + Math.cos(a) * d, 0.06, 3.6 + Math.sin(a) * d * 0.76, on * (0.75 + Math.sin(clock * 1.1 + i) * 0.25)) }
        worms.m.color.setHex(still > LIT && !done ? 0xb8fff2 : 0x8ffff0)
        const breath = Math.sin(clock * 1.1)
        bed.scale.set(1.12, 1.12 * (1 + breath * 0.035), 1.12); face.rotation.z = breath * 0.03; wings.forEach((g, i) => { g.rotation.x = (i ? -1 : 1) * (0.12 + Math.max(0, Math.sin(clock * 0.37)) ** 20 * 0.7) })
        const t = (clock / 5.7) % 1; puff.position.set(10.32 - t * 0.3, 0.32 + t * 1.3, 5.92); puff.scale.setScalar(0.5 + t * 2.2); puff.rotation.x = 1.1; ring.opacity = t < 0.6 ? 0.75 * (1 - t / 0.6) : 0
        steam(clock)
      }
    },
  }),
}

/** The house in the oak. The clock goes the other way, and whoever lives here is always just out of sight. */
const lost: InsideKind = {
  plan: 'nook hollow',
  mood: () => ({ ...INDOORS, light: [255, 212, 150], sky: [206, 166, 128], bright: 0.62 }),
  make: (area, skins) => new FurnishedRoom(area, skins, {
    shell: (_, w, h) => hollowShell(w, h),
    more(kit, area) {
      const dark = kit.keep(new THREE.MeshBasicMaterial({ color: 0x2a2230 })), gold = kit.keep(new THREE.MeshLambertMaterial({ color: 0xe2b33c })), box = kit.keep(new THREE.BoxGeometry(1, 1, 1)), at = new Stand(kit, area.sites[0], stuff(kit)), eye = kit.keep(new THREE.MeshBasicMaterial({ color: 0xfff0b0 }))
      const hand = (w: number, l: number) => { const g = new THREE.Group(), m = new THREE.Mesh(box, dark); m.scale.set(w, l, 0.01); m.position.y = l / 2; g.add(m); g.position.set(9.45, 1.57, 3.61); kit.group.add(g); return g }, long = hand(0.018, 0.16), short = hand(0.026, 0.1)
      const weight = new THREE.Group(), rod = new THREE.Mesh(box, gold), bob = new THREE.Mesh(kit.keep(new THREE.CylinderGeometry(0.07, 0.07, 0.03, 12).rotateX(Math.PI / 2)), gold); rod.scale.set(0.016, 0.6, 0.012); rod.position.y = -0.3; bob.position.y = -0.62; weight.add(rod, bob); weight.position.set(9.45, 1.24, 3.57); kit.group.add(weight)
      // Pigeonhole fourteen: two eyes.
      const eyes = [-1, 1].map(s => { const m = new THREE.Mesh(box, eye); m.position.set(5.5 + s * 0.045 - 0.005, 1.45, 1.372); kit.group.add(m); return m }), steam = at.smoke(3.15, 0.62, 4.82, 4, 0xffffff, 0.16, 0.6, 0.6)
      kit.group.add(at.group)
      return (sim, clock) => {
        const taken = nooksOn(sim).taken.has('nook/hollow'), blink = clock % 4.3 < 0.13 || (clock % 9.1 > 5 && clock % 9.1 < 5.12), look = Math.max(-0.02, Math.min(0.02, (sim.player.x - 5.5) * 0.01))
        // It jumps from one second to the last.
        long.rotation.z = (Math.floor(clock) + Math.min(1, (clock % 1) * 7)) * (Math.PI / 30); short.rotation.z = clock * 0.01 + 1
        weight.rotation.z = Math.sin(clock * Math.PI) * 0.16
        eyes.forEach((m, i) => { m.scale.set(0.034, blink ? 0.005 : taken ? 0.026 : 0.045, 0.01); m.position.x = 5.5 + (i ? 1 : -1) * 0.045 - 0.005 + look })
        steam(clock)
      }
    },
  }),
}
export const NOOKROOMS: InsideKind[] = [moon, behind, lost]

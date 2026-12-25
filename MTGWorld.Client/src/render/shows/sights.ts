import * as THREE from 'three'
import { sightParts } from '../../art/sights.ts'
import { type Area, groundAt, type Site } from '../../world/area.ts'
import { STEP } from '../../world/sim.ts'
import { gloom } from '../../world/day.ts'
import { sightsOn } from '../../world/systems/sights.ts'
import { burning } from '../insides/fire.ts'
import { type Kit, shaft } from '../insides/inside.ts'
import type { Show } from './show.ts'

/** What of the eighteen sights moves, by their numbers: g are its parts, age the seconds since it was last tried, and n how often. A part comes to it where it belongs. */
type Moves = (g: THREE.Object3D[], clock: number, age: number, n: number, dark: number) => void
const damp = (age: number, wide: number, fast: number, long: number) => (age < long ? Math.sin(age * fast) * wide * (1 - age / long) ** 2 : 0)
const MOVES: Moves[] = [
  (g, _, age, n) => { const t = Math.min(1, age / 0.5), to = n % 2 ? 0 : -0.4, from = n % 2 ? -0.4 : 0; g[0].position.y += Math.sin(t * Math.PI) * 0.35; g[0].position.z += age < 90 ? from + (to - from) * t : 0 },
  (g, clock, age) => { g[0].rotation.z = Math.sin(clock * 0.7) * 0.035 + damp(age, 0.16, 9, 2); g[0].rotation.x = Math.sin(clock * 0.53 + 1) * 0.03 },
  (g, _, age) => { g[0].rotation.y = -0.75 + (age < 1.4 ? (1 - Math.cos((age / 1.4) * Math.PI)) * Math.PI : 0) },
  (g, clock, age) => { const k = age < 4 ? 1 + 4 * (1 - age / 4) : 1; g[0].position.y += Math.sin(clock * 1.4) * 0.03 * k; g[0].rotation.z = Math.sin(clock * 1.1) * 0.03 * k; g[0].rotation.x = Math.sin(clock * 0.8) * 0.04 * k },
  (g, clock, age) => { const up = Math.max(0, Math.min(1, age, 5 - age)); g[0].position.y += (age < 5 ? up * 0.32 : 0) + Math.sin(clock * 0.6) * 0.035; g[0].rotation.z = damp(age, 0.025, 6, 3) },
  (g, _, age) => { const d = age < 0.75 ? age * age * 3.6 : 0; g[0].position.y -= d; g[0].visible = age > 1.6 || d < 2; if (age > 0.75 && age < 1.6) g[0].visible = false },
  (g, _, age) => { g[0].rotation.x = age < 3 ? Math.abs(Math.sin(age * 9)) * 0.24 * Math.min(1, (3 - age) * 2) : 0 },
  () => {},
  (g, clock, age) => g.forEach((p, i) => { p.scale.y = 1 + (age < 2.6 ? Math.max(0, Math.sin(age * 8 - i * 1.3)) * 0.12 : 0); p.rotation.z = Math.sin(clock * 0.9 + i) * 0.008 }),
  (g, _, age) => { const t = age - 2.2, up = t > 0 && t < 2.4 ? Math.sin((t / 2.4) * Math.PI) : 0; g[0].position.y += up * 1.5; g[0].rotation.z = up * Math.sin(t * 5) * 0.2; if (age < 2.2) g[0].position.x += Math.sin(age * 50) * 0.02 * age },
  (g, clock, age) => { g[0].rotation.z = Math.sin(clock * 1.7) * 0.012 + damp(age, 0.1, 16, 2.6); g[0].rotation.x = damp(age, 0.05, 12, 2.6) },
  (g, clock, age) => { g[0].rotation.z = Math.sin(clock * 0.8) * 0.02 + damp(age, 0.3, 2.3, 7) },
  (g, clock, age) => { g[0].rotation.x = age < 0.55 ? 0 : age < 9 ? Math.cos((age - 0.55) * 3.9) * 0.75 * (1 - Math.max(0, age - 2.2) / 6.8) * (age < 1.3 ? -(age - 0.55) / 0.75 : -1) : Math.sin(clock * 0.9) * 0.05 },
  (g, clock, age) => { const hits = [0.75, 1.75, 2.95, 4.35], since = Math.min(...hits.map(h => (age >= h ? age - h : 9))); g[0].scale.y = 1 - (since < 0.8 ? Math.cos(since * 13) * 0.32 * (1 - since / 0.8) : 0) + Math.sin(clock * 1.2) * 0.012; g[0].scale.x = g[0].scale.z = 1 + (1 - g[0].scale.y) * 0.3 },
  (g, clock, age, n) => { const full = n % 3 === 2, b = Math.sin(clock * 0.9) * 0.05, itch = age < 0.9 ? Math.sin(age * 45) * 0.05 : 0, big = full && age < 1.5 ? (age < 0.9 ? age * 0.35 : 0.32 - (age - 0.9) * 1.1) : 0; g[0].scale.setScalar(1 + b + big); g[0].rotation.z = itch },
  (g, _, age) => { g[0].position.y -= age < 0.7 ? Math.sin(Math.min(1, age / 0.7) * Math.PI) * 0.26 : 0 },
  (g, clock, age) => {
    const inn = Math.min(1, age / 0.35), out = age > 5 ? Math.min(1, (age - 5) / 0.4) : 0, k = age > 6 ? 0 : inn * (1 - out)
    g[0].position.z -= k * 0.85; g[0].position.y += k * 0.12 + Math.sin(out * Math.PI) * 0.35 * (age < 6 ? 1 : 0)
    g[1].visible = k > 0.95 && (age > 1 || Math.floor(age * 14) % 2 === 0); g[2].visible = Math.floor(clock * 0.8) % 2 === 0
  },
  (g, clock, age) => { const fast = age < 6 ? (1 - (1 - age / 6) ** 3) * 14 : 14; g.forEach((p, i) => { p.rotation.y = -(clock * 0.22 + fast) * (1.6 - i * 0.24) + i * 1.9; p.position.y += Math.sin(clock + i) * 0.02 }) },
]

const COLORS: Record<string, [number, number, number]> = { feather: [255, 250, 235], drip: [200, 236, 255], puff: [200, 196, 210], rocket: [255, 170, 70], boing: [240, 226, 190], ahchoo: [190, 226, 170], fanfare: [255, 214, 90], swinging: [150, 210, 110], shell: [226, 214, 160], creak: [190, 130, 100] }

const AHEAD = 42
/** The sights of the map: whatever of them moves, near the player, and what flies about when they are tried. */
export function sights(): Show {
  /** Those that haven't been made yet. */
  let ahead: Site[] = []
  let all: { site: Site; which: number; group: THREE.Group; parts: THREE.Group[]; at: THREE.Vector3[]; age: number; n: number }[] = [], flames: { pictures: THREE.Material[]; mesh: THREE.Mesh } | null = null, beam: THREE.Group | null = null, glow: THREE.PointLight | null = null, seen: object | null = null
  const height = (a: Area, site: Site) => Math.max(1, groundAt(a, site.x, site.y)) * STEP
  const raise = (area: Area, site: Site, kit: Kit) => {
    const which = site.which!, group = new THREE.Group(), made = sightParts(which), parts = made.map(p => { const g = new THREE.Group(); g.position.set(...p.at); kit.add(p.model, g, site); group.add(g); return g })
    group.position.set(site.x, height(area, site), site.y)
    if (which === 3) {
      // The glass, which one sees through, and the light along it.
      const glass = new THREE.Mesh(kit.keep(new THREE.CapsuleGeometry(1.02, 2.3, 6, 20)), kit.keep(new THREE.MeshLambertMaterial({ color: 0xbfe8e0, transparent: true, opacity: 0.3, depthWrite: false }))), neck = new THREE.Mesh(kit.keep(new THREE.CylinderGeometry(0.36, 0.62, 0.9, 16, 1, true)), glass.material), shine = new THREE.Mesh(kit.keep(new THREE.BoxGeometry(1.5, 0.06, 0.03)), kit.keep(new THREE.MeshBasicMaterial({ color: 0xffffff, transparent: true, opacity: 0.55 })))
      const sea = new THREE.Mesh(kit.keep(new THREE.BoxGeometry(2.3, 0.3, 1.0)), kit.keep(new THREE.MeshLambertMaterial({ color: 0x3f8fd0 })))
      for (const m of [glass, neck]) m.rotation.z = -Math.PI / 2
      glass.position.set(-0.25, 1.52, 0); neck.position.set(1.72, 1.52, 0); shine.position.set(-0.7, 2.33, 0.62); sea.position.set(-0.25, 0.97, 0)
      group.add(sea, glass, neck, shine)
    }
    if (which === 4) {
      beam = new THREE.Group()
      for (const s of [1, -1]) beam.add(kit.soft(shaft([[0.2 * s, 0.12, 0], [0.2 * s, -0.12, 0]], [[11 * s, 1.1, 0], [11 * s, -1.6, 0]], '#fff0b0'), 0.5))
      beam.position.set(0, 4.9, 0)
      parts[0].add(beam)
    }
    if (which === 7) {
      const { pictures, sheet } = burning(kit), mesh = new THREE.Mesh(sheet, pictures[0])
      mesh.position.set(0.05, 3.95, 0.05)
      group.add(mesh)
      flames = { pictures, mesh }
    }
    kit.group.add(group)
    all.push({ site, which, group, parts, at: parts.map(p => p.position.clone()), age: 999, n: 0 })
  }
  return {
    name: 'sights',
    load(area, kit) {
      all = []
      ahead = []
      flames = beam = glow = null
      if (area.kind !== 'world') return
      ahead = area.sites.filter(s => s.kind === 'landmark')
      // Its light is there from the first, though dark while it is far off: with every change in how many there are, all the shaders are made anew.
      const candle = ahead.find(s => s.which === 7)
      if (!candle) return
      glow = new THREE.PointLight(0xffa050, 0, 9, 1.4)
      glow.position.set(candle.x, height(area, candle) + 4.7, candle.y + 0.9)
      kit.group.add(glow)
    },
    frame(sim, kit, clock, dt) {
      // Each is made as one comes near it, a little before it is in sight; there is more to them than to a town.
      const near = (s: Site) => Math.abs(s.x - sim.player.x) < AHEAD && Math.abs(s.y - sim.player.y) < AHEAD
      if (ahead.some(near)) { for (const s of ahead) if (near(s)) raise(sim.area, s, kit); ahead = ahead.filter(s => !near(s)) }
      const { last } = sightsOn(sim), dark = gloom(sim.hour)
      for (const o of all) {
        o.age += dt
        if (last && last !== seen && last.which === o.which) { seen = last; o.age = last.age; o.n = last.n }
        o.group.visible = Math.abs(o.site.x - sim.player.x) < 34 && Math.abs(o.site.y - sim.player.y) < 34
        if (!o.group.visible) { if (o.which === 7 && glow) glow.intensity = 0; continue }
        o.parts.forEach((p, i) => p.position.copy(o.at[i]))
        MOVES[o.which](o.parts, clock, o.age, o.n, dark)
        if (o.which === 4 && beam) { beam.rotation.y = clock * 0.9; beam.visible = dark > 0.15; for (const m of beam.children) ((m as THREE.Mesh).material as THREE.MeshBasicMaterial).opacity = dark * 0.5 }
        if (o.which === 7 && flames && glow) {
          // Out it goes; and then there is a small one, and then the same one as before.
          const a = o.age, s = a < 0.25 ? 1 - a * 3 : a < 0.6 ? 0.25 - (a - 0.25) * 0.7 : a < 1.5 ? 0 : Math.min(1, (a - 1.5) * 1.6)
          flames.mesh.material = flames.pictures[Math.floor(clock * 9) % 3]
          flames.mesh.scale.set(1.25 * s, 1.75 * s * (1 + Math.sin(clock * 11) * 0.1), 1)
          flames.mesh.rotation.z = a < 0.6 ? -0.7 : 0
          flames.mesh.visible = s > 0.02
          glow.intensity = 14 * s * (1 + Math.sin(clock * 9) * 0.1)
        }
      }
    },
    happened(h, over) {
      const c = COLORS[h.kind]
      if (c) over.burst(h.x, h.y + (h.kind === 'drip' ? 1.2 : 0.9), h.kind === 'rocket' ? 60 : h.kind === 'fanfare' ? 40 : 14, c, h.kind === 'rocket' ? 4.5 : 2.2, h.kind === 'rocket' ? 3 : 2.4, h.kind === 'rocket' ? 9 : 5, h.kind === 'puff' ? 4 : h.kind === 'feather' ? 2.5 : 0.6)
      if (h.kind === 'fanfare') for (const k of ['#e0573a', '#4d9fe0', '#4fae52']) over.burst(h.x, h.y, 16, [parseInt(k.slice(1, 3), 16), parseInt(k.slice(3, 5), 16), parseInt(k.slice(5, 7), 16)], 3, 5, 5, 1.5)
      if (h.kind === 'organ') for (let i = 0; i < 4; i++) over.cry(['\u266a', '\u266b', '\u2669', '\u266c'][i], h.x + (i - 1.5) * 0.7, h.y, { up: 4 + (i % 2) * 0.6, size: 30, color: ['#c9a0ff', '#ffe28a', '#9fd8f5', '#ff9ad0'][i] })
      if (h.kind === 'fuse') over.burst(h.x, h.y + 0.8, 20, [255, 220, 120], 1.2, 2.6, 4, 0.4)
      if (h.kind === 'knock' || h.kind === 'knockback') for (let i = 0; i < (h.force ?? 1); i++) over.cry(h.kind === 'knock' ? 'tok' : 'TOK', h.x + (h.kind === 'knock' ? 1.4 : -1.4) + (i % 3) * 0.35 - 0.3, h.y + 1, { up: 1 + i * 0.42, size: h.kind === 'knock' ? 20 : 25, color: h.kind === 'knock' ? '#f4f1ff' : '#ffb04a' })
      if (h.kind === 'dial') { over.ripple(h.x, h.y, 3); over.ripple(h.x, h.y, 5) }
      if (h.kind === 'button') over.ripple(h.x, h.y, 2.4)
    },
  }
}

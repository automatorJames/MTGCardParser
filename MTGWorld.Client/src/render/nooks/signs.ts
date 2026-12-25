import * as THREE from 'three'
import * as art from '../../art/nooks/signs.ts'
import type { Model } from '../../art/models.ts'
import type { Hide } from '../../world/nooks/hides.ts'
import type { Sim } from '../../world/sim.ts'
import { type Kit, pixelated } from '../insides/inside.ts'
import { LEAN, type Stuff } from './scene.ts'

/** One hiding place as it is drawn: age is how long ago it was opened, and is less than nothing if it wasn't. */
export type Marked = (now: { sim: Sim; clock: number; dt: number; age: number }) => void

/** What the marks have in common, made once: paint for footprints and hearts, and the birds' shadows. */
export interface Paint { foot: THREE.Material; hearts: THREE.Material[]; hollow: THREE.Material; shade: THREE.Material }
export function paint(kit: Kit, stuff: Stuff): Paint {
  const on = (map: THREE.Texture, opacity = 1) => kit.keep(new THREE.MeshLambertMaterial({ map: kit.keep(map), transparent: true, opacity, depthWrite: false }))
  return { foot: on(pixelated(art.footprint()), 0.5), hearts: [0, 1, 2].map(i => on(pixelated(art.heartPicture(false, i)))), hollow: on(pixelated(art.heartPicture(true, 0))), shade: kit.keep(new THREE.MeshBasicMaterial({ map: stuff.puff, color: 0x101020, transparent: true, opacity: 0.22, depthWrite: false })) }
}

/** Puts up what there is to notice at one, from the spot it is at, on the ground (under is how much higher the water stands than that). */
export function sign(h: Hide, group: THREE.Group, kit: Kit, stuff: Stuff, colors: Paint, under: number): Marked {
  const part = (m: Model | null, x = 0, y = 0, z = 0, to: THREE.Object3D = group) => { const g = new THREE.Group(); if (m) kit.add(m, g); g.position.set(x, y, z); to.add(g); return g }
  const sheet = (material: THREE.Material, w: number, d: number, x: number, y: number, z: number, lying = true, to: THREE.Object3D = group) => { const m = new THREE.Mesh(lying ? stuff.flat : stuff.card, material); m.position.set(x, y, z); m.scale.set(w, lying ? 1 : d, lying ? d : 1); to.add(m); return m }
  const seed = Math.floor(h.v * 997), hole = (x = 0, z = 0) => { const g = part(art.moundModel(h.region, true), x, 0, z); g.visible = false; return g }
  switch (h.sign) {
    case 'stone': {
      part(art.stonesModel(h.region, seed))
      const blue = part(art.blueStoneModel()), pit = hole()
      return ({ age }) => { const k = age < 0 ? 0 : Math.min(1, age * 3); blue.position.set(k * 0.52, Math.sin(k * Math.PI) * 0.16 + k * 0.02, k * 0.12); blue.rotation.z = -k * 2.3; pit.visible = age >= 0; pit.scale.setScalar(0.62) }
    }
    case 'drift': {
      const cross = part(art.driftModel(false)), after = part(art.driftModel(true)), pit = hole()
      cross.rotation.y = after.rotation.y = (h.v - 0.5) * 0.8
      return ({ age }) => { cross.visible = age < 0; after.visible = pit.visible = age >= 0; pit.scale.setScalar(0.9) }
    }
    case 'heart': {
      const m = sheet(colors.hearts[seed % 3], 0.25, 0.29, 0, 0.62, 0.17, false), glow = kit.keep(new THREE.MeshBasicMaterial({ map: stuff.gleam, color: 0xff9ab0, transparent: true, opacity: 0, depthWrite: false, blending: THREE.AdditiveBlending })), star = sheet(glow, 0.2, 0.2, 0.07, 0.7, 0.2, false)
      m.rotation.x = -0.12
      return ({ sim, clock, age }) => { m.material = age < 0 ? colors.hearts[seed % 3] : colors.hollow; const near = Math.hypot(sim.player.x - h.x, sim.player.y - h.y) < 4; glow.opacity = age < 0 && near ? Math.max(0, Math.sin(clock * 1.3)) ** 6 * 0.8 : 0; star.visible = glow.opacity > 0 }
    }
    case 'prints': {
      // They come from the west, one foot and then the other, and the last two stand side by side.
      for (let i = 0; i < 9; i++) { const last = i === 8, m = sheet(colors.foot, 0.17, 0.3, last ? -0.62 : -4.3 + i * 0.46, 0.025, (i % 2 ? 0.13 : -0.13) + Math.sin(i * 0.8 + seed) * 0.06); m.rotation.y = -Math.PI / 2 + Math.sin(i * 1.3) * 0.12; m.scale.x *= i % 2 ? 1 : -1 }
      for (const m of group.children) (m as THREE.Mesh).scale.x = Math.abs((m as THREE.Mesh).scale.x)
      const mound = part(art.moundModel(h.region, false)), pit = hole()
      return ({ age }) => { mound.visible = age < 0; pit.visible = age >= 0 }
    }
    case 'birds': {
      const bait = part(art.shinyModel()), pit = hole(), { body, wing } = art.birdModel(h.region), all = [0, 1, 2, 3].map(i => { const g = part(body); return { g, wings: [1, -1].map(x => { const w = part(wing, x * 0.03, 0.01, 0, g); w.scale.x = x; return { w, x } }), shade: sheet(colors.shade, 0.42, 0.26, 0, 0.03, 0), n: i } })
      const glint = kit.keep(new THREE.MeshBasicMaterial({ map: stuff.gleam, color: 0xffeeb0, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending })), star = sheet(glint, 0.4, 0.4, 0.02, 0.16, 0, false)
      star.rotation.x = LEAN
      return ({ clock, age }) => {
        bait.visible = star.visible = age < 0; pit.visible = age >= 0; pit.scale.setScalar(0.7)
        glint.opacity = Math.max(0, Math.sin(clock * 1.9 + seed)) ** 4
        all.forEach(({ g, wings, shade, n }) => {
          // Once there is nothing left to look at they go wider and wider, and away.
          const off = age < 0 ? 0 : age, a = clock * (0.85 + n * 0.05) + (n / 4) * Math.PI * 2, r = 0.95 + n * 0.17 + Math.sin(clock * 0.5 + n) * 0.12 + off * 1.6, y = 1.75 + n * 0.22 + Math.sin(clock * 0.9 + n * 2) * 0.12 + off * 0.9
          g.visible = shade.visible = off < 6
          g.position.set(Math.cos(a) * r, y, Math.sin(a) * r * 0.85); g.rotation.set(0, -a, -0.35, 'YXZ'); g.scale.setScalar(1.15)
          const beat = Math.sin(clock * 0.45 + n * 1.9) > 0.1 ? Math.sin(clock * 9 + n * 2) * 0.55 : 0.16
          for (const { w, x } of wings) w.rotation.z = x * beat
          shade.position.x = g.position.x * 0.9; shade.position.z = g.position.z * 0.9 + 0.05
        })
      }
    }
    case 'glint': {
      const glow = kit.keep(new THREE.MeshBasicMaterial({ map: stuff.gleam, color: 0xfff2c0, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending })), star = sheet(glow, 0.7, 0.7, 0, under + 0.03, 0.05, false), tin = part(art.tinBoxModel().box, 0, under - 0.14, 0)
      star.rotation.x = LEAN; tin.rotation.y = h.v
      return ({ clock, age }) => { star.visible = tin.visible = age < 0; const k = Math.max(0, Math.sin(clock * 1.15 + seed)) ** 3; glow.opacity = 0.18 + k * 0.82; star.scale.setScalar(0.32 + k * 0.5); star.rotation.z = clock * 0.25; tin.position.y = under - 0.15 + Math.sin(clock * 1.2) * 0.02 }
    }
    case 'cairn': {
      const { pile, top } = art.cairnModel(h.region, seed)
      part(pile)
      const stone = part(top, 0, 0.6, 0)
      return ({ clock, age }) => {
        if (age < 0) { const t = clock % 4.5; stone.rotation.z = t < 1.4 ? Math.sin(t * 17) * 0.2 * (1 - t / 1.4) : 0; return }
        const k = Math.min(1, age * 2.4); stone.position.set(k * 0.52, 0.6 * (1 - k * k) + Math.sin(k * Math.PI) * 0.2, k * 0.24); stone.rotation.z = -k * 2.8
      }
    }
    case 'burrow': {
      const shut = part(art.burrowModel(h.region, false)), open = part(art.burrowModel(h.region, true)), who = part(art.rabbitModel(), 0.03, 0, 0.08)
      return ({ sim, clock, age }) => {
        shut.visible = age < 0; open.visible = age >= 0
        // Up it comes to look, and down when somebody is near; and once its hall is clear it stays out in front of it.
        const t = (clock * 0.21 + h.v) % 1, near = Math.hypot(sim.player.x - h.x, sim.player.y - h.y) < 2.4, up = age > 1.5 ? 1 : near ? 0 : Math.max(0, Math.min(1, Math.sin(t * Math.PI) * 3 - 1.6))
        who.position.y = -0.42 + up * 0.46; who.position.z = age > 1.5 ? 0.34 : 0.1; who.visible = up > 0.02
        who.rotation.y = Math.sin(clock * 0.7) * 0.5; who.rotation.z = Math.sin(clock * 9) * 0.02 * up
      }
    }
    default: return () => {}
  }
}

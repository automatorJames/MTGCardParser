import * as THREE from 'three'
import type { Model } from '../../art/models.ts'
import type { Site } from '../../world/area.ts'
import type { Sim } from '../../world/sim.ts'
import type { Nooks } from '../../world/systems/nooks.ts'
import { gleam } from '../../art/nooks/signs.ts'
import { hex, Pixels } from '../../art/pixels.ts'
import { type Kit, pixelated } from '../insides/inside.ts'

/** What goes on around a nook as it is drawn. */
export interface Now { sim: Sim; n: Nooks; clock: number; dt: number; /** 0 by day and 1 by night. */ dark: number; /** Whether what was hidden here is gone. */ empty: boolean }
/** Builds one, from the middle of its ground, and gives back what moves it. */
export type Scene = (at: Stand) => (now: Now) => void

/** Pictures and plain sheets that are the same in all of them, made once for the world. */
export interface Stuff { puff: THREE.Texture; gleam: THREE.Texture; card: THREE.BufferGeometry; flat: THREE.BufferGeometry }
export function stuff(kit: Kit): Stuff {
  const soft = new Pixels(10, 10)
  soft.ellipse(5, 5, 4.4, 4.4, (x, y) => (x + y < 8 ? hex('#ffffff') : hex('#dfe3ec')))
  return { puff: kit.keep(pixelated(soft)), gleam: kit.keep(pixelated(gleam())), card: kit.keep(new THREE.PlaneGeometry(1, 1)), flat: kit.keep(new THREE.PlaneGeometry(1, 1).rotateX(-Math.PI / 2)) }
}

/** The camera looks down at about this slant, and a card that leans as much faces it. */
export const LEAN = -0.62

/** Where a scene is put up, and what to put it up with. */
export class Stand {
  readonly group = new THREE.Group()
  readonly kit: Kit
  readonly site: Site
  readonly stuff: Stuff
  constructor(kit: Kit, site: Site, stuff: Stuff) { this.kit = kit; this.site = site; this.stuff = stuff }

  /** A part that moves by itself, at a spot of the scene, or of another part. */
  part(model: Model | null, x = 0, y = 0, z = 0, to: THREE.Object3D = this.group): THREE.Group {
    const g = new THREE.Group()
    if (model) this.kit.add(model, g, this.site)
    g.position.set(x, y, z)
    to.add(g)
    return g
  }
  sheet(material: THREE.Material, w: number, h: number, x: number, y: number, z: number, lying = false, to: THREE.Object3D = this.group): THREE.Mesh {
    const m = new THREE.Mesh(lying ? this.stuff.flat : this.stuff.card, material)
    m.position.set(x, y, z)
    m.scale.set(w, lying ? 1 : h, lying ? h : 1)
    if (!lying) m.rotation.x = LEAN
    to.add(m)
    return m
  }
  light(map: THREE.Texture, color = 0xffffff, opacity = 1) { return this.kit.keep(new THREE.MeshBasicMaterial({ map, color, opacity, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending })) }
  haze(color = 0xffffff, opacity = 0.5) { return this.kit.keep(new THREE.MeshBasicMaterial({ map: this.stuff.puff, color, opacity, transparent: true, depthWrite: false })) }

  /** Smoke or steam from a spot, so many puffs of it: call it with the time, and how much of it there is. */
  smoke(x: number, y: number, z: number, many: number, color: number, size: number, rise: number, opacity: number): (clock: number, much?: number) => void {
    const all = Array.from({ length: many }, () => { const material = this.haze(color, 0); return { material, mesh: this.sheet(material, size, size, x, y, z) } })
    return (clock, much = 1) => all.forEach(({ material, mesh }, i) => {
      const t = (clock * 0.22 + i / many) % 1
      mesh.position.set(x + Math.sin(clock * 0.6 + i * 2.1) * 0.08 * t + t * t * 0.35, y + t * rise, z)
      mesh.scale.setScalar(size * (0.35 + t * 0.95))
      material.opacity = opacity * much * Math.min(1, t * 6) * (1 - t)
    })
  }
}

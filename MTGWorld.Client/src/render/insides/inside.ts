import * as THREE from 'three'
import type { Mood } from '../../art/palette.ts'
import type { Model } from '../../art/models.ts'
import { type Pixels } from '../../art/pixels.ts'
import type { Area, Site } from '../../world/area.ts'
import type { Happening, Sim } from '../../world/sim.ts'
import type { Skins } from '../skins.ts'
import { fleeting } from '../three.ts'

export type { Skins }

export type Light = Pick<Mood, 'light' | 'sky' | 'bright' | 'fog' | 'haze' | 'mote' | 'moteFall' | 'motes'>

/** The inside of something as it is drawn, from when the player comes in until they are out. People in it are drawn with everyone else. */
export interface Inside {
  /** Everything in it, with the floor at 0. */
  readonly group: THREE.Group
  /** What can be pointed at, each knowing by userData.site what it is. */
  readonly built: THREE.Mesh[]
  frame(sim: Sim, clock: number, dt: number): void
  happened?(h: Happening): void
  dispose(): void
}

/** How a plan is drawn (world/rooms), and how it is looked at. What isn't said is as suits its kind of area. */
export interface InsideKind {
  plan: string
  make(area: Area, skins: Skins): Inside
  /** How far off the camera stands, where 1 is out in the world; and whether it goes along with the player, or has the whole room in view and only leans their way. */
  distance?: number
  follows?: boolean
  /** Where the camera looks while the player is there, for a place of several rooms, of which it has one in view at a time. It goes there slowly. */
  aim?(area: Area, x: number, y: number): [number, number, number]
  /** How high over the floor the middle of the picture is, for a room with something tall in it. */
  high?: number
  /** How light it is, where somebody stands. */
  mood?(area: Area, x: number, y: number): Light
  /** How much of a step back the camera takes there, from 0 to 1, as for somebody as tall as a house. */
  back?(area: Area, x: number, y: number): number
}

/** What every inside is made with: it keeps track of what has to be given back. */
export class Kit {
  readonly group = new THREE.Group()
  readonly built: THREE.Mesh[] = []
  private readonly own: { dispose(): void }[] = []
  private readonly skins: Skins

  constructor(skins: Skins, up: number) { this.skins = skins; this.group.position.y = up }

  keep<T extends { dispose(): void }>(o: T): T { this.own.push(o); return o }

  /** Puts a model into the room, or into something in it. With a site, it can be pointed at as that. */
  add(model: Model, to: THREE.Object3D = this.group, site?: Site) {
    for (const { skin, geometry } of model.build()) {
      const m = new THREE.Mesh(this.keep(fleeting(geometry, !!site)), this.skins[skin])
      m.castShadow = m.receiveShadow = skin !== 'glow'
      to.add(m)
      if (site) { m.userData.site = site; this.built.push(m) }
    }
  }

  /** So many of one small solid thing, drawn at one go. */
  many(shape: THREE.BufferGeometry, n: number): THREE.InstancedMesh { const m = this.keep(new THREE.InstancedMesh(this.keep(shape), this.skins.plain, n)); m.frustumCulled = false; this.group.add(m); return m }

  /** A sheet of light that is bright along one edge and gone at the other (shaft), or anything else that only adds its light. */
  soft(paint: THREE.BufferGeometry, opacity: number): THREE.Mesh {
    return new THREE.Mesh(this.keep(paint), this.keep(new THREE.MeshBasicMaterial({ vertexColors: true, transparent: true, opacity, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide })))
  }

  dispose() { for (const o of this.own) o.dispose() }
}

export const pixelated = (p: Pixels) => {
  const t = new THREE.CanvasTexture(p.canvas())
  t.magFilter = t.minFilter = THREE.NearestFilter
  t.generateMipmaps = false
  t.colorSpace = THREE.SRGBColorSpace
  return t
}

/** A sheet of light that is bright along one edge and gone at the other. */
export function shaft(near: [number[], number[]], far: [number[], number[]], color: string): THREE.BufferGeometry {
  const g = new THREE.BufferGeometry(), c = new THREE.Color(color)
  g.setAttribute('position', new THREE.Float32BufferAttribute([...near[0], ...near[1], ...far[1], ...far[0]], 3))
  g.setAttribute('color', new THREE.Float32BufferAttribute([c.r, c.g, c.b, c.r, c.g, c.b, 0, 0, 0, 0, 0, 0], 3))
  g.setIndex([0, 1, 2, 0, 2, 3])
  return g
}

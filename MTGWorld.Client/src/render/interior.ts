import * as THREE from 'three'
import { armchairModel, catModel, lidModel, pieceModel, shellModel } from '../art/cottage.ts'
import type { Model, Skin } from '../art/models.ts'
import { hex, lit, Pixels } from '../art/pixels.ts'
import type { Area, Site } from '../world/area.ts'
import { FURNITURE } from '../world/room.ts'
import { STEP } from '../world/sim.ts'
import { shining } from './three.ts'

// The room as it is drawn: its furniture, and what moves in it, which is the fire, the cat and the lid of the chest.

export const pixelated = (p: Pixels) => {
  const t = new THREE.CanvasTexture(p.canvas())
  t.magFilter = t.minFilter = THREE.NearestFilter
  t.generateMipmaps = false
  t.colorSpace = THREE.SRGBColorSpace
  return t
}

export class Interior {
  readonly group = new THREE.Group()
  /** What can be pointed at, each knowing by userData.site what it is. */
  readonly built: THREE.Mesh[] = []
  private readonly light = new THREE.PointLight(0xff9a45, 16, 11, 1.5)
  private readonly flames: THREE.Mesh[] = []
  private readonly burning: THREE.Material[]
  private readonly cat = new THREE.Group()
  private readonly lid = new THREE.Group()
  private readonly prize: THREE.Mesh
  private readonly glow: THREE.Mesh
  private readonly own: { dispose(): void }[] = []
  private opened: number | null = null
  private readonly holds: boolean

  constructor(area: Area, skins: Record<Skin, THREE.Material>) {
    const region = area.region[0], { group } = this
    this.holds = area.prize !== undefined
    group.position.y = STEP
    const add = (model: Model, to: THREE.Object3D, site?: Site) => {
      for (const { skin, geometry } of model.build()) {
        const m = new THREE.Mesh(geometry, skins[skin])
        m.castShadow = m.receiveShadow = skin !== 'glow'
        this.own.push(geometry)
        to.add(m)
        if (site) { m.userData.site = site; this.built.push(m) }
      }
    }
    const of = (piece: string) => area.sites.find(s => s.piece === piece)
    add(shellModel(region), group)
    for (const f of FURNITURE) add(pieceModel(f.piece, region), group, of(f.piece))
    const cat = of('cat')!, chest = of('chest')!, { cushion, cat: body } = catModel(), bed = new THREE.Group()
    bed.position.set(cat.x, 0, cat.y)
    bed.scale.setScalar(1.15)
    add(cushion, bed, cat); add(body, this.cat, cat)
    this.cat.position.y = 0.06
    bed.add(this.cat)
    const seat = of('armchair')!, chair = new THREE.Group()
    chair.position.set(seat.x, 0, seat.y)
    chair.rotation.y = -0.75
    chair.scale.setScalar(1.08)
    add(armchairModel(), chair, seat)
    this.lid.position.set(chest.x, 0.47, chest.y - 0.31)
    add(lidModel(), this.lid, chest)
    group.add(bed, chair, this.lid)

    this.light.position.set(5.5, 0.75, 2.05)
    group.add(this.light)
    this.burning = [0, 1, 2].map(i => this.keep(shining(new THREE.MeshBasicMaterial({ map: this.keep(pixelated(flame(i))), alphaTest: 0.5, side: THREE.DoubleSide }), 0.8)))
    const sheet = this.keep(new THREE.PlaneGeometry(1, 1).translate(0, 0.5, 0))
    for (const [x, z, s] of [[5.5, 1.52, 0.62], [5.27, 1.58, 0.42], [5.72, 1.57, 0.46]]) {
      const m = new THREE.Mesh(sheet, this.burning[0])
      m.position.set(x, 0.1, z)
      m.scale.setScalar(s)
      this.flames.push(m)
      group.add(m)
    }
    this.prize = new THREE.Mesh(this.keep(new THREE.PlaneGeometry(0.3, 0.42)), this.keep(shining(new THREE.MeshBasicMaterial({ map: this.keep(pixelated(prize())), alphaTest: 0.5, side: THREE.DoubleSide }), 0.35)))
    this.prize.position.set(chest.x, 0.4, chest.y)
    const soft = (paint: THREE.BufferGeometry, opacity: number) => new THREE.Mesh(this.keep(paint), this.keep(new THREE.MeshBasicMaterial({ vertexColors: true, transparent: true, opacity, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide })))
    this.glow = soft(shaft([[8.6, 0.42, 5.5], [9.4, 0.42, 5.5]], [[8.3, 1.5, 5.5], [9.7, 1.5, 5.5]], '#ffce5a'), 0.5)
    group.add(this.prize, this.glow)
    // Daylight slanting in from the east, down to the chest.
    for (const d of [0, 0.3, 0.6, 0.9]) group.add(soft(shaft([[9.9, 2.05, 4.02 + d], [9.9, 1.25, 4.02 + d]], [[7.9, 0.03, 4.75 + d], [8.9, 0.03, 4.75 + d]], '#ffe9b8'), 0.13))
  }

  private keep<T extends { dispose(): void }>(o: T): T { this.own.push(o); return o }

  frame(clock: number, dt: number, open: boolean) {
    // The fire is never still, and the room's light goes with it.
    this.flames.forEach((f, i) => {
      f.material = this.burning[Math.floor(clock * 9 + i * 1.7) % 3]
      f.scale.y = f.scale.x * (1.05 + Math.sin(clock * 11 + i * 2) * 0.14)
    })
    this.light.intensity = 15 + Math.sin(clock * 9.1) * 1.4 + Math.sin(clock * 14.7 + 1) * 1.1 + Math.sin(clock * 3.3) * 1.2
    this.cat.scale.set(1 + Math.sin(clock * 1.9) * 0.012, 1 + Math.sin(clock * 1.9) * 0.055, 1)
    // The lid is found as it was left, and otherwise swings.
    this.opened ??= open ? 1 : 0
    this.opened += ((open ? 1 : 0) - this.opened) * (1 - Math.exp(-dt * 9))
    const t = this.opened
    this.lid.rotation.x = -1.85 * t
    this.prize.visible = this.glow.visible = this.holds && t > 0.05
    this.prize.position.y = 0.32 + t * 0.62 + Math.sin(clock * 2.2) * 0.035 * t
    this.prize.rotation.y = Math.sin(clock * 1.5) * 0.7
    this.glow.scale.y = t
  }

  dispose() { for (const o of this.own) o.dispose() }
}

/** A sheet of light that is bright along one edge and gone at the other. */
export function shaft(near: [number[], number[]], far: [number[], number[]], color: string): THREE.BufferGeometry {
  const g = new THREE.BufferGeometry(), c = new THREE.Color(color)
  g.setAttribute('position', new THREE.Float32BufferAttribute([...near[0], ...near[1], ...far[1], ...far[0]], 3))
  g.setAttribute('color', new THREE.Float32BufferAttribute([c.r, c.g, c.b, c.r, c.g, c.b, 0, 0, 0, 0, 0, 0], 3))
  g.setIndex([0, 1, 2, 0, 2, 3])
  return g
}

export function flame(n: number): Pixels {
  const p = new Pixels(14, 18), lean = [-1, 1, 0][n]
  const tongue = (w: number, h: number, c: string) => p.poly([[7 - w, 18], [7 - w * 0.9, 18 - h * 0.4], [7 + lean, 18 - h], [7 + w * 0.8, 18 - h * 0.5], [7 + w, 18]], hex(c))
  tongue(6, 17, '#e8541f'); tongue(4.6, 12 + n, '#ff9a2e'); tongue(3, 8, '#ffd95a'); tongue(1.6, 4, '#fff6cf')
  return p
}

/** The card in the chest. */
export function prize(): Pixels {
  const p = new Pixels(15, 21)
  p.rect(0, 0, 15, 21, hex('#2a1c30')); p.rect(1, 1, 13, 19, hex('#f0c040')); p.rect(2, 2, 11, 17, hex('#fff0c0'))
  p.rect(3, 4, 9, 7, (_, y) => lit(hex('#5a8fd0'), 1.3 - (y - 4) * 0.07)); p.ellipse(7.5, 7, 2.2, 2.2, hex('#fff6cf')); p.poly([[3, 11], [6, 7.5], [8, 10], [10, 8], [12, 11]], hex('#4f8a4a'))
  p.rect(3, 13, 9, 1, hex('#8a6a45')); p.rect(3, 15, 7, 1, hex('#8a6a45')); p.rect(3, 17, 8, 1, hex('#8a6a45'))
  return p
}

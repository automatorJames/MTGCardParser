import * as THREE from 'three'
import { lidModel, pieceModel } from '../art/cottage.ts'
import { brazierModel, dragonModel, flagstone, gateModel, hallsModel, isFloor, potModel, tabletModel } from '../art/dungeon.ts'
import type { Model, Skin } from '../art/models.ts'
import type { Area, Site } from '../world/area.ts'
import { BREATH } from '../world/dungeon.ts'
import { hash2 } from '../world/rng.ts'
import { type Sim, STEP } from '../world/sim.ts'
import { flame, pixelated, prize, shaft } from './interior.ts'
import { shining } from './three.ts'

// A dungeon as it is drawn: dark, but for the player's lantern and whatever fires are lit.

/** How many fires at once cast light, those nearest the player; the rest only burn. */
const LAMPS = 4

export class Cavern {
  readonly group = new THREE.Group()
  readonly built: THREE.Mesh[] = []
  private readonly area: Area
  private readonly own: { dispose(): void }[] = []
  private readonly lantern = new THREE.PointLight(0xffc27a, 12, 11, 1.2)
  private readonly shimmer = new THREE.PointLight(0xffc868, 15, 11, 1.2)
  private readonly lamps = Array.from({ length: LAMPS }, () => ({ light: new THREE.PointLight(0xff9440, 0, 10, 1.3), of: -1 }))
  private readonly fires: { at: THREE.Vector3; lit: () => boolean; size: number; flame: THREE.Mesh; grown: number; bright: number }[] = []
  private readonly burning: THREE.Material[]
  private readonly pots: THREE.Group[]
  private readonly gate = new THREE.Group()
  private readonly body = new THREE.Group()
  private readonly head = new THREE.Group()
  private readonly lid = new THREE.Group()
  private readonly chest = new THREE.Group()
  private readonly prize: THREE.Mesh
  private readonly glow: THREE.Mesh
  private readonly neck: THREE.Vector3
  private sunk: number | null = null
  private opened: number | null = null
  private rear = 0
  private sneezed = 9

  constructor(area: Area, skins: Record<Skin, THREE.Material>) {
    this.area = area
    const region = area.region[0], den = area.den!, { group } = this
    group.position.y = STEP
    const add = (model: Model, to: THREE.Object3D, site?: Site) => {
      for (const { skin, geometry } of model.build()) {
        const m = new THREE.Mesh(this.keep(geometry), skins[skin])
        m.castShadow = m.receiveShadow = skin !== 'glow'
        to.add(m)
        if (site) { m.userData.site = site; this.built.push(m) }
      }
    }
    const put = (model: Model, x: number, y: number, site?: Site) => { const g = new THREE.Group(); g.position.set(x, 0, y); add(model, g, site); group.add(g); return g }
    this.floor(region)
    add(hallsModel(area), group)
    this.pots = den.pots.map((p, i) => { const g = put(potModel(region), p.x, p.y); g.rotation.y = i; g.scale.setScalar(0.92 + ((i * 7) % 5) * 0.05); return g })
    for (const s of area.sites) if (s.piece === 'tablet') put(tabletModel(region), s.x, s.y, s)
    const k = den.gate[0]
    this.gate.position.set(k % area.w, 0, Math.floor(k / area.w) + 0.5)
    add(gateModel(), this.gate)
    group.add(this.gate)

    // Her.
    const d = den.dragon.site, { body, head, neck } = dragonModel(region), her = new THREE.Group()
    her.position.set(d.x, 0, d.y)
    this.neck = new THREE.Vector3(...neck)
    this.head.position.copy(this.neck)
    add(body, this.body, d); add(head, this.head, d)
    her.add(this.body, this.head)
    group.add(her)

    // The chest is the one from the cottage, which has its own place there.
    const c = area.sites.find(s => s.piece === 'chest')!, box = new THREE.Group()
    box.position.set(-9, 0, -5.5)
    add(pieceModel('chest', region), box, c)
    this.lid.position.set(0, 0.47, -0.31)
    add(lidModel(), this.lid, c)
    this.chest.position.set(c.x, 0, c.y)
    this.prize = new THREE.Mesh(this.keep(new THREE.PlaneGeometry(0.3, 0.42)), this.keep(shining(new THREE.MeshBasicMaterial({ map: this.keep(pixelated(prize())), alphaTest: 0.5, side: THREE.DoubleSide }), 0.35)))
    this.glow = new THREE.Mesh(this.keep(shaft([[-0.4, 0.42, 0], [0.4, 0.42, 0]], [[-0.7, 1.5, 0], [0.7, 1.5, 0]], '#ffce5a')), this.keep(new THREE.MeshBasicMaterial({ vertexColors: true, transparent: true, opacity: 0.5, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide })))
    this.chest.add(box, this.lid, this.prize, this.glow)
    group.add(this.chest)

    this.burning = [0, 1, 2].map(i => this.keep(shining(new THREE.MeshBasicMaterial({ map: this.keep(pixelated(flame(i))), alphaTest: 0.5, side: THREE.DoubleSide }), 0.8)))
    const sheet = this.keep(new THREE.PlaneGeometry(1, 1).translate(0, 0.5, 0))
    const burn = (x: number, y: number, z: number, size: number, bright: number, lit: () => boolean) => {
      const f = new THREE.Mesh(sheet, this.burning[0])
      f.position.set(x, y, z)
      group.add(f)
      this.fires.push({ at: new THREE.Vector3(x, y + 0.45, z + 0.35), lit, size, flame: f, grown: lit() ? 1 : 0, bright })
    }
    for (const t of den.torches) burn(t.x, 1.2, t.y + 0.24, 0.42, 13, () => t.lit)
    for (const f of den.fires) {
      put(brazierModel(region), f.site.x, f.site.y, f.site)
      burn(f.site.x, 0.8, f.site.y + 0.02, 0.95, 17, () => f.lit)
    }
    // Daylight at the way out.
    const out = area.sites.find(s => s.kind === 'exit')!
    const day = new THREE.Mesh(this.keep(shaft([[out.x - 1.5, 0.02, area.h], [out.x + 1.5, 0.02, area.h]], [[out.x - 1.2, 0.02, area.h - 3.4], [out.x + 1.2, 0.02, area.h - 3.4]], '#cfe6ff')), this.keep(new THREE.MeshBasicMaterial({ vertexColors: true, transparent: true, opacity: 0.24, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide })))
    // Her gold gives back what light there is, and a little more.
    this.shimmer.position.set(d.x - 0.6, 2.6, d.y + 2.6)
    group.add(this.shimmer, day, this.lantern, ...this.lamps.map(l => l.light))
  }

  private keep<T extends { dispose(): void }>(o: T): T { this.own.push(o); return o }

  private floor(region: number) {
    const { area: a } = this, canvas = document.createElement('canvas'), g = canvas.getContext('2d')!, kinds = Array.from({ length: 12 }, (_, i) => flagstone(region, i).canvas())
    canvas.width = a.w * 16
    canvas.height = a.h * 16
    const pos: number[] = [], nor: number[] = [], uv: number[] = []
    for (let j = 0; j < a.h; j++) for (let i = 0; i < a.w; i++) {
      if (!isFloor(a, i, j)) continue
      g.drawImage(kinds[Math.floor(hash2(i, j, 21) * 12)], i * 16, j * 16)
      for (const [u, v] of [[0, 0], [0, 1], [1, 1], [0, 0], [1, 1], [1, 0]]) { pos.push(i + u, 0, j + v); nor.push(0, 1, 0); uv.push((i + u) / a.w, 1 - (j + v) / a.h) }
    }
    const geo = this.keep(new THREE.BufferGeometry())
    geo.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3))
    geo.setAttribute('normal', new THREE.Float32BufferAttribute(nor, 3))
    geo.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2))
    const map = this.keep(new THREE.CanvasTexture(canvas))
    map.colorSpace = THREE.SRGBColorSpace
    map.magFilter = THREE.NearestFilter
    map.anisotropy = 8
    const m = new THREE.Mesh(geo, this.keep(new THREE.MeshLambertMaterial({ map })))
    m.receiveShadow = true
    this.group.add(m)
  }

  sneeze() { this.sneezed = 0 }

  frame(sim: Sim, clock: number, dt: number) {
    const den = this.area.den!, d = den.dragon, me = sim.player, ease = (rate: number) => 1 - Math.exp(-dt * rate)
    this.lantern.position.set(me.x, 1.35 + Math.max(0, me.z), me.y + 0.55)
    this.lantern.intensity = 12 + Math.sin(clock * 6.3) * 0.5 + Math.sin(clock * 11.1) * 0.35
    // A fire takes hold when it is lit, and flickers from then on.
    this.fires.forEach((f, i) => {
      f.grown += ((f.lit() ? 1 : 0) - f.grown) * ease(5)
      f.flame.visible = f.grown > 0.03
      f.flame.material = this.burning[Math.floor(clock * 9 + i * 1.7) % 3]
      f.flame.scale.set(f.size * f.grown, f.size * f.grown * (1.1 + Math.sin(clock * 11 + i * 2) * 0.13), 1)
    })
    // The lamps go to the fires nearest the player, each fading out before it leaves one for another.
    const near = this.fires.map((f, i) => ({ i, d: Math.hypot(f.at.x - me.x, f.at.z - me.y) })).filter(o => this.fires[o.i].grown > 0.03).sort((a, b) => a.d - b.d).slice(0, LAMPS).map(o => o.i)
    const free = near.filter(i => !this.lamps.some(l => l.of === i))
    this.lamps.forEach((l, n) => {
      const stays = near.includes(l.of), f = this.fires[l.of]
      const want = stays ? f.bright * f.grown * (1 + Math.sin(clock * 9 + n * 2) * 0.08 + Math.sin(clock * 14.3 + n) * 0.05) : 0
      l.light.intensity += (want - l.light.intensity) * ease(stays ? 6 : 9)
      if (stays || l.light.intensity > 0.3 || !free.length) return
      l.of = free.shift()!
      l.light.position.copy(this.fires[l.of].at)
      l.light.intensity = 0
    })
    den.pots.forEach((p, i) => { this.pots[i].visible = p.whole })
    this.sunk ??= den.open ? 1 : 0
    this.sunk = Math.min(1, Math.max(0, this.sunk + (den.open ? dt / 1.2 : 0)))
    this.gate.position.y = -2.05 * this.sunk + (den.open && this.sunk < 1 ? Math.sin(clock * 60) * 0.015 : 0)

    // She breathes in and out as she snores, and holds it when she stops; and as her nose begins to itch her head goes back.
    this.sneezed += dt
    const breath = d.phase === 'snore' ? Math.sin(Math.max(0, Math.min(1, 1 - d.left / BREATH)) * Math.PI) : 0.25
    this.body.scale.set(1 + breath * 0.008, 1 + breath * 0.045, 1 + breath * 0.015)
    this.rear += ((this.sneezed < 0.35 ? -0.45 : d.tickle) - this.rear) * ease(this.sneezed < 0.35 ? 26 : 9)
    this.head.position.set(this.neck.x, this.neck.y + breath * 0.05 + Math.max(0, this.rear) * 0.42, this.neck.z - this.rear * 0.3)
    this.head.rotation.x = -this.rear * 0.75 + (this.rear > 0.25 ? Math.sin(clock * 38) * 0.03 : 0)

    // The chest is nudged towards whoever she has taken to.
    const open = sim.chestOpen
    this.opened ??= open ? 1 : 0
    this.opened += ((open ? 1 : 0) - this.opened) * ease(9)
    const t = this.opened
    this.lid.rotation.x = -1.85 * t
    this.prize.visible = this.glow.visible = t > 0.05
    this.prize.position.y = 0.32 + t * 0.62 + Math.sin(clock * 2.2) * 0.035 * t
    this.prize.rotation.y = Math.sin(clock * 1.5) * 0.7
    this.glow.scale.y = t
  }

  dispose() { for (const o of this.own) o.dispose() }
}

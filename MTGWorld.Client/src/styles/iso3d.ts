import * as THREE from 'three'
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js'
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js'
import { RenderPixelatedPass } from 'three/addons/postprocessing/RenderPixelatedPass.js'
import { type Area, cornerHeight, Ground, type PropType, slopeHeight } from '../world/area.ts'
import { hash2 } from '../world/rng.ts'
import type { Actor, Sim } from '../world/sim.ts'
import { onRoad, tileOf, WATER } from '../art/ground.ts'
import { dungeonModel, figureModel, houseModel, keepModel, Model, propModel, type Skin, townModel } from '../art/models.ts'
import { MOODS, SAND } from '../art/palette.ts'
import { hex, lit, mix, type RGB } from '../art/pixels.ts'
import { variantOf } from '../art/plants.ts'
import { MoodBlend } from './mood.ts'
import { Air, clear, color, pickGround, projectPoint, Water } from './three.ts'
import type { StyleView } from './view.ts'

// Style 2: a real 3D world of flat-shaded low-poly shapes under a true isometric camera, drawn at a low resolution
// with an outline, so that it reads as pixel art that can turn.

const STEP = 0.45
const CHUNK = 22
const LOOKS: { name: string; px: number; normal: number; depth: number }[] = [
  { name: 'pixels', px: 3, normal: 0.35, depth: 0.45 },
  { name: 'chunky pixels', px: 5, normal: 0.35, depth: 0.45 },
  { name: 'fine pixels', px: 2, normal: 0.3, depth: 0.4 },
  { name: 'smooth, no pixels', px: 1, normal: 0.0001, depth: 0.0001 },
]

const tint = new THREE.MeshLambertMaterial({ vertexColors: true })
const glow = new THREE.MeshBasicMaterial({ vertexColors: true })
const ghost = new THREE.MeshBasicMaterial({ color: 0xfff2c0, depthFunc: THREE.GreaterDepth, depthWrite: false })
const material = (s: Skin) => (s === 'glow' ? glow : tint)

const built = new Map<string, { skin: Skin; geometry: THREE.BufferGeometry }[]>()
const model = (key: string, make: () => Model) => {
  let m = built.get(key)
  if (!m) built.set(key, (m = make().build(true)))
  return m
}

class Figure {
  readonly root = new THREE.Group()
  private readonly limbs: { pivot: THREE.Group; swing: number }[] = []
  private readonly tilt = new THREE.Group()

  constructor(a: Actor, hero: boolean) {
    const key = `figure/${a.look}/${a.region}`
    let parts = Figure.cache.get(key)
    if (!parts) Figure.cache.set(key, (parts = figureModel(a.look, a.region)))
    const put = (to: THREE.Object3D, name: string, m: Model) => {
      for (const p of model(`${key}/${name}`, () => m)) {
        const mesh = new THREE.Mesh(p.geometry, material(p.skin))
        mesh.castShadow = true
        mesh.userData.shared = true
        to.add(mesh)
        if (!hero) continue
        // Drawn first, and only where something stands in the way: the hero's shape shows through it.
        mesh.renderOrder = 2
        const shade = new THREE.Mesh(p.geometry, ghost)
        shade.renderOrder = 1
        shade.userData.shared = true
        to.add(shade)
      }
    }
    put(this.tilt, 'body', parts.body)
    parts.limbs.forEach((l, i) => {
      const pivot = new THREE.Group()
      pivot.position.set(l.x, l.y, l.z)
      put(pivot, `limb${i}`, l.model)
      this.tilt.add(pivot)
      this.limbs.push({ pivot, swing: l.swing })
    })
    this.root.add(this.tilt)
    this.root.scale.setScalar(a.look === 'brute' ? 1.25 : 1.05)
  }
  private static readonly cache = new Map<string, ReturnType<typeof figureModel>>()

  pose(a: Actor, height: number, time: number) {
    const v = Math.hypot(a.vx, a.vy), run = Math.min(1, v / 3)
    const beat = a.stride * 4.6
    this.root.position.set(a.x, height, a.y)
    this.root.rotation.y = -a.facing
    this.tilt.position.y = Math.abs(Math.sin(beat)) * 0.07 * run + (run < 0.1 ? Math.sin(time * 2.4 + a.id) * 0.008 : 0)
    this.tilt.rotation.z = -0.1 * run
    for (const l of this.limbs) l.pivot.rotation.z = Math.sin(beat) * 0.85 * run * l.swing
  }
}

export class Iso3D implements StyleView {
  private readonly renderer: THREE.WebGLRenderer
  private readonly scene = new THREE.Scene()
  private readonly camera = new THREE.OrthographicCamera(-1, 1, 1, -1, 0.1, 110)
  private readonly composer: EffectComposer
  private readonly pixel: RenderPixelatedPass
  private readonly ground = new THREE.Group()
  private readonly folk = new Map<number, Figure>()
  private readonly air: Air
  private readonly mood = new MoodBlend()
  private water: Water | null = null
  private area!: Area
  private look = 0
  private tall = 15
  private yaw = Math.PI / 4
  private wantYaw = Math.PI / 4
  private w = 1
  private h = 1
  private clock = 0
  private readonly eye = new THREE.Vector3()
  private fresh = true
  private readonly shift = new THREE.Vector3()

  constructor(host: HTMLElement) {
    this.renderer = new THREE.WebGLRenderer({ antialias: false, powerPreference: 'high-performance' })
    this.renderer.shadowMap.enabled = true
    this.renderer.shadowMap.type = THREE.PCFShadowMap
    host.appendChild(this.renderer.domElement)
    this.scene.add(this.ground)
    this.air = new Air(this.scene, new THREE.Vector3(-14, 26, 9), 24, 1.5, 0.45)
    this.composer = new EffectComposer(this.renderer)
    this.pixel = new RenderPixelatedPass(3, this.scene, this.camera)
    this.composer.addPass(this.pixel)
    this.composer.addPass(new OutputPass())
    this.setLook(0)
  }

  private setLook(n: number) {
    this.look = n
    const l = LOOKS[n]
    this.pixel.normalEdgeStrength = l.normal
    this.pixel.depthEdgeStrength = l.depth
    this.pixel.setPixelSize(l.px)
    // Drawn at twice the size and averaged down, which is all the smoothing the plain look needs.
    this.composer.setPixelRatio(l.px === 1 ? 2 : 1)
  }

  load(area: Area) {
    this.area = area
    this.fresh = true
    this.mood.reset()
    clear(this.ground)
    for (const f of this.folk.values()) this.scene.remove(f.root)
    this.folk.clear()
    for (let y = 0; y < area.h; y += CHUNK) for (let x = 0; x < area.w; x += CHUNK) this.ground.add(this.chunk(x, y))
    this.water = null
    if (area.kind === 'world') {
      this.water = new Water(area, 0.52 * STEP, 0)
      this.ground.add(this.water.mesh)
    } else {
      const apron = new THREE.Mesh(new THREE.PlaneGeometry(300, 300), new THREE.MeshLambertMaterial({ color: color(MOODS[area.region[0]].ground[0]) }))
      apron.rotation.x = -Math.PI / 2
      apron.position.set(area.w / 2, STEP - 0.35, area.h / 2)
      this.ground.add(apron)
    }
    const place = (key: string, make: () => Model, x: number, y: number) => {
      for (const p of model(key, make)) {
        const m = new THREE.Mesh(p.geometry, material(p.skin))
        m.position.set(x, STEP, y)
        m.castShadow = m.receiveShadow = true
        m.userData.shared = true
        this.ground.add(m)
      }
    }
    for (const s of area.sites) {
      if (s.kind === 'town') place(`town/${s.region}/${s.v > 0.5}`, () => townModel(s.region, s.v), s.x, s.y)
      if (s.kind === 'keep') place(`keep/${s.region}`, () => keepModel(s.region), s.x, s.y)
      if (s.kind === 'dungeon') place(`dungeon/${s.region}`, () => dungeonModel(s.region), s.x, s.y)
    }
    for (const h of area.houses) place(`house/${h.region}/${h.w}/${h.d}/${h.floors}/${Math.floor(h.v * 3)}`, () => houseModel(h.region, h.w, h.d, h.floors, h.v), h.x, h.y)
    this.plant()
  }

  /** A square of ground: every tile in nine, so that roads can curve, each facet its own shade. */
  private chunk(x0: number, y0: number): THREE.Mesh {
    const a = this.area, m = new Model(), S = 3
    for (let j = y0; j < Math.min(a.h, y0 + CHUNK); j++)
      for (let i = x0; i < Math.min(a.w, x0 + CHUNK); i++) {
        const k = j * a.w + i, t = tileOf(a, i, j), mood = MOODS[t.region]
        const p = cornerHeight(a, i, j) * STEP, q = cornerHeight(a, i + 1, j) * STEP, r = cornerHeight(a, i, j + 1) * STEP, s = cornerHeight(a, i + 1, j + 1) * STEP
        if (t.kind === WATER && p + q + r + s === 0) continue
        const at = (u: number, v: number): [number, number, number] => [i + u, p + (q - p) * u + (r - p) * v + (p - q - r + s) * u * v, j + v]
        const paint = (u: number, v: number, n: number): RGB => {
          if (t.kind === Ground.Road && onRoad(t, u, v, 0.34)) return lit(mood.road, 0.94 + n * 0.1)
          if (t.kind === Ground.Sand || t.kind === WATER || t.kind === Ground.Bridge) return t.region === 2 || t.region === 3 ? lit(mood.earth, 0.95 + n * 0.1) : lit(SAND[1], 0.94 + n * 0.1)
          const g = mix(mood.ground[1], mood.ground[hash2(i, j, 3) > 0.5 ? 0 : 2], 0.35 * hash2(i, j, 4))
          return lit(g, 0.95 + n * 0.1)
        }
        for (let v = 0; v < S; v++)
          for (let u = 0; u < S; u++) {
            const A = at(u / S, v / S), B = at((u + 1) / S, v / S), C = at((u + 1) / S, (v + 1) / S), D = at(u / S, (v + 1) / S)
            const n = hash2(k * 9 + u, v, 1), o = hash2(k * 9 + u, v, 2)
            if ((u + v + i + j) & 1) {
              m.tri(A, D, B, paint((u + 0.33) / S, (v + 0.33) / S, n)); m.tri(B, D, C, paint((u + 0.67) / S, (v + 0.67) / S, o))
            } else {
              m.tri(A, D, C, paint((u + 0.33) / S, (v + 0.67) / S, n)); m.tri(A, C, B, paint((u + 0.67) / S, (v + 0.33) / S, o))
            }
          }
        if (t.kind === Ground.Bridge) {
          const wood = hex('#b08654'), alongX = (t.mask & 5) !== 0 && (t.mask & 10) === 0, y = STEP
          for (let b = 0; b < 4; b++) {
            const c = lit(wood, 0.85 + hash2(k, b) * 0.25)
            if (alongX) m.box(i + b / 4, y - 0.1, j + 0.06, 0.21, 0.1, 0.88, c)
            else m.box(i + 0.06, y - 0.1, j + b / 4, 0.88, 0.1, 0.21, c)
          }
          for (const e of [0.03, 0.9]) {
            if (alongX) { m.box(i, y + 0.18, j + e, 1, 0.06, 0.07, lit(wood, 0.75)); m.box(i + 0.45, y - 0.5, j + e, 0.09, 0.75, 0.08, lit(wood, 0.65)) }
            else if (!(t.mask & 5)) { m.box(i + e, y + 0.18, j, 0.07, 0.06, 1, lit(wood, 0.75)); m.box(i + e, y - 0.5, j + 0.45, 0.08, 0.75, 0.09, lit(wood, 0.65)) }
          }
        }
      }
    const g = m.build(true)[0]?.geometry ?? new THREE.BufferGeometry()
    const mesh = new THREE.Mesh(g, new THREE.MeshLambertMaterial({ vertexColors: true }))
    mesh.receiveShadow = true
    mesh.castShadow = false
    return mesh
  }

  /** Trees and stones by the thousand, drawn as one mesh for each kind in each chunk. */
  private plant() {
    const a = this.area
    const groups = new Map<string, { type: PropType; region: number; variant: number; at: THREE.Matrix4[] }>()
    for (const p of a.props) {
      const variant = variantOf(p.v)
      const key = `${Math.floor(p.x / 32)},${Math.floor(p.y / 32)}/${p.type}/${p.region}/${variant}`
      let g = groups.get(key)
      if (!g) groups.set(key, (g = { type: p.type, region: p.region, variant, at: [] }))
      const fixed = p.type === 'stall' || p.type === 'well' || p.type === 'grave' || p.type === 'lamp'
      const size = fixed ? 1 : 0.85 + ((p.v * 37) % 1) * 0.35
      g.at.push(new THREE.Matrix4().compose(
        new THREE.Vector3(p.x, slopeHeight(a, p.x, p.y) * STEP - 0.02, p.y),
        new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), fixed ? 0 : p.v * 50),
        new THREE.Vector3(size, size, size)))
    }
    for (const g of groups.values())
      for (const p of model(`prop/${g.type}/${g.region}/${g.variant}`, () => propModel(g.type, g.region, g.variant))) {
        const m = new THREE.InstancedMesh(p.geometry, material(p.skin), g.at.length)
        g.at.forEach((t, i) => m.setMatrixAt(i, t))
        m.computeBoundingSphere()
        m.castShadow = !['wheat', 'flowers', 'tuft', 'reeds'].includes(g.type)
        m.receiveShadow = true
        m.userData.shared = true
        this.ground.add(m)
      }
  }

  frame(sim: Sim, dt: number) {
    const me = sim.player, a = this.area
    this.clock += dt
    const height = (x: number, y: number) => slopeHeight(a, x, y) * STEP
    const seen = new Set<number>()
    for (const o of [me, ...sim.actors]) {
      if (Math.abs(o.x - me.x) + Math.abs(o.y - me.y) > 48) continue
      let f = this.folk.get(o.id)
      if (!f) { this.folk.set(o.id, (f = new Figure(o, o === me))); this.scene.add(f.root) }
      f.pose(o, height(o.x, o.y), this.clock)
      seen.add(o.id)
    }
    for (const [id, f] of this.folk) if (!seen.has(id)) { this.scene.remove(f.root); this.folk.delete(id) }

    const at = new THREE.Vector3(me.x + me.vx * 0.22, height(me.x, me.y) + 0.5, me.y + me.vy * 0.22)
    if (this.fresh) { this.eye.copy(at); this.fresh = false }
    else this.eye.lerp(at, 1 - Math.exp(-dt * 7))
    this.yaw += (this.wantYaw - this.yaw) * (1 - Math.exp(-dt * 9))
    this.aim(this.folk.get(me.id)!.root.position)

    const m = this.mood.update(a, me.x, me.y, dt)
    this.air.update(m, this.eye, dt, 2.5, 1.7)
    this.scene.background = a.kind === 'world' ? color(MOODS[1].water) : color(m.fog)
    this.water?.tick(dt)
    this.composer.render(dt)
  }

  private aim(hero: THREE.Vector3) {
    const pitch = Math.atan(Math.SQRT1_2), d = 45, c = this.camera
    const aspect = this.w / this.h
    c.top = this.tall / 2; c.bottom = -c.top; c.right = c.top * aspect; c.left = -c.right
    c.updateProjectionMatrix()
    c.position.set(this.eye.x + Math.sin(this.yaw) * Math.cos(pitch) * d, this.eye.y + Math.sin(pitch) * d, this.eye.z + Math.cos(this.yaw) * Math.cos(pitch) * d)
    c.lookAt(this.eye)
    c.updateMatrixWorld()
    // The camera only ever moves by whole pixels, or every edge would crawl while walking; and the hero is moved onto
    // the same grid, with the distance between the two rounded on its own, or they would tremble against each other.
    if (Math.abs(this.wantYaw - this.yaw) < 0.002) {
      const unit = (this.tall / this.h) * LOOKS[this.look].px
      const right = new THREE.Vector3().setFromMatrixColumn(c.matrixWorld, 0), up = new THREE.Vector3().setFromMatrixColumn(c.matrixWorld, 1)
      const snap = (n: number) => Math.round(n / unit) * unit
      for (const axis of [right, up]) {
        const h = hero.dot(axis), u = c.position.dot(axis)
        c.position.addScaledVector(axis, snap(h) + snap(u - h) - u)
        this.shift.copy(axis).multiplyScalar(snap(h) - h)
        hero.add(this.shift)
      }
      c.updateMatrixWorld()
    }
  }

  resize(w: number, h: number) {
    this.w = w
    this.h = h
    this.renderer.setSize(w, h)
    this.composer.setSize(w, h)
  }

  axes() {
    const y = this.wantYaw
    return { rx: Math.cos(y), ry: -Math.sin(y), ux: -Math.sin(y), uy: -Math.cos(y) }
  }

  pick(px: number, py: number) {
    return pickGround(this.camera, (px / this.w) * 2 - 1, 1 - (py / this.h) * 2, (x, y) => slopeHeight(this.area, x, y) * STEP)
  }
  project(x: number, y: number, up: number) { return projectPoint(this.camera, this.w, this.h, x, slopeHeight(this.area, x, y) * STEP + up, y) }
  zoom(by: number) { this.tall = Math.max(8, Math.min(30, this.tall * (by > 0 ? 0.87 : 1.15))) }
  turn(by: number) { this.wantYaw += (by * Math.PI) / 4 }
  variant() { this.setLook((this.look + 1) % LOOKS.length); return LOOKS[this.look].name }

  dispose() {
    clear(this.ground)
    this.composer.dispose()
    this.pixel.dispose()
    this.renderer.dispose()
    this.renderer.forceContextLoss()
    this.renderer.domElement.remove()
  }
}

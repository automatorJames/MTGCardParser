import * as THREE from 'three'
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js'
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js'
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js'
import { ShaderPass } from 'three/addons/postprocessing/ShaderPass.js'
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js'
import { type Area, floorAt, groundAt, Ground, Hurdle, inside, type PropType } from '../world/area.ts'
import { hash2 } from '../world/rng.ts'
import { type Actor, type Happening, type Sim, SLASH, STEP, sweptTo, TRIP } from '../world/sim.ts'
import { paintCharacter, SPRITE_H, SPRITE_W, type View } from '../art/characters.ts'
import { groundColor, type Tile, tileOf, WATER } from '../art/ground.ts'
import { addHurdle, dungeonModel, houseModel, keepModel, Model, shrineModel, type Skin, townModel } from '../art/models.ts'
import { MOODS } from '../art/palette.ts'
import { lit, Pixels, type RGB } from '../art/pixels.ts'
import { plant, variantOf } from '../art/plants.ts'
import type { Settings } from '../settings.ts'
import { MoodBlend } from './mood.ts'
import { Air, BLOOM_FROM_LIGHTS, clear, color, pickGround, projectPoint, shining, Water } from './three.ts'

// The look of the game: flat pixel-art people and trees standing up in a lit 3D diorama, seen through a lens with a shallow focus.

const PX = 16
const LOOKS = [
  { name: 'diorama', pitch: 40, blur: 1, far: 19 },
  { name: 'low camera', pitch: 27, blur: 1.2, far: 17 },
  { name: 'sharp, no blur', pitch: 40, blur: 0, far: 19 },
  { name: 'high camera', pitch: 56, blur: 0.7, far: 21 },
]

const Lens = {
  uniforms: { tDiffuse: { value: null }, amount: { value: 1 }, size: { value: new THREE.Vector2(1, 1) }, tint: { value: new THREE.Color(1, 1, 1) } },
  vertexShader: 'varying vec2 vUv; void main() { vUv = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }',
  fragmentShader: `
    uniform sampler2D tDiffuse; uniform float amount; uniform vec2 size; uniform vec3 tint; varying vec2 vUv;
    void main() {
      float off = abs(vUv.y - 0.47);
      float r = amount * smoothstep(0.17, 0.55, off) * size.y * 0.011;
      vec3 sum = texture2D(tDiffuse, vUv).rgb; float n = 1.0;
      if (r > 0.4) for (int i = 1; i < 22; i++) {
        float a = float(i) * 2.39996, d = sqrt(float(i) / 21.0) * r;
        sum += texture2D(tDiffuse, vUv + vec2(cos(a), sin(a)) * d / size).rgb; n += 1.0;
      }
      vec3 c = sum / n;
      float v = smoothstep(1.05, 0.35, length((vUv - 0.5) * vec2(1.15, 1.0)) * 1.25);
      gl_FragColor = vec4(c * mix(tint * 0.55, vec3(1.0), v), 1.0);
    }`,
}

const texture = (c: HTMLCanvasElement, repeat = false) => {
  const t = new THREE.CanvasTexture(c)
  t.colorSpace = THREE.SRGBColorSpace
  t.magFilter = THREE.NearestFilter
  t.minFilter = THREE.LinearMipmapLinearFilter
  t.anisotropy = 8
  if (repeat) t.wrapS = t.wrapT = THREE.RepeatWrapping
  return t
}

/** A pale pattern of pixels that a building's own colours show through. */
function skinTexture(skin: Skin): THREE.Texture {
  const p = new Pixels(PX, PX)
  p.rect(0, 0, PX, PX, (x, y) => {
    const n = hash2(x, y, 9), g = (v: number): RGB => [v, v, v]
    if (skin === 'brick') return y % 4 === 3 || (x + (Math.floor(y / 4) % 2) * 4) % 8 === 7 ? g(196) : g(n > 0.85 ? 255 : 240)
    if (skin === 'roof') return y % 4 === 3 ? g(176) : (x + (Math.floor(y / 4) % 2) * 2) % 4 === 3 ? g(208) : g(n > 0.8 ? 255 : 238)
    return n > 0.92 ? g(222) : n < 0.06 ? g(255) : g(243)
  })
  return texture(p.canvas(), true)
}

/** What stands for one actor: its picture, its shape seen through things, and the mark beneath it while it is in the air. */
interface Stand { body: THREE.Mesh; ghost: THREE.Mesh | null; blob: THREE.Mesh; born: number; dir: number }

/** The views that make up a full turn, by eighths from facing right and round by the front; the second half of each side is the first mirrored. */
const TURN: { view: View; left: boolean }[] = [
  { view: 'side', left: false }, { view: 'quarter', left: false }, { view: 'front', left: false }, { view: 'quarter', left: true },
  { view: 'side', left: true }, { view: 'away', left: true }, { view: 'back', left: false }, { view: 'away', left: false },
]

/** What an ambusher lies in, in each land. */
const COVER: PropType[] = ['wheat', 'reeds', 'grave', 'rock', 'bush']

export class Diorama {
  private readonly renderer: THREE.WebGLRenderer
  private readonly scene = new THREE.Scene()
  private readonly camera = new THREE.PerspectiveCamera(30, 1, 1, 90)
  private readonly composer: EffectComposer
  private readonly lens = new ShaderPass(Lens)
  private readonly bloom = new UnrealBloomPass(new THREE.Vector2(256, 256), 0.5, 0.55, 0)
  private readonly ground = new THREE.Group()
  private readonly people = new THREE.Group()
  private readonly folk = new Map<number, Stand>()
  private readonly blob = new THREE.MeshBasicMaterial({ map: blobTexture(), transparent: true, depthWrite: false, opacity: 0.5 })
  private readonly flat = new THREE.PlaneGeometry(1, 1).rotateX(-Math.PI / 2)
  private readonly slash: THREE.Mesh
  private readonly arcs = Array.from({ length: SLASH.frames }, (_, i) => slashTexture(i))
  private readonly pops = new Map<number, number>()
  /** Those who have just died, on their way out. */
  private readonly dying: { f: Stand; since: number; x: number; y: number; z: number; way: number; size: number }[] = []
  private readonly stirs = new Map<number, number>()
  private clock = 0
  private shake = 0
  private readonly air: Air
  private readonly mood = new MoodBlend()
  private readonly skins: Record<Skin, THREE.Material>
  private readonly models = new Map<string, { skin: Skin; geometry: THREE.BufferGeometry }[]>()
  private readonly sprites = new Map<string, { body: THREE.Material; ghost: THREE.Material }>()
  private readonly plants = new Map<string, THREE.Material>()
  private readonly card: THREE.BufferGeometry
  private readonly fog = new THREE.Fog(0xffffff, 20, 60)
  private water: Water | null = null
  private area!: Area
  private look = 0
  private near = 1
  private pitch = LOOKS[0].pitch
  private focus = true
  private w = 1
  private h = 1
  private readonly eye = new THREE.Vector3()
  private fresh = true

  constructor(host: HTMLElement) {
    this.renderer = new THREE.WebGLRenderer({ antialias: false, powerPreference: 'high-performance' })
    this.renderer.shadowMap.enabled = true
    this.renderer.shadowMap.type = THREE.PCFShadowMap
    host.appendChild(this.renderer.domElement)
    this.scene.add(this.ground, this.people)
    this.scene.fog = this.fog
    this.air = new Air(this.scene, new THREE.Vector3(-13, 22, 15), 26, 0.09)
    this.skins = {
      plain: new THREE.MeshLambertMaterial({ vertexColors: true, map: skinTexture('plain') }),
      brick: new THREE.MeshLambertMaterial({ vertexColors: true, map: skinTexture('brick') }),
      roof: new THREE.MeshLambertMaterial({ vertexColors: true, map: skinTexture('roof') }),
      glow: shining(new THREE.MeshBasicMaterial({ vertexColors: true })),
    }
    this.card = card()
    this.slash = new THREE.Mesh(this.flat, new THREE.MeshBasicMaterial({ map: this.arcs[0], transparent: true, depthWrite: false, side: THREE.DoubleSide }))
    // The picture's sweep is 23 pixels out of 50 from its middle.
    this.slash.scale.setScalar(SLASH.reach / (23 / 50))
    this.slash.visible = false
    this.scene.add(this.slash)
    this.composer = new EffectComposer(this.renderer, new THREE.WebGLRenderTarget(1, 1, { type: THREE.HalfFloatType, samples: 4 }))
    this.composer.addPass(new RenderPass(this.scene, this.camera))
    this.bloom.materialHighPassFilter.fragmentShader = BLOOM_FROM_LIGHTS
    this.composer.addPass(this.bloom)
    this.composer.addPass(this.lens)
    this.composer.addPass(new OutputPass())
  }

  load(area: Area) {
    this.area = area
    this.fresh = true
    this.mood.reset()
    clear(this.ground)
    for (const g of this.cliffs.splice(0)) g.dispose()
    this.people.clear()
    this.folk.clear()
    this.terrain()
    this.water = null
    if (area.kind === 'world') {
      this.water = new Water(area, 0.6 * STEP, PX)
      this.ground.add(this.water.mesh)
    } else {
      const apron = new THREE.Mesh(new THREE.PlaneGeometry(300, 300), new THREE.MeshLambertMaterial({ color: color(MOODS[area.region[0]].ground[0]) }))
      apron.rotation.x = -Math.PI / 2
      apron.position.set(area.w / 2, STEP - 0.05, area.h / 2)
      this.ground.add(apron)
    }
    const place = (key: string, make: () => Model, x: number, y: number) => {
      let parts = this.models.get(key)
      if (!parts) this.models.set(key, (parts = make().build()))
      for (const p of parts) {
        const m = new THREE.Mesh(p.geometry, this.skins[p.skin])
        m.position.set(x, STEP, y)
        m.castShadow = m.receiveShadow = p.skin !== 'glow'
        m.userData.shared = true
        this.ground.add(m)
      }
    }
    for (const s of area.sites) {
      if (s.kind === 'town') place(`town/${s.region}/${s.v > 0.5}`, () => townModel(s.region, s.v), s.x, s.y)
      if (s.kind === 'keep') place(`keep/${s.region}`, () => keepModel(s.region), s.x, s.y)
      if (s.kind === 'dungeon') place(`dungeon/${s.region}`, () => dungeonModel(s.region), s.x, s.y)
      if (s.kind === 'shrine') place(`shrine/${s.region}`, () => shrineModel(s.region), s.x, s.y)
    }
    for (const h of area.houses) place(`house/${h.region}/${h.w}/${h.d}/${h.floors}/${Math.floor(h.v * 3)}`, () => houseModel(h.region, h.w, h.d, h.floors, h.v), h.x, h.y)
    this.plant()
  }

  /** The whole map as one picture, sixteen pixels to a tile, laid over stepped blocks. */
  private terrain() {
    const a = this.area
    const canvas = document.createElement('canvas')
    canvas.width = a.w * PX
    canvas.height = a.h * PX
    const g = canvas.getContext('2d')!
    const done = new Map<string, HTMLCanvasElement>()
    const tile = (t: Tile) => {
      const key = `${t.region}/${t.kind}/${t.mask}/${t.variant}`
      let c = done.get(key)
      if (!c) {
        const p = new Pixels(PX, PX)
        p.rect(0, 0, PX, PX, (x, y) => groundColor(t, (x + 0.5) / PX, (y + 0.5) / PX, x * 2, y * 2))
        done.set(key, (c = p.canvas()))
      }
      return c
    }
    const pos: number[] = [], nor: number[] = [], uv: number[] = []
    const cliff = new Model()
    for (let j = 0; j < a.h; j++)
      for (let i = 0; i < a.w; i++) {
        const t = tileOf(a, i, j)
        g.drawImage(tile(t), i * PX, j * PX)
        if (t.kind === WATER) continue
        this.edges(g, i, j)
        const hurdle = a.hurdle[j * a.w + i], bridge = t.kind === Ground.Bridge
        if (hurdle === Hurdle.Pit) { this.pit(cliff, i, j, bridge); continue }
        if (hurdle) addHurdle(cliff, t.region, i, a.level[j * a.w + i] * STEP, j, hurdle === Hurdle.AlongX, hash2(i, j, 11))
        const lv = bridge ? 1 : a.level[j * a.w + i], y = lv * STEP
        for (const [u, v] of [[0, 0], [0, 1], [1, 1], [0, 0], [1, 1], [1, 0]]) {
          pos.push(i + u, y, j + v); nor.push(0, 1, 0); uv.push((i + u) / a.w, 1 - (j + v) / a.h)
        }
        const mood = MOODS[t.region], earth = bridge ? ([140, 100, 62] as RGB) : lit(mood.earth, 0.95 + hash2(i, j) * 0.12)
        const side = (di: number, dj: number, p: [number, number], q: [number, number]) => {
          const n = inside(a, i + di, j + dj) ? a.level[(j + dj) * a.w + i + di] : 0
          if (n >= lv) return
          const low = bridge ? y - 0.16 : n * STEP - (n === 0 ? 0.1 : 0)
          const lip = bridge ? y : y - 0.12
          cliff.quad([p[0], low, p[1]], [q[0], low, q[1]], [q[0], lip, q[1]], [p[0], lip, p[1]], earth, bridge ? 'plain' : 'brick')
          if (!bridge) cliff.quad([p[0], lip, p[1]], [q[0], lip, q[1]], [q[0], y, q[1]], [p[0], y, p[1]], lit(mood.ground[0], 0.9), 'plain')
        }
        side(0, 1, [i, j + 1], [i + 1, j + 1])
        side(1, 0, [i + 1, j + 1], [i + 1, j])
        side(-1, 0, [i, j], [i, j + 1])
        side(0, -1, [i + 1, j], [i, j])
      }
    const geo = new THREE.BufferGeometry()
    geo.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3))
    geo.setAttribute('normal', new THREE.Float32BufferAttribute(nor, 3))
    geo.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2))
    const map = texture(canvas)
    const material = new THREE.MeshLambertMaterial({ map })
    material.addEventListener('dispose', () => map.dispose())
    const top = new THREE.Mesh(geo, material)
    top.receiveShadow = true
    this.ground.add(top)
    for (const p of cliff.build()) {
      const m = new THREE.Mesh(p.geometry, this.skins[p.skin])
      m.receiveShadow = m.castShadow = true
      this.ground.add(m)
      m.userData.shared = true
      this.cliffs.push(p.geometry)
    }
  }
  private readonly cliffs: THREE.BufferGeometry[] = []

  /** Marks where the ground rises, which must be plain to see from every side, as the face itself is hidden from most: a dark rim with light behind it along the top, and shade at the foot. */
  private edges(g: CanvasRenderingContext2D, i: number, j: number) {
    const a = this.area, here = floorAt(a, i, j)
    for (const [di, dj] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
      const there = floorAt(a, i + di, j + dj)
      if (there === here || there === 0) continue
      const strip = (from: number, wide: number, ink: string) => {
        g.fillStyle = ink
        const at = (d: number) => (d > 0 ? PX - from - wide : from)
        g.fillRect(i * PX + (di ? at(di) : 0), j * PX + (dj ? at(dj) : 0), di ? wide : PX, dj ? wide : PX)
      }
      if (there < here) { strip(0, 1, 'rgba(24,14,30,.75)'); strip(1, 1, 'rgba(255,250,215,.45)') }
      else { strip(0, 2, 'rgba(18,10,28,.5)'); strip(2, 2, 'rgba(18,10,28,.22)') }
    }
  }

  /** A hole: a crack in the ground with its walls and a dark floor, or the stubs of the planks gone from a bridge. */
  private pit(m: Model, i: number, j: number, bridge: boolean) {
    const a = this.area, k = j * a.w + i
    if (bridge) {
      const alongX = a.ground[k - 1] !== Ground.Natural && a.level[k - a.w] === 0, wood: RGB = [128, 90, 54]
      for (const e of [0, 1]) for (let n = 0; n < 4; n++) {
        const l = 0.06 + hash2(k, n + e * 9) * 0.16, s = 0.08 + n * 0.22, from = e ? 1 - l : 0
        if (alongX) m.box(i + from, STEP - 0.08, j + s, l, 0.07, 0.16, wood)
        else m.box(i + s, STEP - 0.08, j + from, 0.16, 0.07, l, wood)
      }
      return
    }
    const y = a.level[k] * STEP, low = y - 1.3, mood = MOODS[a.region[k]]
    const open = (u: number, v: number) => inside(a, i + u, j + v) && a.hurdle[(j + v) * a.w + i + u] === Hurdle.Pit
    const wall = (p: [number, number], q: [number, number]) => {
      m.quad([p[0], low, p[1]], [q[0], low, q[1]], [q[0], y - 0.45, q[1]], [p[0], y - 0.45, p[1]], lit(mood.earth, 0.32), 'brick')
      m.quad([p[0], y - 0.45, p[1]], [q[0], y - 0.45, q[1]], [q[0], y, q[1]], [p[0], y, p[1]], lit(mood.earth, 0.75), 'brick')
    }
    if (!open(0, -1)) wall([i, j], [i + 1, j])
    if (!open(0, 1)) wall([i + 1, j + 1], [i, j + 1])
    if (!open(-1, 0)) wall([i, j + 1], [i, j])
    if (!open(1, 0)) wall([i + 1, j], [i + 1, j + 1])
    m.quad([i, low, j + 1], [i + 1, low, j + 1], [i + 1, low, j], [i, low, j], a.region[k] === 3 ? [214, 84, 30] : [18, 12, 24], a.region[k] === 3 ? 'glow' : 'plain')
  }

  private plant() {
    const a = this.area
    const groups = new Map<string, { type: PropType; region: number; variant: number; at: { x: number; y: number; v: number }[] }>()
    for (const p of a.props) {
      const variant = variantOf(p.v), key = `${Math.floor(p.x / 32)},${Math.floor(p.y / 32)}/${p.type}/${p.region}/${variant}`
      let g = groups.get(key)
      if (!g) groups.set(key, (g = { type: p.type, region: p.region, variant, at: [] }))
      g.at.push(p)
    }
    for (const g of groups.values()) {
      const s = plant(g.type, g.region, g.variant)
      const m = new THREE.InstancedMesh(this.card, this.leaf(g.type, g.region, g.variant), g.at.length)
      const big = g.type === 'peak' ? 1.05 : 1
      const w = (s.pixels.w / PX) * big, h = (s.pixels.h / PX) * big * 1.15, sink = ((s.pixels.h - s.ay - 1) / PX) * big
      g.at.forEach((p, i) => {
        const size = 0.9 + ((p.v * 37) % 1) * 0.25
        m.setMatrixAt(i, new THREE.Matrix4().compose(
          new THREE.Vector3(p.x, groundAt(a, p.x, p.y) * STEP - sink, p.y), new THREE.Quaternion(),
          new THREE.Vector3(w * size, h * size, 1)))
      })
      m.computeBoundingSphere()
      m.castShadow = !['wheat', 'flowers', 'tuft', 'reeds'].includes(g.type)
      m.userData.shared = true
      this.ground.add(m)
    }
  }

  private person(a: Actor, f: Stand) {
    const sx = Math.cos(a.facing), sy = Math.sin(a.facing), eight = a.look === 'hero'
    let view: View = Math.abs(sx) > Math.abs(sy) * 0.9 ? 'side' : sy > 0 ? 'front' : 'back'
    let left = view === 'side' && sx < 0
    if (eight) {
      // It holds a direction until well past the edge of it, or walking along an edge would flicker.
      const at = a.facing / (Math.PI / 4), off = f.dir < 0 ? 9 : Math.abs(((((at - f.dir) % 8) + 12) % 8) - 4)
      if (off > 0.62) f.dir = ((Math.round(at) % 8) + 8) % 8
      ;({ view, left } = TURN[f.dir])
    }
    const step = a.z > 0.05 && a.mood !== 'fallen' ? 1 : Math.hypot(a.vx, a.vy) > 0.25 ? Math.floor(a.stride * 3.1) % 4 : 0
    // The best loot shines through whoever carries it.
    const shine = Math.max(0, (a.traits?.loot ?? 0) - 2) * 0.3
    const key = `${a.look}/${a.region}/${view}/${left}/${step}/${shine}`
    let m = this.sprites.get(key)
    if (!m) {
      const p = paintCharacter(a.look, a.region, view, step, eight && left), map = texture((left ? p.mirror() : p).canvas())
      const body = new THREE.MeshLambertMaterial({ map, alphaTest: 0.5, side: THREE.DoubleSide })
      m = {
        body: shining(body, shine, true),
        ghost: new THREE.MeshBasicMaterial({ map, alphaTest: 0.5, color: 0x9fb4ff, depthFunc: THREE.GreaterDepth, depthWrite: false }),
      }
      this.sprites.set(key, m)
    }
    return m
  }

  /** The picture of a plant as a material, which the ambushers' cover shares with the rest of the greenery. */
  private leaf(type: PropType, region: number, variant: number): THREE.Material {
    const key = `${type}/${region}/${variant}`
    let mat = this.plants.get(key)
    if (!mat) this.plants.set(key, (mat = new THREE.MeshLambertMaterial({ map: texture(plant(type, region, variant).pixels.canvas()), alphaTest: 0.5, side: THREE.DoubleSide })))
    return mat
  }

  private stand(o: Actor, hero: boolean): Stand {
    let f = this.folk.get(o.id)
    if (f) return f
    const make = (order: number) => {
      const m = new THREE.Mesh(this.card, this.blob)
      m.renderOrder = order
      this.people.add(m)
      return m
    }
    f = { body: make(hero ? 2 : 0), ghost: hero ? make(1) : null, blob: new THREE.Mesh(this.flat, this.blob), born: this.clock, dir: -1 }
    f.body.castShadow = true
    this.people.add(f.blob)
    this.folk.set(o.id, f)
    return f
  }

  private pose(o: Actor, hero: boolean) {
    const f = this.stand(o, hero), ground = groundAt(this.area, o.x, o.y) * STEP
    if (o.mood === 'hidden') {
      const type = COVER[o.region], s = plant(type, o.region, 0), stir = this.clock - (this.stirs.get(o.id) ?? -9)
      f.body.material = this.leaf(type, o.region, 0)
      f.body.scale.set(s.pixels.w / PX, (s.pixels.h / PX) * 1.15, 1)
      f.body.position.set(o.x, ground - 0.04, o.y)
      f.body.rotation.z = stir < 0.5 ? Math.sin(stir * 45) * 0.16 * (1 - stir * 2) : 0
      f.blob.visible = false
      return
    }
    const mat = this.person(o, f)
    f.body.material = mat.body
    // It stretches as it bursts out or leaves the ground, and flattens as it lands or takes a blow.
    const pop = this.clock - (this.pops.get(o.id) ?? -9), wobble = pop < 0.3 ? Math.sin((pop / 0.3) * Math.PI) * 0.22 : 0
    const tall = o.stun > 0 ? 0.94 + Math.sin(this.clock * 22) * 0.03 : 1 + Math.max(-0.12, Math.min(0.16, o.vz * 0.02)) + wobble
    f.body.scale.set((SPRITE_W / PX) * o.size * (2 - tall), (SPRITE_H / PX) * 1.15 * o.size * tall, 1)
    f.body.position.set(o.x, ground + o.z - 0.04 * o.size, o.y)
    f.body.rotation.z = o.stun > 0 ? Math.sin(this.clock * 14) * 0.13 : 0
    if (o.traits?.behavior === 'flee') {
      const run = Math.min(1, Math.hypot(o.vx, o.vy) / 3)
      if (o.mood === 'flee') { f.body.position.y += Math.abs(Math.sin(o.stride * 4)) * 0.16 * run; f.body.rotation.z += Math.sin(o.stride * 4) * 0.1 * run }
      // Looking back, it quakes in its boots.
      if (o.mood === 'peek') f.body.position.x += Math.sin(this.clock * 75) * 0.035
      if (o.mood === 'trip') {
        const gone = TRIP - o.timer, down = Math.min(1, gone / 0.16) * Math.min(1, Math.max(0, o.timer) / 0.22)
        f.body.rotation.z = (Math.cos(o.facing) < 0 ? 1 : -1) * down * 1.4 + (gone > 0.35 && o.timer > 0.25 ? Math.sin(this.clock * 26) * 0.05 : 0)
        f.body.position.y += 0.12 * down
      }
    }
    if (f.ghost) { f.ghost.material = mat.ghost; f.ghost.position.copy(f.body.position); f.ghost.scale.copy(f.body.scale); f.ghost.visible = o.mood !== 'fallen' }
    f.blob.visible = o.z > 0.03
    f.blob.position.set(o.x, ground + 0.03, o.y)
    f.blob.scale.setScalar((0.95 - Math.min(0.35, o.z * 0.35)) * o.size)
  }

  /** The dead are thrown on their backs, sink away, and are gone. */
  private passing() {
    for (let i = this.dying.length - 1; i >= 0; i--) {
      const { f, since, x, y, z, way, size } = this.dying[i], t = (this.clock - since) / 0.5
      if (t >= 1) { this.people.remove(f.body, f.blob); this.dying.splice(i, 1); continue }
      const fall = Math.min(1, t / 0.4), sink = Math.max(0, (t - 0.55) / 0.45)
      f.body.rotation.z = way * fall * 1.5
      f.body.position.set(x + way * -0.5 * fall, groundAt(this.area, x, y) * STEP + z * (1 - fall) + Math.sin(fall * Math.PI) * 0.3 + 0.12 * size, y)
      f.body.scale.set((SPRITE_W / PX) * size * (1 - sink), (SPRITE_H / PX) * 1.15 * size * (1 - sink), 1)
      f.blob.visible = false
    }
  }

  /** How far out the camera is zoomed; 1 is as it starts. */
  get distance(): number { return this.near }

  /** How steeply the camera looks down, as rise over run. */
  get slope(): number { return Math.tan((this.pitch * Math.PI) / 180) }

  /** Takes note of what has just happened that shows in how things stand; the overlay draws the dust and sparks. */
  react(happenings: readonly Happening[]) {
    for (const h of happenings) {
      if (h.kind === 'pop' || h.kind === 'land' || h.kind === 'hit') this.pops.set(h.actor.id, this.clock)
      if (h.kind === 'rustle') this.stirs.set(h.actor.id, this.clock)
      if (h.kind === 'pop') this.shake = 0.3
      if (h.kind === 'parry') this.shake = 0.35
      if (h.kind === 'die') {
        const f = this.folk.get(h.actor.id), a = h.actor
        if (!f) continue
        this.folk.delete(a.id)
        this.dying.push({ f, since: this.clock, x: a.x, y: a.y, z: Math.max(0, a.z), way: Math.cos(a.facing) < 0 ? 1 : -1, size: a.size })
      }
      if (h.kind === 'hit') this.shake = Math.max(this.shake, 0.14)
    }
  }

  frame(sim: Sim, dt: number) {
    const me = sim.player, a = this.area
    this.clock += dt
    const seen = new Set<number>()
    for (const o of [me, ...sim.actors]) {
      if (Math.abs(o.x - me.x) + Math.abs(o.y - me.y) > 50) continue
      this.pose(o, o === me)
      seen.add(o.id)
    }
    for (const [id, f] of this.folk) if (!seen.has(id)) { this.people.remove(f.body, f.blob); if (f.ghost) this.people.remove(f.ghost); this.folk.delete(id) }

    this.passing()

    // The hero leans into a blow.
    const swung = sim.sinceSwing / SLASH.time, swept = sweptTo(sim.sinceSwing), lean = swung < 1 ? Math.sin(swung * Math.PI) * 0.22 : 0, hero = this.folk.get(me.id)!
    hero.body.position.x += Math.cos(sim.swungAt) * lean
    hero.body.position.z += Math.sin(sim.swungAt) * lean
    hero.ghost!.position.copy(hero.body.position)
    this.slash.visible = swept !== null
    if (swept !== null) {
      const m = this.slash.material as THREE.MeshBasicMaterial
      m.map = this.arcs[Math.floor(swung * this.arcs.length)]
      m.opacity = swung < 0.75 ? 1 : 0.6
      this.slash.position.set(me.x, groundAt(a, me.x, me.y) * STEP + me.z + SLASH.up, me.y)
      this.slash.rotation.y = -sim.swungAt
    }

    const l = LOOKS[this.look]
    const at = new THREE.Vector3(me.x + me.vx * 0.25, groundAt(a, me.x, me.y) * STEP + 0.7 + Math.max(0, me.z) * 0.35, me.y + me.vy * 0.25)
    if (this.fresh) { this.eye.copy(at); this.fresh = false }
    else this.eye.lerp(at, 1 - Math.exp(-dt * 5))
    this.pitch += (l.pitch - this.pitch) * (1 - Math.exp(-dt * 5))
    const p = (this.pitch * Math.PI) / 180, d = l.far * this.near
    this.camera.position.set(this.eye.x, this.eye.y + Math.sin(p) * d, this.eye.z + Math.cos(p) * d)
    this.camera.lookAt(this.eye)
    if (this.shake > 0) {
      this.shake -= dt
      const s = this.shake * 0.35
      this.camera.position.x += Math.sin(this.clock * 90) * s
      this.camera.position.y += Math.cos(this.clock * 77) * s
    }
    this.camera.updateMatrixWorld()

    const m = this.mood.update(a, me.x, me.y, dt)
    this.air.update(m, this.eye, dt, 2.7, 1.5)
    const haze = color(m.fog)
    this.fog.color.copy(haze)
    this.fog.near = d * (1.25 - m.haze * 0.9)
    this.fog.far = d * (3.4 - m.haze * 2.2)
    this.scene.background = haze
    this.lens.uniforms.amount.value = this.focus ? l.blur : 0
    this.lens.uniforms.tint.value.copy(color(m.sky))
    this.water?.tick(dt)
    this.composer.render(dt)
  }

  /** Leaves out what the player has chosen to do without. */
  apply(s: Settings) {
    this.focus = s.focus
    this.bloom.enabled = s.bloom
    this.air.sun.castShadow = s.shadows
    this.air.points.visible = s.motes
    const samples = s.smooth ? 4 : 0
    for (const t of [this.composer.renderTarget1, this.composer.renderTarget2]) if (t.samples !== samples) { t.samples = samples; t.dispose() }
    if (this.renderer.getPixelRatio() !== s.resolution) {
      this.renderer.setPixelRatio(s.resolution)
      this.composer.setPixelRatio(s.resolution)
    }
  }

  resize(w: number, h: number) {
    this.w = w
    this.h = h
    this.camera.aspect = w / h
    this.camera.updateProjectionMatrix()
    this.renderer.setSize(w, h)
    this.composer.setSize(w, h)
    this.lens.uniforms.size.value.set(w, h)
  }

  pick(px: number, py: number) { return pickGround(this.camera, (px / this.w) * 2 - 1, 1 - (py / this.h) * 2, (x, y) => groundAt(this.area, x, y) * STEP) }
  project(x: number, y: number, up: number) { return projectPoint(this.camera, this.w, this.h, x, groundAt(this.area, x, y) * STEP + up, y) }
  zoom(by: number) { this.near = Math.max(0.55, Math.min(1.7, this.near * (by > 0 ? 0.88 : 1.13))) }
  /** Steps through the camera's settings, and names the one now in use. */
  variant() { this.look = (this.look + 1) % LOOKS.length; return LOOKS[this.look].name }

  dispose() {
    clear(this.ground)
    for (const g of this.cliffs) g.dispose()
    this.composer.dispose()
    this.renderer.dispose()
    this.renderer.forceContextLoss()
    this.renderer.domElement.remove()
  }
}

function blobTexture(): THREE.Texture {
  const p = new Pixels(PX, PX)
  p.ellipse(8, 8, 7.5, 7.5, [16, 10, 28])
  return texture(p.canvas())
}

/** One moment of a sword's sweep, seen from above: a crescent to the right of the middle, bright at its leading edge. */
function slashTexture(n: number): THREE.Texture {
  const size = 50, p = new Pixels(size, size), from = -SLASH.half, to = sweptTo(((n + 0.5) / SLASH.frames) * SLASH.time)!
  for (let y = 0; y < size; y++)
    for (let x = 0; x < size; x++) {
      const u = x + 0.5 - size / 2, v = y + 0.5 - size / 2, d = Math.hypot(u, v), a = Math.atan2(v, u)
      if (a < from || a > to) continue
      const t = (a - from) / (to - from), thick = 2.5 + 9 * t * Math.sin(Math.min(1, (a + 1.35) / 2.7) * Math.PI)
      if (d < 23 && d > 23 - thick) p.set(x, y, d > 20.5 || t > 0.8 ? [255, 255, 255] : d > 18 ? [255, 226, 120] : [255, 168, 64])
    }
  return texture(p.outline(0.2).canvas())
}

/** An upright card standing on its bottom edge, lit as though it faced the sky so both sides look alike. */
function card(): THREE.BufferGeometry {
  const g = new THREE.PlaneGeometry(1, 1).translate(0, 0.5, 0)
  const n = g.getAttribute('normal')
  for (let i = 0; i < n.count; i++) n.setXYZ(i, 0, 0.86, 0.5)
  return g
}

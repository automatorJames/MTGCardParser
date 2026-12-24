import * as THREE from 'three'
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js'
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js'
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js'
import { ShaderPass } from 'three/addons/postprocessing/ShaderPass.js'
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js'
import { type Area, blockHeight, Ground, inside, type PropType } from '../world/area.ts'
import { hash2 } from '../world/rng.ts'
import type { Actor, Sim } from '../world/sim.ts'
import { paintCharacter, SPRITE_H, SPRITE_W, type View } from '../art/characters.ts'
import { groundColor, type Tile, tileOf, WATER } from '../art/ground.ts'
import { dungeonModel, houseModel, keepModel, Model, type Skin, townModel } from '../art/models.ts'
import { MOODS } from '../art/palette.ts'
import { lit, Pixels, type RGB } from '../art/pixels.ts'
import { plant, variantOf } from '../art/plants.ts'
import { MoodBlend } from './mood.ts'
import { Air, clear, color, pickGround, projectPoint, Water } from './three.ts'
import type { StyleView } from './view.ts'

// Style 3: flat pixel-art people and trees standing up in a lit 3D diorama, seen through a lens with a shallow focus.

const STEP = 0.5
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

export class HD2D implements StyleView {
  private readonly renderer: THREE.WebGLRenderer
  private readonly scene = new THREE.Scene()
  private readonly camera = new THREE.PerspectiveCamera(30, 1, 1, 90)
  private readonly composer: EffectComposer
  private readonly lens = new ShaderPass(Lens)
  private readonly bloom = new UnrealBloomPass(new THREE.Vector2(256, 256), 0.32, 0.55, 0.86)
  private readonly ground = new THREE.Group()
  private readonly people = new THREE.Group()
  private readonly folk = new Map<number, { body: THREE.Mesh; ghost: THREE.Mesh | null }>()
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
      glow: new THREE.MeshBasicMaterial({ vertexColors: true }),
    }
    this.card = card()
    this.composer = new EffectComposer(this.renderer, new THREE.WebGLRenderTarget(1, 1, { type: THREE.HalfFloatType, samples: 4 }))
    this.composer.addPass(new RenderPass(this.scene, this.camera))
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
        const bridge = t.kind === Ground.Bridge, lv = bridge ? 1 : a.level[j * a.w + i], y = lv * STEP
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
      m.receiveShadow = true
      this.ground.add(m)
      m.userData.shared = true
      this.cliffs.push(p.geometry)
    }
  }
  private readonly cliffs: THREE.BufferGeometry[] = []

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
      const s = plant(g.type, g.region, g.variant), key = `${g.type}/${g.region}/${g.variant}`
      let mat = this.plants.get(key)
      if (!mat) this.plants.set(key, (mat = new THREE.MeshLambertMaterial({ map: texture(s.pixels.canvas()), alphaTest: 0.5, side: THREE.DoubleSide })))
      const m = new THREE.InstancedMesh(this.card, mat, g.at.length)
      const big = g.type === 'peak' ? 1.05 : 1
      const w = (s.pixels.w / PX) * big, h = (s.pixels.h / PX) * big * 1.15, sink = ((s.pixels.h - s.ay - 1) / PX) * big
      g.at.forEach((p, i) => {
        const size = 0.9 + ((p.v * 37) % 1) * 0.25
        m.setMatrixAt(i, new THREE.Matrix4().compose(
          new THREE.Vector3(p.x, blockHeight(a, p.x, p.y) * STEP - sink, p.y), new THREE.Quaternion(),
          new THREE.Vector3(w * size, h * size, 1)))
      })
      m.computeBoundingSphere()
      m.castShadow = !['wheat', 'flowers', 'tuft', 'reeds'].includes(g.type)
      m.userData.shared = true
      this.ground.add(m)
    }
  }

  private person(a: Actor) {
    const sx = Math.cos(a.facing), sy = Math.sin(a.facing)
    const view: View = Math.abs(sx) > Math.abs(sy) * 0.9 ? 'side' : sy > 0 ? 'front' : 'back'
    const left = view === 'side' && sx < 0
    const step = Math.hypot(a.vx, a.vy) > 0.25 ? Math.floor(a.stride * 3.1) % 4 : 0
    const key = `${a.look}/${a.region}/${view}/${left}/${step}`
    let m = this.sprites.get(key)
    if (!m) {
      const p = paintCharacter(a.look, a.region, view, step), map = texture((left ? p.mirror() : p).canvas())
      m = {
        body: new THREE.MeshLambertMaterial({ map, alphaTest: 0.5, side: THREE.DoubleSide }),
        ghost: new THREE.MeshBasicMaterial({ map, alphaTest: 0.5, color: 0x9fb4ff, depthFunc: THREE.GreaterDepth, depthWrite: false }),
      }
      this.sprites.set(key, m)
    }
    return m
  }

  frame(sim: Sim, dt: number) {
    const me = sim.player, a = this.area
    const seen = new Set<number>()
    for (const o of [me, ...sim.actors]) {
      if (Math.abs(o.x - me.x) + Math.abs(o.y - me.y) > 50) continue
      const mat = this.person(o)
      let f = this.folk.get(o.id)
      if (!f) {
        const make = (order: number) => {
          const m = new THREE.Mesh(this.card, mat.body)
          m.scale.set(SPRITE_W / PX, (SPRITE_H / PX) * 1.15, 1)
          m.renderOrder = order
          this.people.add(m)
          return m
        }
        f = { body: make(o === me ? 2 : 0), ghost: o === me ? make(1) : null }
        f.body.castShadow = true
        this.folk.set(o.id, f)
      }
      f.body.material = mat.body
      f.body.position.set(o.x, blockHeight(a, o.x, o.y) * STEP - 0.04, o.y)
      if (f.ghost) { f.ghost.material = mat.ghost; f.ghost.position.copy(f.body.position) }
      seen.add(o.id)
    }
    for (const [id, f] of this.folk) if (!seen.has(id)) { this.people.remove(f.body); if (f.ghost) this.people.remove(f.ghost); this.folk.delete(id) }

    const l = LOOKS[this.look]
    const at = new THREE.Vector3(me.x + me.vx * 0.25, blockHeight(a, me.x, me.y) * STEP + 0.7, me.y + me.vy * 0.25)
    if (this.fresh) { this.eye.copy(at); this.fresh = false }
    else this.eye.lerp(at, 1 - Math.exp(-dt * 5))
    this.pitch += (l.pitch - this.pitch) * (1 - Math.exp(-dt * 5))
    const p = (this.pitch * Math.PI) / 180, d = l.far * this.near
    this.camera.position.set(this.eye.x, this.eye.y + Math.sin(p) * d, this.eye.z + Math.cos(p) * d)
    this.camera.lookAt(this.eye)
    this.camera.updateMatrixWorld()

    const m = this.mood.update(a, me.x, me.y, dt)
    this.air.update(m, this.eye, dt, 2.7, 1.5)
    const haze = color(m.fog)
    this.fog.color.copy(haze)
    this.fog.near = d * (1.25 - m.haze * 0.9)
    this.fog.far = d * (3.4 - m.haze * 2.2)
    this.scene.background = haze
    this.lens.uniforms.amount.value = l.blur
    this.lens.uniforms.tint.value.copy(color(m.sky))
    this.water?.tick(dt)
    this.composer.render(dt)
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

  axes() { return { rx: 1, ry: 0, ux: 0, uy: -1 } }
  pick(px: number, py: number) { return pickGround(this.camera, (px / this.w) * 2 - 1, 1 - (py / this.h) * 2, (x, y) => blockHeight(this.area, x, y) * STEP) }
  project(x: number, y: number, up: number) { return projectPoint(this.camera, this.w, this.h, x, blockHeight(this.area, x, y) * STEP + up, y) }
  zoom(by: number) { this.near = Math.max(0.55, Math.min(1.7, this.near * (by > 0 ? 0.88 : 1.13))) }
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

/** An upright card standing on its bottom edge, lit as though it faced the sky so both sides look alike. */
function card(): THREE.BufferGeometry {
  const g = new THREE.PlaneGeometry(1, 1).translate(0, 0.5, 0)
  const n = g.getAttribute('normal')
  for (let i = 0; i < n.count; i++) n.setXYZ(i, 0, 0.86, 0.5)
  return g
}

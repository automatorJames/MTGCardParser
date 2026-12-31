import { prowls } from '../world/mobs.ts'
import * as THREE from 'three'
import { type Blaze, Hues, PLAIN } from '../art/hues.ts'
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js'
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js'
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js'
import { ShaderPass } from 'three/addons/postprocessing/ShaderPass.js'
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js'
import { type Area, groundAt, Hurdle, type PropType, type Site, wetAt, tileAt } from '../world/area.ts'
import { hash2 } from '../world/rng.ts'
import { realm } from '../world/systems/territories.ts'
import { type Actor, GRAVITY, type Happening, type Interest, isActor, LEAP, REACH_TIME, type Sim, SLASH, slashFrame, STEP, SURFACE, sweptTo, TRIP, OOF } from '../world/sim.ts'
import { type BeastLook, type BeastView, beastOf, frameOf, heightOf, paintBeast, widthOf } from '../art/bestiary.ts'
import { ARM, CLICK, CROUCH, FINE, paintArm, paintCharacter, shoulder, SPLIT, SPRITE_H, SPRITE_W, TUCK, type View } from '../art/characters.ts'
import { REEL, SAT } from '../art/legs.ts'
import { Smoothing } from './smoothing.ts'
import type { Pose } from '../feet.ts'
import { gloom, lampAt } from '../world/day.ts'
import { houseModel } from '../art/houses/index.ts'
import { Model, type Skin } from '../art/models.ts'
import { MOODS } from '../art/palette.ts'
import { Pixels } from '../art/pixels.ts'
import { propArt } from '../art/props/index.ts'
import { plant, variantOf } from '../art/plants.ts'
import { isSolid, solidModel } from '../art/scenery.ts'
import type { Settings } from '../settings.ts'
import { buildingOf } from './buildings/index.ts'
import { insideOf } from './insides/index.ts'
import { type Inside, Kit } from './insides/inside.ts'
import type { Night } from '../world/systems/night.ts'
import { atHour, MoodBlend, strengths } from './mood.ts'
import { makeShows } from './shows/index.ts'
import { CLEARINGS, Clearings, moonlight, moonlit, type Seen, yielding } from './sight.ts'
import { makeSkins, PX, type Skins, texture } from './skins.ts'
import { settle, Still } from './still.ts'
import { CHUNK, terrain } from './terrain.ts'
import { Air, around, BLOOM_FROM_LIGHTS, cardShade, color, fleeting, pickGround, projectPoint, shining, Water } from './three.ts'

// The look of the game: flat pixel-art people and trees standing up in a lit 3D diorama, seen through a lens with a shallow focus.

/** How far out the camera starts, and how near and far it goes. Indoors it keeps to one distance (insides/). */
const START = 1.4, NEAREST = 0.55, FURTHEST = 2.3
const UP = new THREE.Vector3(0, 1, 0)
const LOOKS = [
  { name: 'diorama', pitch: 40, blur: 1, far: 19 },
  { name: 'low camera', pitch: 27, blur: 1.2, far: 17 },
  { name: 'sharp, no blur', pitch: 40, blur: 0, far: 19 },
  { name: 'high camera', pitch: 56, blur: 0.7, far: 21 },
]

const Lens = {
  uniforms: { tDiffuse: { value: null }, amount: { value: 1 }, size: { value: new THREE.Vector2(1, 1) }, tint: { value: new THREE.Color(1, 1, 1) }, moonlit: { value: 0 }, wild: { value: 0 }, sight: { value: 1 } },
  vertexShader: 'varying vec2 vUv; void main() { vUv = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }',
  fragmentShader: `
    uniform sampler2D tDiffuse; uniform float amount; uniform vec2 size; uniform vec3 tint; uniform float moonlit; uniform float wild; uniform float sight; varying vec2 vUv;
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
      // By the moon there is little color to be seen but blue, except in what a lamp lights.
      float warm = smoothstep(0.03, 0.3, c.r - c.b), grey = dot(c, vec3(0.3, 0.55, 0.15));
      c = mix(c, grey * vec3(0.72, 1.0, 1.72) + vec3(0.0, 0.002, 0.009), moonlit * 0.72 * (1.0 - warm));
      // Out in the wild at night one sees no further than about oneself, except what shines.
      float far = smoothstep(0.16, 0.62, length((vUv - vec2(0.5, 0.47)) * vec2(size.x / size.y, 1.0)) / sight);
      c *= 1.0 - wild * far * 0.72 * (1.0 - warm * 0.7);
      gl_FragColor = vec4(c * mix(tint * 0.55, vec3(1.0), v), 1.0);
    }`,
}

/** What stands for one actor: its picture, its shape seen through things, and the mark beneath it while it is in the air. */
interface Stand { landed: number; body: THREE.Mesh; ghost: THREE.Mesh | null; blob: THREE.Mesh; born: number; dir: number }

/** One picture of somebody, with what it takes to draw it, and when it was last shown. */
interface Sprite { at: number; body: THREE.MeshLambertMaterial; shade: THREE.Material; ghost: THREE.MeshBasicMaterial | null; ring: THREE.MeshBasicMaterial | null }
/** How many pictures of people and beasts are kept before those are let go of that haven't been seen for so many seconds. There are tens of thousands in all. */
const SPRITES = { most: 1500, idle: 60 }

/** The views that make up a full turn, by eighths from facing right and round by the front; the second half of each side is the first mirrored. */
const TURN: { view: View; left: boolean }[] = [
  { view: 'side', left: false }, { view: 'quarter', left: false }, { view: 'front', left: false }, { view: 'quarter', left: true },
  { view: 'side', left: true }, { view: 'away', left: true }, { view: 'back', left: false }, { view: 'away', left: false },
]

/** Everything built for one area. The overworld and the town last visited are kept, as building them takes a while. */
interface Stage {
  area: Area
  /** Whether its trees were made solid. */
  solid: boolean
  /** The ground in squares, called by their corners; what is built on it and what grows, by beds. */
  ground: Still
  buildings: Still
  greenery: Still
  /** The buildings, by what one does there. */
  built: THREE.Mesh[]
  /** Where each tree and rock is drawn, by its tile. */
  planted: Map<number, { mesh: THREE.InstancedMesh; i: number; base: THREE.Matrix4 }>
  /** Where the grass and the like is, by its tile, and how high what was cut of it stands, from 0 to 1. */
  soft: Map<number, { mesh: THREE.InstancedMesh; i: number }>
  cut: Map<number, { up: number; base: THREE.Matrix4 }>
  water: Water | null
  /** What bars the gates, which sinks into the ground when one is opened. */
  bars: THREE.Mesh[]
  /** How many of the changes to its land have been taken note of; the squares of ground there are, whether as the land is now or as it was; and the one that is being made. */
  noted: number
  laid: Map<string, 'new' | 'old'>
  making: { key: string; by: ReturnType<typeof terrain> } | null
}
/** How many tiles wide the squares are in which plants and buildings are kept. */
const BED = 32
const bedOf = (x: number, y: number) => `${Math.floor(x / BED)},${Math.floor(y / BED)}`
const stageFor = (area: Area, solid: boolean): Stage => ({ noted: area.changes?.length ?? 0, laid: new Map(), making: null, area, solid, ground: new Still(), buildings: new Still(), greenery: new Still(), built: [], planted: new Map(), soft: new Map(), cut: new Map(), water: null, bars: [] })
const layersOf = (o: Stage) => [o.ground, o.buildings, o.greenery]

/** How far from the player, in tiles, there has to be ground, as it may be seen or cast a shadow on what is; from how near on it is made beforehand, a few thousandths of a second to a frame; and how far off it is let go. */
const GROUND = { sight: 56, ahead: 104, gone: 160, share: 3 }

/** The light of the cursor: how far it reaches and how high it hangs, in tiles, and how strong it is by day, when the sun drowns most of it, and by night. */
const SPARK = { reach: 3.6, up: 0.9, day: 4, night: 2.6 }

/** The light about the player by night: how far it reaches, how strong it is, and where it hangs, so high and so far before them. */
const GLIM = { color: 0xffdcaa, reach: 5, strong: 2.8, up: 1.7, before: 0.6 }

/** What an ambusher lies in, in each land. */
const COVER: PropType[] = ['wheat', 'reeds', 'grave', 'rock', 'bush', 'heather', 'rock', 'bush', 'husk']

/** From how near, in tiles, those who are after the player are seen through what is before them, and from how near the player is as well. */
const SIGHT = { far: 9, fight: 5 }

/** How many pixels across the picture of a slash is. */
const ARC = 50

export class Diorama {
  private readonly renderer: THREE.WebGLRenderer
  private readonly scene = new THREE.Scene()
  private readonly camera = new THREE.PerspectiveCamera(30, 1, 1, 130)
  private readonly composer: EffectComposer
  private readonly smoothing = new Smoothing()
  private readonly lens = new ShaderPass(Lens)
  private readonly bloom = new UnrealBloomPass(new THREE.Vector2(256, 256), 0.5, 0.55, 0)
  private stage!: Stage
  private readonly stages: Stage[] = []
  private readonly people = new THREE.Group()
  private solid = true
  /** The trees now being shaken, by their tiles. */
  private readonly shaken = new Map<number, number>()
  private readonly folk = new Map<number, Stand>()
  private readonly blob = new THREE.MeshBasicMaterial({ map: blobTexture(), transparent: true, depthWrite: false, opacity: 0.5 })
  private readonly flat = new THREE.PlaneGeometry(1, 1).rotateX(-Math.PI / 2)
  private readonly slash: THREE.Mesh
  private readonly arcs = Array.from({ length: SLASH.frames }, (_, i) => slashTexture(i + 1))
  /** The same in the colors of the slash under way, painted as it opens. */
  private readonly hues = new Hues()
  private readonly blaze = { of: 0, frame: 0, colors: PLAIN, map: texture(new Pixels(ARC, ARC).canvas()) }
  private readonly pops = new Map<number, number>()
  /** Those who have just died, on their way out. */
  private readonly dying: { f: Stand; since: number; x: number; y: number; z: number; way: number; size: number; look: Actor['look'] }[] = []
  private readonly stirs = new Map<number, number>()
  private clock = 0
  private shake = 0
  private readonly still = matchMedia('(prefers-reduced-motion: reduce)')
  private readonly air: Air
  private readonly mood = new MoodBlend()
  private readonly skins: Skins
  /** The same for whatever stands about, and gives way to those who are to be seen. */
  private readonly things: Skins
  private readonly clearings = new Clearings()
  private readonly models = new Map<string, { skin: Skin; geometry: THREE.BufferGeometry }[]>()
  private readonly sprites = new Map<string, Sprite>()
  private readonly plants = new Map<string, { leaf: THREE.Material; shade: THREE.Material }>()
  /** The hero's striking arm, and its pictures by color and by which way it points. */
  private readonly arm: THREE.Mesh
  private readonly arms = new Map<string, THREE.Material>()
  /** The hero's legs, and how the hero stands, as last drawn. */
  private gait: Pose = { legs: 0, up: 0, tilt: 0, lean: 0, aside: 0, spin: 0 }
  /** Lamps along the streets, of which the nearest few cast light after dark. */
  /** The light the cursor casts on what lies under it. It is always there, though dark while there is no cursor, as a change in how many lights there are would hold everything up. */
  private readonly spark = new THREE.PointLight(0xffdc9a, 0, SPARK.reach, 1.1)
  /** A little light about the player by night, wherever there is no other. */
  private readonly glim = new THREE.PointLight(GLIM.color, 0, GLIM.reach, 1.2)
  private readonly lamps = Array.from({ length: 3 }, () => new THREE.PointLight(0xffb866, 0, 9, 1.4))
  private readonly card: THREE.BufferGeometry
  private readonly fog = new THREE.Fog(0xffffff, 20, 60)
  /** The inside the player is in, if they are, and how it is looked at. */
  private inside: { it: Inside; as: NonNullable<ReturnType<typeof insideOf>> } | null = null
  /** Whatever else is to be seen, each with what it has made for the area the player is in. */
  readonly shows = makeShows()
  private kits: Kit[] = []
  private sooty = false
  private area!: Area
  private look = 0
  /** How far through a flight across a dragon's chamber the player is. */
  private tumble = 0
  private oof: number | null = null
  private near = START
  /** What is picked out, the ring round it if it is a sprite, and the wash of light over it if it is a building. */
  private marked: Interest | null = null
  private readonly ring: THREE.Mesh
  /** The foam about the player's waist, and what keeps their silhouette from showing under water. */
  private readonly foam: THREE.Mesh
  private readonly waterline = new THREE.Plane(new THREE.Vector3(0, 1, 0), 100)
  private readonly wash = new THREE.MeshBasicMaterial({ color: 0xffdf9a, transparent: true, opacity: 0.2, blending: THREE.AdditiveBlending, depthWrite: false, fog: false })
  private readonly washed = new THREE.Group()
  private readonly rings = new Map<string, THREE.Material>()
  private readonly ray = new THREE.Raycaster()
  private pitch = LOOKS[0].pitch
  private focus = true
  /** How near the camera has come to what the player is made to watch, where 1 is as always. */
  private nearer = 1
  private w = 1
  private h = 1
  private readonly eye = new THREE.Vector3()
  /** Whether the camera is to be where the player is at once, and not to glide there. */
  fresh = true
  /** Whether the area has only just come into view, so that there is nothing yet to go on looking at. */
  private sudden = true
  private readonly views = [new THREE.Frustum(), new THREE.Matrix4()] as const
  private readonly shaders = new Set<object>()
  /** How many pictures there have been of the open. */
  private drawn = 0
  /** How many times as long as usual the player's jump lasts, if it is a long one. */
  private slow = 1

  constructor(host: HTMLElement) {
    this.renderer = new THREE.WebGLRenderer({ antialias: false, powerPreference: 'high-performance' })
    this.renderer.localClippingEnabled = true
    this.renderer.shadowMap.enabled = true
    this.renderer.shadowMap.type = THREE.PCFShadowMap
    host.appendChild(this.renderer.domElement)
    this.scene.add(this.people)
    this.scene.add(this.spark, this.glim)
    this.scene.fog = this.fog
    this.air = new Air(this.scene, new THREE.Vector3(-13, 22, 15), 26, 0.09)
    this.skins = makeSkins()
    this.things = makeSkins()
    for (const m of Object.values(this.things)) yielding(m)
    this.card = card()
    this.slash = new THREE.Mesh(this.flat, new THREE.MeshBasicMaterial({ map: this.arcs[0], transparent: true, depthWrite: false, side: THREE.DoubleSide }))
    // The picture's sweep is 23 pixels out of 50 from its middle.
    this.slash.scale.setScalar(SLASH.reach / (23 / 50))
    this.slash.visible = false
    this.scene.add(this.slash)
    this.arm = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), this.blob)
    { const n = this.arm.geometry.getAttribute('normal'); for (let i = 0; i < n.count; i++) n.setXYZ(i, 0, 0.86, 0.5) }
    this.arm.visible = false
    this.arm.renderOrder = 2
    this.scene.add(this.arm, ...this.lamps)
    this.ring = new THREE.Mesh(this.card, this.blob)
    this.ring.visible = false
    this.foam = new THREE.Mesh(this.flat, new THREE.MeshBasicMaterial({ map: foamTexture(), transparent: true, depthWrite: false }))
    this.foam.visible = false
    this.scene.add(this.ring, this.washed, this.foam)
    this.composer = new EffectComposer(this.renderer, new THREE.WebGLRenderTarget(1, 1, { type: THREE.HalfFloatType }))
    // Only the scene has edges to smooth, and it is always drawn into the second of the two, as they change places twice to a picture. The first is for what is done to the whole picture, and has no use for depth either.
    this.composer.renderTarget2.samples = this.smoothing.samples
    this.composer.renderTarget1.depthBuffer = false
    this.composer.addPass(new RenderPass(this.scene, this.camera))
    this.bloom.materialHighPassFilter.fragmentShader = BLOOM_FROM_LIGHTS
    this.composer.addPass(this.bloom)
    this.composer.addPass(this.lens)
    this.composer.addPass(new OutputPass())
    // Every shader made has been tried here, and to ask how it went holds the picture up until it is done.
    this.renderer.debug.checkShaderErrors = false
    this.renderer.domElement.addEventListener('webglcontextrestored', () => this.anew())
  }

  load(area: Area) {
    this.area = area
    this.fresh = true
    this.mood.reset()
    this.clearings.reset()
    this.settle()
    if (this.stage) this.scene.remove(...layersOf(this.stage).map(l => l.group))
    this.dying.length = 0
    this.sudden = true
    this.people.clear()
    this.folk.clear()
    this.mark(null)
    if (this.inside) { this.scene.remove(this.inside.it.group); this.inside.it.dispose() }
    this.inside = null
    for (const k of this.kits) { this.scene.remove(k.group); k.dispose() }
    this.kits = this.shows.map(s => { const kit = new Kit(this.skins, 0); this.scene.add(kit.group); s.load?.(area, kit); return kit })
    const known = this.stages.find(o => o.area === area)
    if (known) {
      this.stage = known
      this.scene.add(...layersOf(known).map(l => l.group))
      if (known.solid !== this.solid) this.plant()
      return
    }
    this.stage = stageFor(area, this.solid)
    const as = insideOf(area)
    if (as) {
      const it = as.make(area, this.skins)
      this.inside = { it, as }
      this.scene.add(it.group)
      this.stage.built.push(...it.built)
      return
    }
    // One of each kind is enough to keep.
    const old = this.stages.findIndex(o => o.area.kind === area.kind)
    if (old >= 0) this.strike(this.stages.splice(old, 1)[0])
    this.stages.push(this.stage)
    this.scene.add(...layersOf(this.stage).map(l => l.group))
    if (area.kind === 'world') {
      this.stage.water = new Water(SURFACE, PX)
      this.stage.ground.add('beyond', this.stage.water.sea(area))
    } else {
      // The land goes on all round it, but not beneath it, where there may be water or a hole.
      if (area.level.includes(0)) this.stage.water = new Water(SURFACE, PX)
      const apron = new THREE.Mesh(around(area.w, area.h, 150), new THREE.MeshLambertMaterial({ color: color(MOODS[area.region[0]].ground[0]) }))
      apron.position.y = STEP - 0.05
      apron.userData.painted = true
      this.stage.ground.add('beyond', apron)
    }
    for (const s of area.sites) this.raise(s)
    // Every house is one of a kind, so those of the last town are let go.
    if (area.houses.length) for (const [key, parts] of this.models) if (key.startsWith('house/')) { for (const p of parts) p.geometry.dispose(); this.models.delete(key) }
    area.houses.forEach((h, i) => this.place(`house/${i}`, () => houseModel(area, i), h.x, h.y, area.sites[i]))
    this.plant()
  }

  /** What something is made of, made once for all that are like it. */
  private model(key: string, make: () => Model) {
    let parts = this.models.get(key)
    if (!parts) { this.models.set(key, (parts = make().build())); for (const p of parts) fleeting(p.geometry, true) }
    return parts
  }

  private place(key: string, make: () => Model, x: number, y: number, site: Site) {
    for (const p of this.model(key, make)) {
      const m = new THREE.Mesh(p.geometry, this.things[p.skin])
      m.position.set(x, Math.max(1, groundAt(this.area, x, y)) * STEP, y)
      m.castShadow = m.receiveShadow = p.skin !== 'glow'
      m.userData.site = site
      this.stage.buildings.add(bedOf(x, y), m)
      this.stage.built.push(m)
    }
  }

  /** Puts up what stands at a site. */
  private raise(s: Site) {
    const b = buildingOf(s), { area } = this
    if (!b) return
    const key = `${s.kind}/${s.region}/${b.key?.(s, area) ?? ''}`
    this.place(key, () => b.model(s, area), s.x, s.y, s)
    if (!b.bars) return
    const from = this.stage.built.length
    this.place(`${key}/bars`, () => b.bars!(s), s.x, s.y, s)
    for (const bar of this.stage.built.slice(from)) { this.stage.bars.push(bar); if (!s.pass!.closed) bar.visible = false }
  }

  /** Takes note of what has changed of the land since it was drawn (Area.changes): the plants and the castle are drawn again at once, and the ground as lay comes to it. */
  private renew() {
    const o = this.stage, { area } = this, changes = area.changes ?? []
    if (o.noted === changes.length) return
    const beds = new Set<string>()
    for (const c of changes.slice(o.noted)) {
      for (const key of o.laid.keys()) { const [x, y] = key.split(',').map(Number); if (x < c.x + c.w && x + CHUNK > c.x && y < c.y + c.h && y + CHUNK > c.y) o.laid.set(key, 'old') }
      for (let y = Math.floor(c.y / BED); y * BED < c.y + c.h; y++) for (let x = Math.floor(c.x / BED); x * BED < c.x + c.w; x++) beds.add(`${x},${y}`)
      const seat = area.sites[area.territories![c.id - 1].seat]
      for (const m of o.built) if (m.userData.site === seat) m.removeFromParent()
      o.built = o.built.filter(m => m.userData.site !== seat)
      this.raise(seat)
    }
    o.noted = changes.length
    o.making = null
    this.plant(beds)
  }

  /** Sees to it that there is ground wherever any may be seen from these spots, makes some more of what lies ahead, and lets go of what is far behind. at once: what has changed of it is to be there now, and not when it is ready. */
  private lay(about: readonly { x: number; y: number }[], atOnce: boolean) {
    const o = this.stage, { area } = this, wanted: { key: string; far: number }[] = []
    if (this.inside) return
    for (let y = 0; y < area.h; y += CHUNK) for (let x = 0; x < area.w; x += CHUNK) {
      const key = `${x},${y}`, is = o.laid.get(key), far = Math.min(...about.map(p => Math.hypot(Math.max(x - p.x, 0, p.x - x - CHUNK), Math.max(y - p.y, 0, p.y - y - CHUNK))))
      if (is && far > GROUND.gone) { this.dig(o, key); continue }
      if (is === 'new' || far > GROUND.ahead) continue
      if (far < GROUND.sight && (!is || atOnce)) { while (!this.till(key)); continue }
      wanted.push({ key, far })
    }
    if (!wanted.length) return
    const key = o.making && wanted.some(w => w.key === o.making!.key) ? o.making.key : wanted.sort((a, b) => a.far - b.far)[0].key, from = performance.now()
    while (!this.till(key) && performance.now() - from < GROUND.share);
  }

  /** Goes on for a moment with one square of the ground, and says whether it is done. */
  private till(key: string): boolean {
    const o = this.stage, [x, y] = key.split(',').map(Number)
    if (o.making?.key !== key) o.making = { key, by: terrain(this.area, x, y, this.skins, o.water) }
    const { done, value } = o.making.by.next()
    if (!done) return false
    o.making = null
    this.dig(o, key)
    for (const m of value) {
      o.ground.add(key, m)
      const { map } = m.material as THREE.MeshLambertMaterial
      if (m.userData.painted && map) this.renderer.initTexture(map)
    }
    o.laid.set(key, 'new')
    return true
  }

  /** Takes a square of the ground away. */
  private dig(o: Stage, key: string) {
    for (const m of o.ground.take(key)) { m.geometry.dispose(); if (m.userData.painted) (m.material as THREE.Material).dispose() }
    o.laid.delete(key)
  }

  /** Takes an area apart that won't be shown again. What is built is of models that are kept. */
  private strike(o: Stage) {
    for (const key of [...o.laid.keys(), 'beyond']) this.dig(o, key)
    for (const m of o.greenery.all) uproot(m)
    o.water?.stuff.dispose()
    o.making = null
  }

  /** The graphics card has lost all it had. Most of it is put back by itself, but the ground and the models were kept nowhere else. */
  private anew() {
    for (const o of this.stages.splice(0)) this.strike(o)
    for (const parts of this.models.values()) for (const p of parts) p.geometry.dispose()
    this.models.clear()
    this.shaders.clear()
    this.drawn = 0
    this.load(this.area)
  }

  /** Draws all that grows, or only what does in some of the beds, which are squares of so many tiles. */
  private plant(only?: ReadonlySet<string>) {
    const a = this.area, { greenery, planted } = this.stage
    this.settle()
    for (const bed of only ?? greenery.names) for (const m of greenery.take(bed)) uproot(m)
    const { soft, cut } = this.stage
    if (!only) { planted.clear(); soft.clear(); cut.clear() }
    else for (const k of [...planted.keys()]) if (only.has(bedOf(k % a.w, Math.floor(k / a.w)))) planted.delete(k)
    if (only) for (const of of [soft, cut]) for (const k of [...of.keys()]) if (only.has(bedOf(k % a.w, Math.floor(k / a.w)))) of.delete(k)
    this.stage.solid = this.solid
    const groups = new Map<string, { bed: string; type: PropType; region: number; variant: number; at: { x: number; y: number; v: number }[] }>()
    for (const p of a.props) {
      const bed = bedOf(p.x, p.y)
      if (only && !only.has(bed)) continue
      const variant = variantOf(p.v), key = `${bed}/${p.type}/${p.region}/${variant}`
      let g = groups.get(key)
      if (!g) groups.set(key, (g = { bed, type: p.type, region: p.region, variant, at: [] }))
      g.at.push(p)
    }
    for (const g of groups.values()) {
      if (isSolid(g.type, this.solid)) {
        const { geometry, skin } = this.scenery(g.type, g.region, g.variant), m = new THREE.InstancedMesh(geometry, this.things[skin], g.at.length)
        g.at.forEach((p, i) => m.setMatrixAt(i, new THREE.Matrix4().compose(
          new THREE.Vector3(p.x, groundAt(a, p.x, p.y) * STEP, p.y), new THREE.Quaternion().setFromAxisAngle(UP, ((p.v * 53) % 1) * Math.PI * 2), new THREE.Vector3().setScalar(0.9 + ((p.v * 37) % 1) * 0.25))))
        m.computeBoundingSphere()
        this.note(m, g.at)
        m.castShadow = m.receiveShadow = true
        greenery.add(g.bed, m)
        continue
      }
      const s = plant(g.type, g.region, g.variant)
      const { leaf, shade } = this.leaf(g.type, g.region, g.variant), m = new THREE.InstancedMesh(this.card, leaf, g.at.length)
      m.customDepthMaterial = shade
      const big = g.type === 'peak' ? 1.05 : 1
      const w = (s.pixels.w / PX) * big, h = (s.pixels.h / PX) * big * 1.15, sink = ((s.pixels.h - s.ay - 1) / PX) * big
      g.at.forEach((p, i) => {
        const size = 0.9 + ((p.v * 37) % 1) * 0.25
        m.setMatrixAt(i, new THREE.Matrix4().compose(
          new THREE.Vector3(p.x, groundAt(a, p.x, p.y) * STEP - sink, p.y), new THREE.Quaternion(),
          new THREE.Vector3(w * size, h * size, 1)))
      })
      m.computeBoundingSphere()
      this.note(m, g.at)
      m.castShadow = !['wheat', 'flowers', 'tuft', 'reeds', 'heather', 'wires'].includes(g.type) && !propArt(g.type)?.shadeless
      if (g.type === 'lamp') this.kindle(g.at, g.bed)
      greenery.add(g.bed, m)
    }
  }

  /** Puts a light in each street lamp's glass. */
  private kindle(at: { x: number; y: number; v: number }[], bed: string) {
    for (const p of at) {
      const size = 0.9 + ((p.v * 37) % 1) * 0.25, m = new Model()
      m.box(-0.16, 0, -0.03, 0.32, 0.36, 0.06, [255, 226, 150], 'glow')
      const glass = new THREE.Mesh(m.build()[0].geometry, this.skins.glow)
      glass.position.set(p.x, groundAt(this.area, p.x, p.y) * STEP + 1.42 * size * 1.15, p.y + 0.04)
      glass.userData.own = true
      this.stage.greenery.add(bed, glass)
    }
  }

  /** The legs of someone in the air, or just down: the hero makes something of it when there is something to clear. */
  private poise(a: Actor, f: Stand, trick: number): number | null {
    if (this.oof !== null && a.look === 'hero') return a.z > 0.05 && this.oof < 0.6 ? REEL : this.oof < OOF - 0.16 ? SAT : CROUCH
    if (a.mood === 'fallen' || a.mood === 'trip') return null
    if (a.z > 0.05 && !(a.vz === 0)) {
      const v = a.vz * (a.look === 'hero' ? this.slow : 1)
      if (Math.abs(v) > 4.6) return 1
      return trick === 1 ? TUCK : trick === 2 ? (v < 1.6 && v > -2.6 ? CLICK : SPLIT) : 1
    }
    // Knees give for a moment as they take the weight, and less if there is running to be done.
    return this.clock - f.landed < (Math.hypot(a.vx, a.vy) > 1 ? 0.07 : 0.12) ? CROUCH : null
  }

  private person(a: Actor, f: Stand, reach: boolean, trick: number, struck: boolean) {
    const sx = Math.cos(a.facing), sy = Math.sin(a.facing), eight = a.look === 'hero'
    let view: View = Math.abs(sx) > Math.abs(sy) * 0.9 ? 'side' : sy > 0 ? 'front' : 'back'
    let left = view === 'side' && sx < 0
    if (eight) {
      // It holds a direction until well past the edge of it, or walking along an edge would flicker.
      const at = a.facing / (Math.PI / 4), off = f.dir < 0 ? 9 : Math.abs(((((at - f.dir) % 8) + 12) % 8) - 4)
      if (off > 0.62) f.dir = ((Math.round(at) % 8) + 8) % 8
      ;({ view, left } = TURN[(f.dir + this.gait.spin) % 8])
    }
    const beast = beastOf(a.look)
    const step = a.pose ?? (beast ? null : this.poise(a, f, trick)) ?? (eight ? this.gait.legs : a.mood === 'fume' && a.antic === 'stamp' && a.stun <= 0 ? (Math.floor(this.clock * 7) % 2) * 2 + 1 : beast?.flies ? Math.floor(this.clock * (Math.hypot(a.vx, a.vy) > 1.6 ? 9 : 5.5) + a.id * 1.7) % 4 : Math.hypot(a.vx, a.vy) > 0.25 ? Math.floor(a.stride * 3.1) % 4 : 0)
    // The best loot shines through whoever carries it.
    const shine = Math.max(0, (a.traits?.loot ?? 0) - 2) * 0.3 + (beast?.glow ?? 0)
    const sooty = eight && this.sooty
    const key = `${a.look}/${a.region}/${a.variant}/${view}/${left}/${step}/${reach}/${shine}/${sooty}/${struck}`
    let m = this.sprites.get(key)
    if (!m) {
      if (this.sprites.size >= SPRITES.most) this.unseen()
      const drawn = beast ? paintBeast(a.look as BeastLook, view as BeastView, step) : paintCharacter(a.look, a.region, view, step, eight && left, reach, a.variant, struck), p = left ? drawn.mirror() : drawn, map = texture(p.canvas())
      const body = new THREE.MeshLambertMaterial({ map, alphaTest: 0.5, side: THREE.DoubleSide, color: sooty ? 0x5e5560 : 0xffffff })
      m = {
        at: 0,
        shade: cardShade(),
        body: moonlit(shining(body, shine, true)),
        ghost: eight ? moonlit(new THREE.MeshBasicMaterial({ map: texture(p.shadow().canvas()), alphaTest: 0.5, depthFunc: THREE.GreaterDepth, depthWrite: false, clippingPlanes: [this.waterline] }), true)
          // A courier in the thick of a wood shows through it, or no one would see it struggle.
          : a.traits?.behavior === 'flee' ? new THREE.MeshBasicMaterial({ map, alphaTest: 0.5, color: 0xd8cfb4, depthFunc: THREE.GreaterDepth, depthWrite: false }) : null,
        ring: a.look === 'villager' || a.traits?.behavior === 'guard' ? ringed(p, beast ? 1 : FINE) : null,
      }
      this.sprites.set(key, m)
    }
    m.at = this.clock
    return m
  }

  /** Lets go of the pictures of those who haven't been about for a while. */
  private unseen() {
    for (const [key, m] of this.sprites) {
      if (this.clock - m.at < SPRITES.idle) continue
      for (const it of [m.body, m.ghost, m.ring]) { it?.map?.dispose(); it?.dispose() }
      m.shade.dispose()
      this.sprites.delete(key)
    }
  }

  /** The picture of a plant as a material, which the ambushers' cover shares with the rest of the greenery. */
  private leaf(type: PropType, region: number, variant: number): { leaf: THREE.Material; shade: THREE.Material } {
    const key = `${type}/${region}/${variant}`
    let mat = this.plants.get(key)
    if (!mat) this.plants.set(key, (mat = { shade: cardShade(), leaf: yielding(new THREE.MeshLambertMaterial({ map: texture(plant(type, region, variant).pixels.canvas()), alphaTest: 0.5, side: THREE.DoubleSide })) }))
    return mat
  }

  private note(mesh: THREE.InstancedMesh, at: { x: number; y: number }[]) {
    at.forEach((p, i) => {
      const k = tileAt(this.area, p.x, p.y)
      if (!this.area.blocked[k] && this.area.hurdle[k] !== Hurdle.Low) { this.stage.soft.set(k, { mesh, i }); return }
      const base = new THREE.Matrix4()
      mesh.getMatrixAt(i, base)
      this.stage.planted.set(k, { mesh, i, base })
    })
  }

  /** Squashes what grows on a tile, down to flat at 0, and lets it up again, at 1. */
  press(k: number, up: number) {
    const it = this.stage.planted.get(k)
    if (!it || this.shaken.has(k)) return
    it.mesh.setMatrixAt(it.i, it.base.clone().multiply(new THREE.Matrix4().makeScale(0.85 + up * 0.15, 0.07 + up * 0.93, 0.85 + up * 0.15)))
    it.mesh.instanceMatrix.needsUpdate = true
  }

  /** Cuts what grows softly on a tile down to so much of its height, or lets it grow back. */
  mow(k: number, up: number) {
    const { soft, cut } = this.stage, it = soft.get(k)
    if (!it) return
    let was = cut.get(k)
    if (!was) { if (up === 1) return; was = { up: 1, base: new THREE.Matrix4() }; it.mesh.getMatrixAt(it.i, was.base); cut.set(k, was) }
    if (was.up === up) return
    was.up = up
    it.mesh.setMatrixAt(it.i, was.base.clone().multiply(new THREE.Matrix4().makeScale(1, up, 1)))
    it.mesh.instanceMatrix.needsUpdate = true
    if (up === 1) cut.delete(k)
  }

  /** Sets upright whatever was still swaying. */
  private settle() {
    for (const k of this.shaken.keys()) { const { mesh, i, base } = this.stage.planted.get(k)!; mesh.setMatrixAt(i, base); mesh.instanceMatrix.needsUpdate = true }
    this.shaken.clear()
  }

  /** Sways whatever someone is forcing their way through. */
  private sway() {
    for (const [k, since] of this.shaken) {
      const t = this.clock - since, { mesh, i, base } = this.stage.planted.get(k)!, over = t > 0.6
      const m = base.clone()
      if (!over) {
        const at = new THREE.Vector3().setFromMatrixPosition(base)
        m.premultiply(new THREE.Matrix4().makeTranslation(-at.x, -at.y, -at.z)).premultiply(new THREE.Matrix4().makeRotationZ(Math.sin(t * 34) * 0.1 * (1 - t / 0.6))).premultiply(new THREE.Matrix4().makeTranslation(at.x, at.y, at.z))
      } else this.shaken.delete(k)
      mesh.setMatrixAt(i, m)
      mesh.instanceMatrix.needsUpdate = true
    }
  }

  /** A tree or a rock as a solid thing, which is all of one skin. */
  private scenery(type: PropType, region: number, variant: number) {
    const parts = this.model(`solid/${type}/${region}/${variant}`, () => solidModel(type, region, variant))
    if (parts.length !== 1) throw new Error(`A solid ${type} is to be of one skin, and has ${parts.length} (art/props).`)
    return parts[0]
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
    f = { body: make(hero ? 2 : 0), ghost: hero || o.traits?.behavior === 'flee' ? make(1) : null, blob: new THREE.Mesh(this.flat, this.blob), born: this.clock, landed: -9, dir: -1 }
    f.body.castShadow = true
    this.people.add(f.blob)
    this.folk.set(o.id, f)
    return f
  }

  /** The slash as far as it has opened: the plain one, or for one that follows in time upon another, in colors of its own. */
  private colored(frame: number, sim: Sim): THREE.Texture {
    const b = this.blaze
    if (b.of !== sim.blows) { b.of = sim.blows; b.frame = 0; b.colors = this.hues.next(sim.streak) }
    if (b.colors === PLAIN) return this.arcs[frame - 1]
    if (b.frame !== frame) {
      b.frame = frame
      const canvas = b.map.image as HTMLCanvasElement
      canvas.getContext('2d')!.putImageData(new ImageData(slashPixels(frame, b.colors).data, ARC, ARC), 0, 0)
      b.map.needsUpdate = true
    }
    return b.map
  }

  private pose(o: Actor, hero: boolean, reach: boolean, trick = 0, struck = false) {
    const f = this.stand(o, hero), ground = groundAt(this.area, o.x, o.y) * STEP
    f.body.customDepthMaterial = undefined
    if (o.mood === 'hidden') {
      const type = COVER[o.region], s = plant(type, o.region, 0), stir = this.clock - (this.stirs.get(o.id) ?? -9)
      // It must be made just as the rest of its kind are, or it would give itself away.
      if (isSolid(type, this.solid)) {
        const { geometry, skin } = this.scenery(type, o.region, 0)
        f.body.geometry = geometry
        f.body.material = this.things[skin]
        f.body.scale.setScalar(1)
        f.body.rotation.y = o.id
        f.body.position.set(o.x, ground, o.y)
      } else {
        f.body.geometry = this.card
        const { leaf, shade } = this.leaf(type, o.region, 0)
        f.body.material = leaf
        f.body.customDepthMaterial = shade
        f.body.scale.set(s.pixels.w / PX, (s.pixels.h / PX) * 1.15, 1)
        f.body.rotation.y = 0
        f.body.position.set(o.x, ground - 0.04, o.y)
      }
      f.body.rotation.z = stir < 0.4 ? Math.sin(stir * 32) * 0.055 * (1 - stir * 2.5) : 0
      f.blob.visible = false
      return
    }
    const mat = this.person(o, f, reach, trick, struck)
    f.body.customDepthMaterial = mat.shade
    f.body.geometry = this.card
    f.body.rotation.y = 0
    f.body.material = mat.body
    // It stretches as it bursts out or takes a blow. In a jump it hardly does: what is seen of that is in the legs.
    const pop = this.clock - (this.pops.get(o.id) ?? -9), wobble = pop < 0.3 ? Math.sin((pop / 0.3) * Math.PI) * 0.22 : 0
    const tall = o.stun > 0 ? 0.94 + Math.sin(this.clock * 22) * 0.03 : 1 + Math.max(-0.03, Math.min(0.05, o.vz * 0.008)) + wobble
    const frame = frameOf(o.look), hover = beastOf(o.look)?.flies ? (0.16 + Math.sin(this.clock * 3.1 + o.id) * 0.07) * o.size * (o.stun > 0 ? 0.3 : 1) : 0
    f.body.scale.set((frame.w / PX) * frame.k * o.size * (2 - tall), (frame.h / PX) * frame.k * 1.15 * o.size * tall, 1)
    f.body.position.set(o.x, ground + o.z + hover - 0.04 * o.size, o.y)
    f.body.rotation.z = o.stun > 0 ? Math.sin(this.clock * 14) * 0.13 : 0
    if (hero) {
      f.body.position.x += this.gait.aside
      f.body.position.y += this.gait.up
      f.body.rotation.z += this.gait.tilt - this.gait.lean * Math.cos(o.facing)
    }
    // Thrown back off a rock, head first, and then swaying where it sits.
    if (hero && this.oof !== null) {
      const away = Math.abs(Math.cos(o.facing)) > 0.3 ? Math.sign(Math.cos(o.facing)) : 0.4, sat = this.oof - 0.4
      f.body.rotation.z = away * (o.z > 0.05 ? Math.min(0.32, this.oof * 2) : sat < 0.5 ? Math.sin(this.clock * 9) * 0.035 : 0)
    }
    // Head over heels.
    if (hero && this.tumble > 0) { f.body.rotation.z = -this.tumble * Math.PI * 4; f.body.position.y += 0.5 }
    // Surging, a mob throws itself forward; flagging, it sags.
    if (o.mood === 'chase' && o.stun <= 0 && prowls(o.traits)) {
      f.body.rotation.z = -Math.sign(o.vx) * Math.min(1, Math.abs(o.vx) / 3) * Math.max(-0.4, Math.min(1, (o.gaitPace - 1) * 2)) * 0.2
      if (o.gait === 'flag') f.body.scale.y *= 0.95 + Math.sin(this.clock * 15) * 0.03
    }
    if (o.mood === 'fume' && o.stun <= 0) {
      const beat = Math.sin(this.clock * 22), left = Math.cos(o.facing) < 0 ? 1 : -1
      if (o.antic === 'stamp') { f.body.rotation.z = beat * 0.1; f.body.position.y += Math.abs(beat) * 0.07 }
      if (o.antic === 'huff') { const heave = Math.sin(this.clock * 10) * 0.08; f.body.scale.y *= 1 + heave; f.body.scale.x *= 1 - heave }
      // It leans at the player, shaking with rage.
      if (o.antic === 'glare') { f.body.rotation.z = left * 0.14; f.body.position.x += Math.sin(this.clock * 80) * 0.03 }
    }
    if (o.traits?.behavior === 'flee') {
      const run = Math.min(1, Math.hypot(o.vx, o.vy) / 3)
      if (o.mood === 'flee') { f.body.position.y += Math.abs(Math.sin(o.stride * 4)) * 0.16 * run; f.body.rotation.z += Math.sin(o.stride * 4) * 0.1 * run }
      // Looking back, it quakes in its boots.
      if (o.mood === 'peek') f.body.position.x += Math.sin(this.clock * 75) * 0.035
      // Pulled thin, it tugs itself this way and that.
      if (o.mood === 'squeeze') {
        const tug = Math.sin(this.clock * 27)
        f.body.rotation.z = tug * 0.24
        f.body.position.x += tug * 0.05
        f.body.scale.x *= 0.8 - Math.abs(tug) * 0.08
        f.body.scale.y *= 1.06 + Math.cos(this.clock * 27) * 0.09
      }
      if (o.mood === 'trip') {
        const gone = TRIP - o.timer, down = Math.min(1, gone / 0.16) * Math.min(1, Math.max(0, o.timer) / 0.22)
        f.body.rotation.z = (Math.cos(o.facing) < 0 ? 1 : -1) * down * 1.4 + (gone > 0.35 && o.timer > 0.25 ? Math.sin(this.clock * 26) * 0.05 : 0)
        f.body.position.y += 0.12 * down
      }
    }
    if (o === this.marked && mat.ring) this.encircle(mat.ring, f.body, frame.w, frame.h, beastOf(o.look) ? 1 : FINE)
    if (f.ghost && mat.ghost) { f.ghost.material = mat.ghost; f.ghost.position.copy(f.body.position); f.ghost.scale.copy(f.body.scale); f.ghost.rotation.copy(f.body.rotation); f.ghost.visible = hero ? o.mood !== 'fallen' : o.mood === 'squeeze' }
    f.blob.visible = hover > 0 || o.z > (hero && wetAt(this.area, o.x, o.y) ? SURFACE : 0.03)
    const wet = hero && wetAt(this.area, o.x, o.y)
    f.blob.position.set(o.x, ground + 0.03 + (wet ? SURFACE : 0), o.y)
    f.blob.scale.setScalar((0.95 - Math.min(0.35, o.z * 0.35)) * o.size)
  }

  /** Who is to be seen whatever stands before them: those who are after the player near by, nearest first, and the player too once one is close. */
  private fights(sim: Sim): Seen[] {
    const me = sim.player
    if (this.area.kind !== 'world') return []
    const off = (a: Actor) => Math.hypot(a.x - me.x, a.y - me.y), robbers = sim.system<Night>('night').robbers
    // One that lies in wait isn't given away.
    const foes = sim.actors.filter(a => off(a) < SIGHT.far && (robbers.some(r => r.a === a && r.doing !== 'lurk') || (a.traits && a.mood === 'chase'))).sort((a, b) => off(a) - off(b)).slice(0, CLEARINGS - 1)
    const seen = (a: Actor): Seen => { const ground = groundAt(this.area, a.x, a.y) * STEP, tall = heightOf(a.look) * a.size, wide = widthOf(a.look) * a.size; return { id: a.id, x: a.x, y: ground + Math.max(0, a.z) + tall / 2, z: a.y, wide: Math.min(wide, 2.6), tall: Math.min(tall, 3.2), ground } }
    return foes.length ? [...foes.map(seen), ...(off(foes[0]) < SIGHT.fight ? [seen(me)] : [])] : []
  }

  /** The dead are thrown on their backs, sink away, and are gone. */
  private passing() {
    for (let i = this.dying.length - 1; i >= 0; i--) {
      const { f, since, x, y, z, way, size, look } = this.dying[i], t = (this.clock - since) / 0.5, { w, h, k } = frameOf(look)
      if (t >= 1) { this.people.remove(f.body, f.blob); this.dying.splice(i, 1); continue }
      const fall = Math.min(1, t / 0.4), sink = Math.max(0, (t - 0.55) / 0.45)
      f.body.rotation.z = way * fall * 1.5
      f.body.position.set(x + way * -0.5 * fall, groundAt(this.area, x, y) * STEP + z * (1 - fall) + Math.sin(fall * Math.PI) * 0.3 + 0.12 * size, y)
      f.body.scale.set((w / PX) * k * size * (1 - sink), (h / PX) * k * 1.15 * size * (1 - sink), 1)
      f.blob.visible = false
    }
  }

  /** How far out the camera is zoomed. */
  get distance(): number { return this.inside?.as.distance ?? this.near }

  /** How steeply the camera looks down, as rise over run. */
  get slope(): number { return Math.tan((this.pitch * Math.PI) / 180) }

  /** Puts a ring round a sprite of so many pixels, wherever its card stands. */
  private encircle(m: THREE.Material, card: { position: THREE.Vector3; scale: THREE.Vector3; rotation: THREE.Euler }, w: number, h: number, wide = 1) {
    this.ring.visible = true
    this.ring.material = m
    this.ring.scale.set((card.scale.x * (w + wide * 2)) / w, (card.scale.y * (h + wide * 2)) / h, 1)
    this.ring.position.copy(card.position)
    this.ring.position.y -= (card.scale.y * wide) / h
    this.ring.rotation.copy(card.rotation)
  }

  /** Picks something out from everything round it, or nothing. */
  mark(it: Interest | null) {
    if (it === this.marked) return
    this.marked = it
    this.washed.clear()
    if (!it || isActor(it)) return
    for (const m of this.stage.built) {
      if (m.userData.site !== it) continue
      const over = new THREE.Mesh(m.geometry, this.wash)
      over.userData.of = m
      m.updateWorldMatrix(true, false)
      over.matrixAutoUpdate = false
      over.matrix.copy(m.matrixWorld)
      this.washed.add(over)
    }
  }

  /** Rings a marked thing that stands among the plants. */
  private markThing() {
    const it = this.marked
    // A room is small, and what is marked in it may be moving.
    if (this.inside) for (const o of this.washed.children) o.matrix.copy((o.userData.of as THREE.Object3D).matrixWorld)
    this.wash.opacity = (0.17 + Math.sin(this.clock * 5) * 0.05) * (this.inside?.as.follows ? 0.45 : 1)
    if (!it || isActor(it) || it.kind !== 'thing') return
    const p = this.area.props.find(o => o.x === it.x && o.y === it.y)
    // One that is always solid is not a picture to be ringed.
    if (!p || isSolid(p.type, false)) return
    const variant = variantOf(p.v), key = `${p.type}/${p.region}/${variant}`, { pixels, ay } = plant(p.type, p.region, variant)
    let m = this.rings.get(key)
    if (!m) this.rings.set(key, (m = ringed(pixels)))
    const size = 0.9 + ((p.v * 37) % 1) * 0.25
    const position = new THREE.Vector3(p.x, groundAt(this.area, p.x, p.y) * STEP - (pixels.h - ay - 1) / PX, p.y)
    this.encircle(m, { position, scale: new THREE.Vector3((pixels.w / PX) * size, (pixels.h / PX) * 1.15 * size, 1), rotation: new THREE.Euler() }, pixels.w, pixels.h)
  }

  /** The building under a point on the screen, and how far south the point on it lies. */
  over(px: number, py: number): { site: Site; y: number } | null {
    this.ray.setFromCamera(new THREE.Vector2((px / this.w) * 2 - 1, 1 - (py / this.h) * 2), this.camera)
    const hit = this.ray.intersectObjects(this.stage.built, false)[0]
    return hit ? { site: hit.object.userData.site as Site, y: hit.point.z } : null
  }

  /** Takes note of what has just happened that shows in how things stand; the overlay draws the dust and sparks. */
  react(happenings: readonly Happening[]) {
    for (const h of happenings) {
      if (h.kind === 'pop' || h.kind === 'ambush' || h.kind === 'hit' || h.kind === 'bounce') this.pops.set(h.actor.id, this.clock)
      if (h.kind === 'land') { const f = this.folk.get(h.actor.id); if (f) f.landed = this.clock }
      if (h.kind === 'rustle') this.stirs.set(h.actor.id, this.clock)
      if (h.kind === 'pop' || h.kind === 'ambush') this.shake = 0.3
      if (h.kind === 'sneeze') this.shake = 0.7
      this.inside?.it.happened?.(h)
      if (h.kind === 'gate') this.shake = 0.5
      if (h.kind === 'wriggle') {
        const k = tileAt(this.area, h.x, h.y)
        if (this.stage.planted.has(k) && !this.shaken.has(k)) this.shaken.set(k, this.clock)
      }
      if (h.kind === 'parry' || h.kind === 'ouch') this.shake = 0.35
      if (h.kind === 'die') {
        const f = this.folk.get(h.actor.id), a = h.actor
        if (!f) continue
        this.folk.delete(a.id)
        if (f.ghost) this.people.remove(f.ghost)
        this.dying.push({ f, since: this.clock, x: a.x, y: a.y, z: Math.max(0, a.z), way: Math.cos(a.facing) < 0 ? 1 : -1, size: a.size, look: a.look })
      }
      if (h.kind === 'splash' && h.force > 4) { this.shake = 0.18; this.pops.set(h.actor.id, this.clock) }
      if (h.kind === 'hit') this.shake = Math.max(this.shake, 0.14)
    }
  }

  /** A little jolt under the player's feet, as they land in time to the tune played hard; none for whoever asked for less motion. */
  jolt() { if (!this.still.matches) this.shake = Math.max(this.shake, 0.13) }

  /** Draws a moment: the hero's legs come from their footsteps, and the light from the hour. */
  frame(sim: Sim, dt: number, gait: Pose, hour: number) {
    this.gait = gait
    const striking = sim.sinceSwing < SLASH.time
    const me = sim.player, a = this.area
    this.clock += dt
    this.renew()
    this.lay(sim.scene ? [me, sim.scene] : [me], this.sudden || realm(sim).veil !== null)
    this.sudden = false
    const seen = new Set<number>()
    this.sooty = sim.soot > 0
    this.tumble = sim.tumbling
    this.oof = sim.oof
    this.slow = Math.max(1, (sim.span * GRAVITY) / (2 * LEAP))
    this.ring.visible = false
    for (const o of [me, ...sim.actors]) {
      if (Math.abs(o.x - me.x) + Math.abs(o.y - me.y) > 50) continue
      this.pose(o, o === me, o === me && sim.sinceReach < REACH_TIME, o === me ? sim.trick : 0, o === me && striking)
      seen.add(o.id)
    }
    for (const [id, f] of this.folk) if (!seen.has(id)) { this.people.remove(f.body, f.blob); if (f.ghost) this.people.remove(f.ghost); this.folk.delete(id) }

    for (const bar of this.stage.bars) if (bar.visible && !(bar.userData.site as Site).pass!.closed) { bar.position.y -= dt * 1.6; settle(bar); bar.visible = bar.position.y > STEP - 3 }
    this.passing()
    this.clearings.step(this.fights(sim), dt)
    this.sway()
    this.markThing()
    this.waterline.constant = wetAt(a, me.x, me.y) ? -SURFACE : 100
    this.foam.visible = sim.wading
    if (sim.wading) {
      const v = Math.hypot(me.vx, me.vy)
      this.foam.position.set(me.x, SURFACE + 0.02, me.y + 0.02)
      this.foam.rotation.y = Math.floor(this.clock * 4) * (Math.PI / 2)
      this.foam.scale.setScalar(1.12 + Math.sin(this.clock * (3 + v * 3)) * 0.07 + v * 0.06)
    }

    // The hero leans into a blow.
    const swung = sim.sinceSwing / SLASH.time, opened = slashFrame(sim.sinceSwing), lean = swung < 1 ? Math.sin(swung * Math.PI) * 0.22 : 0, hero = this.folk.get(me.id)!
    hero.body.position.x += Math.cos(sim.swungAt) * lean
    hero.body.position.z += Math.sin(sim.swungAt) * lean
    hero.ghost!.position.copy(hero.body.position)
    // Out of reach after a meeting, they blink, and quicker as it runs out.
    const blink = sim.shield > 0 && Math.floor(sim.shield * (sim.shield < 0.8 ? 16 : 9)) % 2 === 1
    hero.body.visible = !blink
    if (blink) hero.ghost!.visible = false
    this.wield(sim, hero, striking && !blink)
    this.slash.visible = opened > 0
    if (opened) {
      const m = this.slash.material as THREE.MeshBasicMaterial
      m.map = this.colored(opened, sim)
      m.opacity = swung < 0.8 ? 1 : 0.6
      this.slash.position.set(me.x, groundAt(a, me.x, me.y) * STEP + me.z + SLASH.up, me.y)
      this.slash.rotation.y = -sim.swungAt
      // Going back, it is the same slash the other way about.
      this.slash.scale.z = this.slash.scale.x * sim.sweepWay
    }

    const l = LOOKS[this.look]
    const watched = sim.scene, at = watched ? new THREE.Vector3(watched.x, groundAt(a, watched.x, watched.y) * STEP + watched.up, watched.y) : new THREE.Vector3(me.x + me.vx * 0.25, groundAt(a, me.x, me.y) * STEP + 0.7 + Math.max(0, me.z) * 0.35, me.y + me.vy * 0.25)
    // In a room the whole of it is in view, and the camera only leans the player's way; down a dungeon it looks ahead.
    const back = watched ? 0 : this.inside?.as.back(a, me.x, me.y) ?? 0
    if (!watched && this.inside?.as.follows) { at.z -= 1.6 + 0.5 * back; at.y += 1.1 * back }
    else if (!watched && this.inside?.as.aim) at.set(...this.inside.as.aim(a, me.x, me.y))
    else if (!watched && this.inside) at.lerp(new THREE.Vector3(a.w / 2, STEP + this.inside.as.high, a.h / 2 + 0.1), 0.8)
    if (this.fresh) { this.eye.copy(at); this.fresh = false }
    else this.eye.lerp(at, 1 - Math.exp(-dt * (watched ? 2.2 : this.inside?.as.aim ? 3 : 5)))
    this.nearer += ((watched?.near ?? 1 + 0.24 * back) - this.nearer) * (1 - Math.exp(-dt * 2.2))
    this.pitch += (l.pitch - this.pitch) * (1 - Math.exp(-dt * 5))
    const p = (this.pitch * Math.PI) / 180, d = l.far * this.distance * this.nearer
    this.camera.position.set(this.eye.x, this.eye.y + Math.sin(p) * d, this.eye.z + Math.cos(p) * d)
    this.camera.lookAt(this.eye)
    if (this.shake > 0) {
      this.shake -= dt
      const s = this.shake * 0.35
      this.camera.position.x += Math.sin(this.clock * 90) * s
      this.camera.position.y += Math.cos(this.clock * 77) * s
    }
    this.camera.updateMatrixWorld()

    this.inside?.it.frame(sim, this.clock, dt)
    this.shows.forEach((s, i) => s.frame?.(sim, this.kits[i], this.clock, dt))
    const shut = this.inside, lamp = lampAt(hour), dark = gloom(hour)
    const m = shut ? shut.as.mood(a, me.x, me.y) : atHour(this.mood.update(a, me.x, me.y, dt), hour, lamp, a.kind === 'world')
    if (shut) this.air.update(m, this.eye, dt, 2.7, 1.5)
    else {
      const { sun, sky } = strengths(hour, lamp, a.kind === 'world')
      // The lower the light, the softer the edge of a shadow; by the moon it is softer still, and lets more through.
      this.air.update(m, this.eye, dt, sun, sky, new THREE.Vector3(lamp.x, lamp.up, lamp.y), lamp.moon ? 6 : 1 + (1 - lamp.up) * 2.4, lamp.moon ? 0.62 : 0.94)
    }
    // In a town the front of the card shop counts as one of the lamps; in the open it is whatever shows have a lamp lit.
    const posts = dark > 0.02 ? (a.kind === 'town' ? [...a.props.filter(p => p.type === 'lamp'), ...a.houses.filter(h => h.splendor !== undefined).map(h => ({ x: h.x + h.w / 2, y: h.y + h.d + 0.6 }))] : a.kind === 'world' ? this.shows.flatMap(s => s.lamps?.(sim) ?? []) : []).sort((p, q) => Math.hypot(p.x - me.x, p.y - me.y) - Math.hypot(q.x - me.x, q.y - me.y)) : []
    this.lamps.forEach((l, i) => {
      const p = posts[i]
      l.intensity = p ? 7 * dark * Math.max(0, Math.min(1, (13 - Math.hypot(p.x - me.x, p.y - me.y)) / 4)) : 0
      if (p) l.position.set(p.x, groundAt(a, p.x, p.y) * STEP + 1.7, p.y + 0.35)
    })
    // Drifting, or it would jump where one land meets another.
    const glim = shut || a.kind !== 'world' ? 0 : GLIM.strong * dark * this.bears(me.x, me.y) ** 1.5 * sim.kit.light ** 0.6
    this.glim.distance = GLIM.reach * sim.kit.light
    this.glim.intensity += (glim - this.glim.intensity) * (1 - Math.exp(-dt * 3))
    this.glim.position.set(hero.body.position.x, hero.body.position.y + GLIM.up, me.y + GLIM.before)
    const haze = color(m.fog)
    this.fog.color.copy(haze)
    this.fog.near = d * (1.25 - m.haze * 0.9)
    this.fog.far = d * (3.4 - m.haze * 2.2)
    this.scene.background = haze
    this.lens.uniforms.amount.value = this.focus ? l.blur * (shut ? 0.55 : 1) : 0
    this.lens.uniforms.tint.value.copy(color(m.sky))
    this.lens.uniforms.moonlit.value = shut ? 0 : dark
    this.lens.uniforms.wild.value = shut || a.kind !== 'world' ? 0 : dark
    this.lens.uniforms.sight.value = sim.kit.light ** 0.5
    moonlight(shut ? 0 : dark, lamp.x)
    this.stage.water?.tick(dt)
    this.leaveOut()
    // Not in the first picture: its shadows are drawn before the lights are counted, and would be rehearsed for none.
    const all = !shut && this.drawn++ === 1 ? this.rehearse(at) : null
    if (all) this.scene.add(all)
    this.composer.render(dt)
    this.keepShaders()
    if (all) this.dismiss(all)
  }

  /** Leaves out what stands neither in view nor where the sun looks for shadows. */
  private leaveOut() {
    const { sun } = this.air, views = [this.views[0].setFromProjectionMatrix(this.views[1].multiplyMatrices(this.camera.projectionMatrix, this.camera.matrixWorldInverse))]
    if (sun.castShadow) {
      sun.updateMatrixWorld()
      sun.target.updateMatrixWorld()
      sun.shadow.updateMatrices(sun)
      views.push(sun.shadow.getFrustum())
    }
    for (const l of layersOf(this.stage)) l.show(views)
  }

  /**
   * Draws one of each kind of thing that may turn up on the road, too small to be seen: the first of a kind holds the picture up for as
   * much as a tenth of a second, while its shader is made, and that is to be over before the walk begins. A kind that is missing here
   * works just as well, and is felt once.
   */
  private rehearse(at: THREE.Vector3): THREE.Group {
    const all = new THREE.Group(), { map } = this.blob, { DoubleSide, AdditiveBlending, GreaterDepth } = THREE, cut = { map, alphaTest: 0.5, side: DoubleSide }, card = this.card
    const add = (material: THREE.Material, { many = false, shade = false, solid = false } = {}) => {
      const m = many ? new THREE.InstancedMesh(card, material, 1) : new THREE.Mesh(card, material)
      if (many) (m as THREE.InstancedMesh).setMatrixAt(0, new THREE.Matrix4())
      if (shade) m.customDepthMaterial = cardShade()
      m.castShadow = shade || solid
      m.receiveShadow = solid
      m.frustumCulled = false
      all.add(m)
    }
    const { MeshLambertMaterial: Lit, MeshBasicMaterial: Flat } = THREE
    // The ground and what moves on it; and whatever stands about, which gives way.
    for (const skin of Object.values(this.skins)) add(skin, { solid: true })
    add(this.skins.glow)
    add(this.skins.plain, { many: true })
    add(new Lit(cut), { shade: true })
    for (const many of [false, true]) {
      for (const skin of Object.values(this.things)) add(skin, { many, solid: true })
      add(yielding(new Lit(cut)), { many, shade: true })
      add(this.things.glow, { many })
    }
    // People, who they are behind things, and the ring about them.
    add(moonlit(shining(new Lit(cut), 0, true)), { shade: true })
    add(new Flat({ map, alphaTest: 0.5, depthFunc: GreaterDepth, depthWrite: false }))
    add(moonlit(new Flat({ map, alphaTest: 0.5, clippingPlanes: [this.waterline] }), true))
    add(new Flat({ map, alphaTest: 0.5, fog: false }))
    add(this.wash)
    // What lies on the ground or hangs in the air.
    add(new Flat({ map, transparent: true, depthWrite: false }))
    add(new Flat({ map, transparent: true, depthWrite: false, blending: AdditiveBlending }))
    add(new Flat({ transparent: true, depthWrite: false }))
    add(shining(new Flat(cut)))
    add(new Lit({ map, transparent: true, depthWrite: false }))
    add(new Lit())
    add(new Lit({ transparent: true, depthWrite: false }))
    // A waterfall, and a whale of stars.
    add(new Lit({ map, transparent: true, side: DoubleSide }))
    add(new Flat({ map, transparent: true, depthWrite: false, blending: AdditiveBlending }), { many: true })
    all.position.copy(at)
    all.scale.setScalar(1e-4)
    return all
  }

  /** Clears the rehearsal away again; what it had of its own goes, and what everything is painted with stays. */
  private dismiss(all: THREE.Group) {
    const ours = new Set<unknown>([this.wash, ...Object.values(this.skins), ...Object.values(this.things)])
    this.scene.remove(all)
    for (const m of all.children as THREE.Mesh[]) {
      m.customDepthMaterial?.dispose()
      if (m instanceof THREE.InstancedMesh) m.dispose()
      if (!ours.has(m.material)) (m.material as THREE.Material).dispose()
    }
  }

  /** A shader is thrown away with the last material that uses it, and to make it again for the next room takes a tenth of a second. So each is counted as used once more, for good. */
  private keepShaders() {
    const all = this.renderer.info.programs as unknown as { usedTimes: number }[]
    if (all.length !== this.shaders.size) for (const p of all) if (!this.shaders.has(p)) { this.shaders.add(p); p.usedTimes++ }
  }

  /** The arm goes round with the slash, at the front of it, and stays out for as long as it lasts. */
  private wield(sim: Sim, hero: Stand, on: boolean) {
    this.arm.visible = on
    if (!on) return
    const of = 24, me = sim.player, t = Math.min(1, sim.sinceSwing / SLASH.open), way = sim.swungAt + sim.sweepWay * SLASH.half * (1 - 2 * (1 - t) ** 2)
    // A card stands up and the slash lies flat, so what is a circle on the ground is a little squat on the card.
    const x = Math.cos(way), y = Math.sin(way) * 0.83, at = ((Math.round((Math.atan2(y, x) / (Math.PI * 2)) * of) % of) + of) % of, key = `${me.region}/${me.variant}/${at}/${this.sooty}`
    let m = this.arms.get(key)
    if (!m) this.arms.set(key, (m = moonlit(shining(new THREE.MeshLambertMaterial({ map: texture(paintArm(me.region, at, of, me.variant).canvas()), alphaTest: 0.5, side: THREE.DoubleSide, color: this.sooty ? 0x5e5560 : 0xffffff }), 0, true))))
    this.arm.material = m
    const { view, left } = TURN[Math.max(0, hero.dir)], [u, v] = shoulder(view, left), s = hero.body.scale
    this.arm.position.copy(hero.body.position)
    this.arm.position.x += ((left ? SPRITE_W - u : u) / SPRITE_W - 0.5) * s.x
    this.arm.position.y += (1 - v / SPRITE_H) * s.y
    this.arm.position.z += y < -0.3 ? -0.03 : 0.03
    this.arm.scale.set((s.x * ARM) / SPRITE_W, (s.y * ARM) / SPRITE_H, 1)
  }

  /** Has the scene drawn with as many samples as it now should. */
  private smooth() {
    const drawn = this.composer.renderTarget2, { samples } = this.smoothing
    if (drawn.samples !== samples) { drawn.samples = samples; drawn.dispose() }
  }
  /** Hears how long the last picture took to come (smoothing.ts). */
  took(ms: number) { if (this.smoothing.took(ms)) this.smooth() }

  /** Leaves out what the player has chosen to do without. */
  apply(s: Settings) {
    this.focus = s.focus
    if (this.solid !== s.solid) {
      this.solid = s.solid
      if (this.area && !this.inside) this.plant()
    }
    this.bloom.enabled = s.bloom
    this.air.sun.castShadow = s.shadows
    this.air.points.visible = s.motes
    this.smoothing.want(s.smooth)
    this.smooth()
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
  zoom(by: number) { if (!this.inside) this.near = Math.max(NEAREST, Math.min(FURTHEST, this.near * (by > 0 ? 0.88 : 1.13))) }
  /** How much of a light the ground bears there: pale ground throws back so much that the same light would glare on it. */
  private bears(x: number, y: number): number {
    const [r, g, b] = MOODS[this.area.region[tileAt(this.area, x, y)]].ground[0], pale = (r * 0.3 + g * 0.59 + b * 0.11) / 255
    return Math.max(0.3, Math.min(1, 1.45 - pale * 1.45))
  }
  /** Holds the cursor's light over a spot on the ground, or puts it out. */
  light(at: { x: number; y: number } | null, dt: number, hour: number) {
    const shut = this.inside
    let full = 0
    if (at) {
      full = (SPARK.day + (SPARK.night - SPARK.day) * (shut ? 1 : gloom(hour))) * this.bears(at.x, at.y)
    }
    this.spark.intensity += (full - this.spark.intensity) * (1 - Math.exp(-dt * 12))
    if (at) this.spark.position.set(at.x, groundAt(this.area, at.x, at.y) * STEP + SPARK.up, at.y)
  }
  /** Steps through the camera's settings, and names the one now in use. */
  variant() { this.look = (this.look + 1) % LOOKS.length; return LOOKS[this.look].name }

  dispose() {
    for (const k of this.kits) k.dispose()
    for (const o of this.stages) this.strike(o)
    this.composer.dispose()
    this.renderer.dispose()
    this.renderer.forceContextLoss()
    this.renderer.domElement.remove()
  }
}

/** Frees what a plant doesn't share with others of its kind. */
function uproot(m: THREE.Mesh) { if (m instanceof THREE.InstancedMesh) m.dispose(); if (m.userData.own) m.geometry.dispose() }

const ringed = (p: Pixels, wide = 1) => new THREE.MeshBasicMaterial({ map: texture(p.ring([255, 232, 160], wide).canvas()), alphaTest: 0.5, fog: false })

function blobTexture(): THREE.Texture {
  const p = new Pixels(PX, PX)
  p.ellipse(8, 8, 7.5, 7.5, [16, 10, 28])
  return texture(p.canvas())
}

/** A broken ring of foam. */
function foamTexture(): THREE.Texture {
  const p = new Pixels(20, 20)
  for (let y = 0; y < 20; y++)
    for (let x = 0; x < 20; x++) {
      const u = x - 9.5, v = y - 9.5, d = Math.hypot(u, v), n = hash2(Math.floor((Math.atan2(v, u) + 4) * 2.2), 3, 5)
      if (d > 6.4 && d < (n > 0.55 ? 8.6 : 7.6) && n > 0.12) p.set(x, y, n > 0.75 ? [255, 255, 255] : [206, 238, 250])
    }
  return texture(p.canvas())
}

/** One moment of a sword's sweep, opened by so many jumps, seen from above: a crescent to the right of the middle, bright at its leading edge. */
const slashTexture = (n: number): THREE.Texture => texture(slashPixels(n, PLAIN).canvas())
function slashPixels(n: number, [edge, mid, inner]: Blaze): Pixels {
  const size = ARC, p = new Pixels(size, size), from = -SLASH.half, to = sweptTo(n)
  for (let y = 0; y < size; y++)
    for (let x = 0; x < size; x++) {
      const u = x + 0.5 - size / 2, v = y + 0.5 - size / 2, d = Math.hypot(u, v), a = Math.atan2(v, u)
      if (a < from || a > to) continue
      const t = (a - from) / (to - from), thick = 2.5 + 9 * t * Math.sin(Math.min(1, (a + 1.35) / 2.7) * Math.PI)
      if (d < 23 && d > 23 - thick) p.set(x, y, d > 20.5 || t > 0.8 ? edge : d > 18 ? mid : inner)
    }
  return p.outline(0.2)
}

/** An upright card standing on its bottom edge, lit as though it faced the sky so both sides look alike. */
function card(): THREE.BufferGeometry {
  const g = new THREE.PlaneGeometry(1, 1).translate(0, 0.5, 0)
  const n = g.getAttribute('normal')
  for (let i = 0; i < n.count; i++) n.setXYZ(i, 0, 0.86, 0.5)
  return g
}

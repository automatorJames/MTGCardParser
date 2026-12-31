import * as THREE from 'three'
import { Model } from '../../../art/models.ts'
import { hex, lit, mix, Pixels, type RGB } from '../../../art/pixels.ts'
import { type Area, Hurdle, type Site } from '../../../world/area.ts'
import type { Deep, Link } from '../../../world/dungeons/deep.ts'
import { hash2, type Rng, rng } from '../../../world/rng.ts'
import { type Happening, type Sim, STEP } from '../../../world/sim.ts'
import { Chest } from '../chest.ts'
import { dress } from './castle.ts'
import { dressKeep } from './keeps/dress.ts'
import { noticeModel } from '../../../art/paintings.ts'
import { burning } from '../fire.ts'
import { type Inside, Kit, type Light, pixelated, shaft, type Skins } from '../inside.ts'

// What the six kinds of dungeon have in common to be looked at: floors, walls cut away before the viewer, holes, chests, the
// fountain, the wall that isn't one, the player's lantern, and a few lamps that go to whatever burns nearest. The rest, which is
// all that makes one unlike another, is a Style, one to a file beside this one.

export const TALL = 2.1, LOW = 0.42
/** How many things at once cast light, those nearest the player; the rest only burn. The number is fixed, as every material is made for it. */
const LAMPS = 5
export type V3 = [number, number, number]
export type Glow = readonly [color: string, strong: number, far: number]

/** What a kind has of its own that moves. */
export interface Fit { frame(sim: Sim, clock: number, dt: number): void; happened?(h: Happening): void }

export interface Style {
  mood: Light
  /** Another light for a part of it, and how much of that there is where somebody stands, from 0 to 1. It is to come on by and by, not from one tile to the next. */
  other?: { mood: Light; at(d: Deep, x: number, y: number): number }
  /** The player's own light. */
  lantern: Glow
  /** One tile of the floor, sixteen pixels square, of a dozen kinds; and which of them lies where, if not any. */
  floor(p: Pixels, kind: number): void
  lay?(d: Deep, i: number, j: number): number | undefined
  wall: { side: RGB; cap: RGB; foot: RGB; skin?: 'plain' | 'brick' | 'roof'; tall?: number }
  /** What is on the south face of a tall stretch of wall, whose foot is at z. Tiles are told apart by nth, along the wall. */
  front?(m: Model, x: number, z: number, nth: number, r: Rng, s: Stage): void
  /** What stands about to be looked at (Deep.stands). */
  stand(m: Model, what: string, x: number, z: number, v: number, r: Rng, s: Stage): void
  /** The tiles there is no floor on, if not just the holes there are now. */
  holes?(d: Deep, area: Area): Set<number>
  /** The sides of a hole, and the bottom of it. */
  hole: { side: RGB; floor: RGB; down?: number }
  fountain: { stone: RGB; water: string }
  fit(s: Stage): Fit
}

/** What a style has to work with. */
export class Stage {
  readonly area: Area
  readonly d: Deep
  readonly kit: Kit
  /** Whatever never moves goes into this. */
  readonly still = new Model()
  readonly fires: { at: THREE.Vector3; on: (sim: Sim) => number; bright: number; color: THREE.Color; flame: THREE.Mesh | null; size: number; grown: number }[] = []
  /** The walls that show: which tile, how high it stands, and whether its south face is to be seen. */
  readonly walls: { i: number; j: number; up: number; front: boolean }[] = []
  private readonly burning: ReturnType<typeof burning>
  private readonly gates: { group: THREE.Group; link: Link; sunk: number | null }[] = []

  constructor(area: Area, kit: Kit) { this.area = area; this.d = area.deep!; this.kit = kit; this.burning = burning(kit) }

  put(model: Model, x: number, z: number, site?: Site, up = 0): THREE.Group { const g = new THREE.Group(); g.position.set(x, up, z); this.kit.add(model, g, site); this.kit.group.add(g); return g }
  sites(piece: string): Site[] { return this.area.sites.filter(s => s.piece === piece) }

  /** Something that gives light, with a flame to be seen or without. on says how much of it is lit. */
  light(x: number, y: number, z: number, bright: number, color: string, on: (sim: Sim) => number = () => 1) { this.fires.push({ at: new THREE.Vector3(x, y, z), on, bright, color: new THREE.Color(color), flame: null, size: 0, grown: 0 }) }
  fire(x: number, y: number, z: number, size: number, bright: number, on: (sim: Sim) => number = () => 1) {
    const flame = new THREE.Mesh(this.burning.sheet, this.burning.pictures[0])
    flame.position.set(x, y, z)
    this.kit.group.add(flame)
    this.fires.push({ at: new THREE.Vector3(x, y + 0.35, z + 0.3), on, bright, color: new THREE.Color('#ff9a4a'), flame, size, grown: 0 })
  }

  /** A gate that sinks into the floor when its way is open: model lies three tiles from west to east, from its western end. */
  gate(link: Link, model: Model) {
    const g = new THREE.Group()
    g.position.set(link.ns ? link.x - 1.5 : link.x, 0, link.ns ? link.y : link.y + 1.5)
    if (!link.ns) g.rotation.y = Math.PI / 2
    this.kit.add(model, g)
    this.kit.group.add(g)
    this.gates.push({ group: g, link, sunk: null })
  }

  /** So many of one model, of one skin, to be moved about each by itself. */
  many(model: Model, n: number): THREE.InstancedMesh {
    const g = new THREE.Group()
    this.kit.add(model, g)
    const one = g.children[0] as THREE.Mesh, all = new THREE.InstancedMesh(one.geometry, one.material, Math.max(1, n))
    all.count = n
    all.castShadow = all.receiveShadow = one.castShadow
    all.frustumCulled = false
    this.kit.keep(all)
    this.kit.group.add(all)
    return all
  }

  /** A picture that is its own light, to be laid down or stood up. */
  sheet(p: Pixels, w: number, h: number, more: Partial<THREE.MeshBasicMaterialParameters> = {}): THREE.Mesh<THREE.PlaneGeometry, THREE.MeshBasicMaterial> {
    return new THREE.Mesh(this.kit.keep(new THREE.PlaneGeometry(w, h)), this.kit.keep(new THREE.MeshBasicMaterial({ map: this.kit.keep(pixelated(p)), transparent: true, depthWrite: false, ...more })))
  }

  /** The three pictures of a flame, for whoever burns them by the hundred. */
  get flames() { return this.burning }

  frame(clock: number, dt: number, sim: Sim) {
    this.fires.forEach((f, i) => {
      f.grown += (f.on(sim) - f.grown) * (1 - Math.exp(-dt * 5))
      if (!f.flame) return
      f.flame.visible = f.grown > 0.03
      f.flame.material = this.burning.pictures[Math.floor(clock * 9 + i * 1.7) % 3]
      f.flame.scale.set(f.size * f.grown, f.size * f.grown * (1.1 + Math.sin(clock * 11 + i * 2) * 0.13), 1)
    })
    for (const g of this.gates) {
      g.sunk ??= g.link.open ? 1 : 0
      g.sunk = Math.max(0, Math.min(1, g.sunk + (g.link.open ? dt : -dt) / 1.2))
      g.group.position.y = -2.2 * g.sunk + (g.sunk > 0 && g.sunk < 1 ? Math.sin(clock * 60) * 0.015 : 0)
      g.group.visible = g.sunk < 1
    }
  }
}

/** Whether there is rock at a tile, and how high it is drawn: what stands between the viewer and a floor is cut away. */
function height(rock: (i: number, j: number) => boolean, i: number, j: number, tall: number): number {
  if (!rock(i, j)) return 0
  let near = false
  for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) if (!rock(i + u, j + v)) near = true
  if (!near) return 0
  if (!rock(i, j - 1) || (!rock(i - 1, j - 1) && rock(i - 1, j)) || (!rock(i + 1, j - 1) && rock(i + 1, j))) return LOW
  return tall
}

export class DeepInside implements Inside {
  readonly group: THREE.Group
  readonly built: THREE.Mesh[]
  private readonly area: Area
  private readonly d: Deep
  private readonly kit: Kit
  private readonly stage: Stage
  private readonly fit: Fit
  private readonly style: Style
  private readonly lantern: THREE.PointLight
  private readonly lamps: { light: THREE.PointLight; of: number }[]
  private readonly before = new THREE.Group()
  private readonly after = new THREE.Group()
  private readonly chests: { chest: Chest; open: () => boolean; seen: () => boolean }[]
  private readonly pool: THREE.Mesh
  private readonly mouse: THREE.Mesh
  private scamper = -9

  constructor(area: Area, skins: Skins, style: Style) {
    this.area = area
    this.style = style
    const d = (this.d = area.deep!), kit = (this.kit = new Kit(skins, STEP)), stage = (this.stage = new Stage(area, kit)), { group } = kit, { w, h } = area, r = rng(17)
    this.group = group
    this.built = kit.built
    this.lantern = new THREE.PointLight(style.lantern[0], style.lantern[1], style.lantern[2], 1.2)
    this.lamps = Array.from({ length: LAMPS }, () => ({ light: new THREE.PointLight(0xffffff, 0, 10, 1.3), of: -1 }))

    // The hidden room is there twice: as the rock it seems to be, and as what it is.
    const s = d.secret, hides = (i: number, j: number) => i >= s.x0 - 2 && i <= s.x1 + 2 && j >= s.y0 - 2 && j <= s.y1 + 2
    const rock = (i: number, j: number) => i < 0 || j < 0 || i >= w || j >= h || d.rock[j * w + i] === 1
    const opened = (i: number, j: number) => rock(i, j) && j * w + i !== s.k && !(i >= s.x0 && i <= s.x1 && j >= s.y0 && j <= s.y1)
    const holes = style.holes?.(d, area) ?? new Set([...area.hurdle.keys()].filter(k => area.hurdle[k] === Hurdle.Pit || d.rock[k] === 2)), hole = (i: number, j: number) => holes.has(j * w + i)
    const shut = new Model(), open = new Model()
    for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) {
      if (!hides(i, j)) this.stone(stage.still, rock, i, j, r, true)
      else { this.stone(shut, rock, i, j, r, false); this.stone(open, opened, i, j, r, false) }
      if (hole(i, j)) this.sides(stage.still, hole, i, j)
    }
    // It is a little cracked, for whoever looks, and there are crumbs before it.
    const u = s.x - s.way * 0.5
    for (const [y, z, l] of [[0.5, -0.1, 0.3], [0.8, 0.12, 0.34], [1.15, -0.06, 0.3], [1.5, 0.14, 0.26]]) shut.box(u - (s.way > 0 ? 0.015 : 0), y, s.y + z, 0.015, l, 0.05, lit(style.wall.side, 0.3))
    for (let n = 0; n < 5; n++) shut.box(s.x - s.way * 0.42 + (n - 2) * 0.17, TALL + 0.1, s.y - 0.4 + n * 0.17, 0.2, 0.012, 0.06, lit(style.wall.cap, 0.45))
    for (let n = 0; n < 6; n++) stage.still.soft(u - s.way * (0.12 + r() * 0.5), 0.03, s.y + (r() - 0.5) * 0.9, 0.05 + r() * 0.05, 0.05, 0.06, lit(style.wall.side, 0.8), r, 0.35)
    kit.add(shut, this.before); kit.add(open, this.after)
    group.add(this.before, this.after)
    this.floors(rock, opened, hole)

    for (const o of d.stands) if (!o.what.startsWith('hall ')) style.stand(stage.still, o.what, o.x, o.y, o.v, r, stage)
    const out = area.sites.find(o => o.kind === 'exit')!
    // The fountain.
    const f = d.fountain.site
    stage.put(fountain(style.fountain.stone, d.land), f.x, f.y, f)
    this.pool = stage.sheet(ripples(style.fountain.water), 1.9, 1.9, { opacity: 0.9 })
    this.pool.rotation.x = -Math.PI / 2
    this.pool.position.set(f.x, 0.4, f.y)
    group.add(this.pool)
    stage.light(f.x, 1.1, f.y + 0.5, 9, style.fountain.water, () => (d.fountain.drunk ? 0.15 : 1))
    // What there is to be read.
    for (const o of stage.sites('notice')) stage.put(noticeModel(), o.x, o.y, o)
    this.fit = style.fit(stage)
    if (d.castle) dress(stage, r)
    if (d.keep) dressKeep(stage, r)
    // Gates that want a key, with a big gold lock on them, whatever the place is made of.
    for (const t of d.turnkeys) if (t.link) { const { link } = t; stage.gate(link, locked()); stage.light(link.x, 1.3, link.y + 0.8, 8, '#ffc85a', () => (link.open ? 0 : 1)) }
    this.chests = d.boxes.map(b => ({ chest: new Chest(kit, b.site, b.n === 3 ? 3 : d.land, !b.open), open: () => b.open, seen: () => b.n !== 2 || d.secret.found }))
    kit.add(stage.still)
    this.mouse = stage.sheet(mouse(), 0.36, 0.24, { alphaTest: 0.5 })
    group.add(this.mouse)
    group.add(kit.soft(shaft([[out.x - 1.5, 0.02, h], [out.x + 1.5, 0.02, h]], [[out.x - 1.2, 0.02, h - 3.4], [out.x + 1.2, 0.02, h - 3.4]], '#cfe6ff'), 0.24), this.lantern, ...this.lamps.map(l => l.light))
  }

  /** One tile of rock, if any of it is to be seen. */
  private stone(m: Model, rock: (i: number, j: number) => boolean, i: number, j: number, r: Rng, dressed: boolean) {
    const { wall } = this.style, tall = wall.tall ?? TALL, h = height(rock, i, j, tall), v = hash2(i, j, 4)
    if (!h) return
    const up = h + (h === tall ? (v > 0.8 ? 0.12 : v < 0.12 ? -0.14 : 0) : 0)
    m.box(i, -0.4, j, 1, up + 0.4, 1, lit(wall.side, 0.88 + v * 0.14), wall.skin ?? 'brick')
    m.box(i - 0.02, up, j - 0.02, 1.04, 0.1, 1.04, lit(wall.cap, 0.94 + v * 0.1))
    if (dressed) this.stage.walls.push({ i, j, up: up + 0.1, front: h === tall && !rock(i, j + 1) })
    if (h !== tall || rock(i, j + 1)) return
    m.box(i, 0, j + 1, 1, 0.14, 0.1, wall.foot)
    if (dressed && !this.d.links.some(l => l.ns && l.x0 - 1 <= i && l.x1 + 1 >= i && j <= l.y1 && j >= l.y0)) this.style.front?.(m, i, j + 1, i, r, this.stage)
  }

  private sides(m: Model, hole: (i: number, j: number) => boolean, i: number, j: number) {
    const { side, floor, down = 1.7 } = this.style.hole, low = -down, mid = -0.5
    const wall = (p: [number, number], q: [number, number]) => { m.quad([p[0], low, p[1]], [q[0], low, q[1]], [q[0], mid, q[1]], [p[0], mid, p[1]], lit(side, 0.4), 'brick'); m.quad([p[0], mid, p[1]], [q[0], mid, q[1]], [q[0], 0, q[1]], [p[0], 0, p[1]], side, 'brick') }
    if (!hole(i, j - 1)) wall([i, j], [i + 1, j])
    if (!hole(i - 1, j)) wall([i, j + 1], [i, j])
    if (!hole(i + 1, j)) wall([i + 1, j], [i + 1, j + 1])
    m.quad([i, low, j + 1], [i + 1, low, j + 1], [i + 1, low, j], [i, low, j], floor)
  }

  /** The floor in one piece, and that of the hidden room in another. */
  private floors(rock: (i: number, j: number) => boolean, opened: (i: number, j: number) => boolean, hole: (i: number, j: number) => boolean) {
    const { area: a, style, d, kit } = this, canvas = document.createElement('canvas'), g = canvas.getContext('2d')!
    const kinds = Array.from({ length: 12 }, (_, i) => { const p = new Pixels(16, 16); style.floor(p, i); return p.canvas() })
    canvas.width = a.w * 16
    canvas.height = a.h * 16
    const map = kit.keep(new THREE.CanvasTexture(canvas)), stuff = kit.keep(new THREE.MeshLambertMaterial({ map }))
    map.colorSpace = THREE.SRGBColorSpace
    map.magFilter = THREE.NearestFilter
    map.anisotropy = 8
    for (const [of, to] of [[(i: number, j: number) => !rock(i, j), this.group], [(i: number, j: number) => rock(i, j) && !opened(i, j), this.after]] as const) {
      const pos: number[] = [], nor: number[] = [], uv: number[] = []
      for (let j = 0; j < a.h; j++) for (let i = 0; i < a.w; i++) {
        if (!of(i, j) || hole(i, j)) continue
        g.drawImage(kinds[style.lay?.(d, i, j) ?? Math.floor(hash2(i, j, 21) * 12)], i * 16, j * 16)
        for (const [u, v] of [[0, 0], [0, 1], [1, 1], [0, 0], [1, 1], [1, 0]]) { pos.push(i + u, 0, j + v); nor.push(0, 1, 0); uv.push((i + u) / a.w, 1 - (j + v) / a.h) }
      }
      const geo = kit.keep(new THREE.BufferGeometry())
      geo.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3))
      geo.setAttribute('normal', new THREE.Float32BufferAttribute(nor, 3))
      geo.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2))
      const m = new THREE.Mesh(geo, stuff)
      m.receiveShadow = true
      to.add(m)
    }
  }

  happened(h: Happening) { this.fit.happened?.(h) }

  frame(sim: Sim, clock: number, dt: number) {
    const { d, stage } = this, me = sim.player, ease = (rate: number) => 1 - Math.exp(-dt * rate), strong = this.style.lantern[1]
    this.lantern.position.set(me.x, 1.35 + Math.max(0, me.z), me.y + 0.55)
    this.lantern.intensity = strong * (1 + Math.sin(clock * 6.3) * 0.04 + Math.sin(clock * 11.1) * 0.03)
    this.before.visible = !(this.after.visible = d.secret.found)
    stage.frame(clock, dt, sim)
    // The lamps go to the lights nearest the player, each fading out before it leaves one for another.
    const { fires } = stage, near = fires.map((f, i) => ({ i, far: Math.hypot(f.at.x - me.x, f.at.z - me.y) })).filter(o => fires[o.i].bright > 0 && fires[o.i].grown > 0.03).sort((a, b) => a.far - b.far).slice(0, LAMPS).map(o => o.i)
    const free = near.filter(i => !this.lamps.some(l => l.of === i))
    this.lamps.forEach((l, n) => {
      const stays = near.includes(l.of), f = fires[l.of], want = stays ? f.bright * f.grown * (1 + (f.flame ? Math.sin(clock * 9 + n * 2) * 0.08 + Math.sin(clock * 14.3 + n) * 0.05 : 0)) : 0
      l.light.intensity += (want - l.light.intensity) * ease(stays ? 6 : 9)
      if (stays) l.light.position.copy(f.at)
      if (stays || l.light.intensity > 0.3 || !free.length) return
      l.of = free.shift()!
      l.light.position.copy(fires[l.of].at)
      l.light.color.copy(fires[l.of].color)
      l.light.intensity = 0
    })
    for (const { chest, open, seen } of this.chests) { chest.all.visible = seen(); chest.frame(open(), clock, dt, me) }
    this.pool.position.y += ((d.fountain.drunk ? 0.12 : 0.4) - this.pool.position.y) * ease(2)
    this.pool.rotation.z = Math.floor(clock * 3) * 0.35
    // A mouse lives behind the wall that isn't one, and runs home when somebody comes.
    const s = d.secret, far = Math.hypot(s.x - me.x, s.y - me.y)
    if (!s.found && far < 4.6 && clock - this.scamper > 14) this.scamper = clock
    const t = (clock - this.scamper) / 1.1, runs = t >= 0 && t < 1
    this.mouse.visible = runs && !s.found
    if (runs) { this.mouse.position.set(s.x - s.way * (0.35 + 3 * (1 - t)), 0.13 + Math.abs(Math.sin(t * 26)) * 0.05, s.y + Math.sin(t * 5) * 0.25 * (1 - t)); this.mouse.scale.x = s.way }
    this.fit.frame(sim, clock, dt)
  }

  dispose() { this.kit.dispose() }
}

/** The basin halfway, with somebody small on top of it who has been holding up the water for years. */
function fountain(stone: RGB, land: number): Model {
  const m = new Model(), r = rng(land + 3)
  m.tube([0, 0, 0], [0, 0.12, 0], 1.32, 1.28, 12, lit(stone, 0.82), 'brick'); m.tube([0, 0.12, 0], [0, 0.44, 0], 1.12, 1.2, 12, stone, 'brick')
  for (let i = 0; i < 12; i++) { const a = (i / 12) * 6.283, b = ((i + 1) / 12) * 6.283, p = (t: number, q: number, y: number): V3 => [Math.cos(t) * q, y, Math.sin(t) * q]; m.quad(p(b, 0.96, 0.5), p(a, 0.96, 0.5), p(a, 1.24, 0.5), p(b, 1.24, 0.5), lit(stone, 1.12)); m.quad(p(a, 1.24, 0.36), p(b, 1.24, 0.36), p(b, 1.24, 0.5), p(a, 1.24, 0.5), lit(stone, 1.02)); m.quad(p(b, 0.96, 0.1), p(a, 0.96, 0.1), p(a, 0.96, 0.5), p(b, 0.96, 0.5), lit(stone, 0.6)) }
  m.tube([0, 0.1, 0], [0, 0.82, 0], 0.2, 0.14, 8, lit(stone, 0.95)); m.tube([0, 0.82, 0], [0, 0.98, 0], 0.16, 0.48, 12, lit(stone, 1.05)); m.tube([0, 0.98, 0], [0, 1.02, 0], 0.5, 0.5, 12, lit(stone, 1.16))
  // A stone frog, for all six of them.
  const frog = mix(stone, hex('#6fa07a'), 0.4)
  m.soft(0, 1.18, 0, 0.24, 0.18, 0.22, frog, r); m.soft(0, 1.36, 0.08, 0.19, 0.13, 0.17, lit(frog, 1.08), r)
  for (const s of [-1, 1]) { m.soft(s * 0.11, 1.48, 0.1, 0.065, 0.07, 0.065, lit(frog, 1.15), r); m.box(s * 0.11 - 0.025, 1.475, 0.155, 0.05, 0.03, 0.02, hex('#20182a')); m.soft(s * 0.22, 1.07, 0.1, 0.1, 0.06, 0.13, frog, r) }
  return m
}
function ripples(water: string): Pixels {
  const p = new Pixels(32, 32), c = hex(water)
  p.ellipse(16, 16, 15.5, 15.5, (x, y) => { const q = Math.hypot(x - 15.5, y - 15.5), a = Math.atan2(y - 15.5, x - 15.5); return Math.sin(q * 1.3 + a * 2) > 0.72 ? lit(c, 1.5) : lit(c, 0.62 + 0.24 * (q / 16)) })
  return p
}
function mouse(): Pixels {
  const p = new Pixels(18, 12), c = hex('#a89a9c')
  p.line(0, 5, 5, 8, hex('#d89aa0')); p.ellipse(8, 8, 4.6, 3, c); p.ellipse(13, 7.5, 3, 2.4, lit(c, 1.1)); p.ellipse(11, 4.6, 1.8, 1.8, hex('#d89aa0')); p.rect(14, 6, 1, 1, hex('#20182a')); p.rect(16, 8, 1, 1, hex('#e87a8a')); p.rect(6, 11, 2, 1, hex('#d89aa0')); p.rect(11, 11, 2, 1, hex('#d89aa0'))
  return p.outline()
}

/** A ring of light on the floor, of a color. */
export function ring(kit: Kit, color: string): THREE.Mesh {
  const g = kit.keep(new THREE.RingGeometry(0.86, 1, 48, 3))
  g.rotateX(-Math.PI / 2)
  const pos = g.getAttribute('position'), c = new THREE.Color(color), col: number[] = []
  for (let i = 0; i < pos.count; i++) { const q = (Math.hypot(pos.getX(i), pos.getZ(i)) - 0.86) / 0.14, k = q * q; col.push(c.r * k, c.g * k, c.b * k) }
  g.setAttribute('color', new THREE.Float32BufferAttribute(col, 3))
  return kit.soft(g, 1)
}
/** Iron bars, or the like, three tiles of them. */
export function bars(c: RGB, tip: RGB, tall = 1.85): Model {
  const m = new Model()
  for (let i = 0; i < 10; i++) { const x = 0.15 + i * 0.3; m.box(x - 0.035, 0, -0.035, 0.07, tall - 0.2, 0.07, c); m.tube([x, tall - 0.2, 0], [x, tall + 0.05, 0], 0.07, 0, 4, tip) }
  for (const y of [0.35, 0.95, 1.5]) m.box(0, y, -0.055, 3, 0.09, 0.11, lit(c, 0.85))
  return m
}
/** The same with a lock on them as large as a loaf. */
function locked(): Model {
  const m = bars(hex('#4a4658'), hex('#e8b84a')), gold = hex('#e8b84a')
  for (const s of [-1, 1]) { const z = s > 0 ? 0.07 : -0.15; m.box(1.12, 0.62, z, 0.76, 0.66, 0.08, gold); m.box(1.17, 0.67, z + (s > 0 ? 0.08 : -0.012), 0.66, 0.56, 0.012, lit(gold, 1.18)); m.box(1.44, 0.92, z + (s > 0 ? 0.09 : -0.024), 0.12, 0.14, 0.014, hex('#20182a')); m.box(1.47, 0.78, z + (s > 0 ? 0.09 : -0.024), 0.06, 0.16, 0.014, hex('#20182a')) }
  return m
}

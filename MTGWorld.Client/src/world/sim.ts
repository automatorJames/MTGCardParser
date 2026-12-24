import { type Area, Black, Ground, REGIONS, type Site, tileAt } from './area.ts'
import { makeOverworld } from './overworld.ts'
import { findPath, type Point } from './path.ts'
import { pick, rng } from './rng.ts'
import { makeTown } from './town.ts'

// Everything that lives and moves, with no idea of how it is drawn. The three styles all run this same simulation.

export const LOOKS = ['knight', 'cleric', 'merfolk', 'wizard', 'skeleton', 'zombie', 'goblin', 'brute', 'elf', 'wolf', 'villager', 'hero'] as const
export type Look = (typeof LOOKS)[number]

export interface Actor {
  id: number
  look: Look
  region: number
  name: string
  /** How hard it would be to beat, 1 to 5. */
  strength: number
  x: number
  y: number
  vx: number
  vy: number
  /** Where it faces, in the world, as an angle. */
  facing: number
  /** Distance walked, which drives the legs. */
  stride: number
  speed: number
  mood: 'wander' | 'chase' | 'home' | 'dazed'
  timer: number
  hx: number
  hy: number
  tx: number
  ty: number
}

export interface Encounter { foe: Actor }

const FOES: { look: Look; name: string }[][] = [
  [{ look: 'knight', name: 'Errant Knight' }, { look: 'cleric', name: 'Sun Cleric' }],
  [{ look: 'merfolk', name: 'Merfolk Raider' }, { look: 'wizard', name: 'Tide Mage' }],
  [{ look: 'skeleton', name: 'Bone Duelist' }, { look: 'zombie', name: 'Shambler' }],
  [{ look: 'goblin', name: 'Goblin Hothead' }, { look: 'brute', name: 'Crag Brute' }],
  [{ look: 'elf', name: 'Elvish Ranger' }, { look: 'wolf', name: 'Dire Wolf' }],
]

const RADIUS = 0.24
const WALK = 4.4

export interface Steer {
  /** The direction the player is pushing, in the world, with length up to 1. */
  x: number
  y: number
}

export class Sim {
  readonly world: Area
  area: Area
  readonly player: Actor
  readonly color: number
  actors: Actor[] = []
  path: Point[] = []
  /** The site the player stands before, if any. */
  near: Site | null = null
  encounter: Encounter | null = null
  /** Something to tell the player, which whoever shows it takes away. */
  notice: string | null = null
  time = 0
  /** Changes whenever the player steps into another area, so a renderer knows to load it. */
  version = 0
  private foes: Actor[] = []
  private town: Site | null = null
  private grace = 2
  private goingTo: Site | null = null
  private readonly random = rng(99)

  constructor(seed: number, color: number) {
    this.color = color
    this.world = makeOverworld(seed)
    this.area = this.world
    const keep = this.world.sites.find(s => s.kind === 'keep' && s.region === color)!
    const home = this.world.sites
      .filter(s => s.kind === 'town' && s.region === color)
      .sort((a, b) => Math.hypot(a.x - keep.x, a.y - keep.y) - Math.hypot(b.x - keep.x, b.y - keep.y))[0] ?? keep
    this.player = this.actor('hero', color, 'You', 0, home.ex, home.ey + 0.9, WALK)
    this.player.facing = Math.PI / 2
    this.populate()
    this.actors = this.foes
  }

  private actor(look: Look, region: number, name: string, strength: number, x: number, y: number, speed: number): Actor {
    return {
      id: this.nextId++, look, region, name, strength, x, y, vx: 0, vy: 0, facing: this.random() * 6.28, stride: 0, speed,
      mood: 'wander', timer: this.random() * 3, hx: x, hy: y, tx: x, ty: y,
    }
  }
  private nextId = 0

  private populate() {
    const { w, h, blocked, region, sites } = this.world
    const reached = this.flood()
    for (let tries = 0; tries < 9000 && this.foes.length < 95; tries++) {
      const x = Math.floor(this.random() * w), y = Math.floor(this.random() * h), k = y * w + x
      if (blocked[k] || !reached[k]) continue
      if (Math.hypot(x - this.player.x, y - this.player.y) < 9) continue
      if (sites.some(s => Math.hypot(s.x - x, s.y - y) < 4)) continue
      if (this.foes.some(f => Math.hypot(f.x - x, f.y - y) < 7)) continue
      const kind = pick(this.random, FOES[region[k]])
      // The further from where the player starts, the harder.
      const far = Math.hypot(x - this.player.x, y - this.player.y) / (w * 0.6)
      const strength = Math.max(1, Math.min(5, 1 + Math.floor(far * 3.2 + this.random() * 1.6)))
      this.foes.push(this.actor(kind.look, region[k], kind.name, strength, x + 0.5, y + 0.5, 3 + strength * 0.28 + (kind.look === 'wolf' ? 0.6 : 0)))
    }
  }

  private flood(): Uint8Array {
    const { w, blocked } = this.world
    const seen = new Uint8Array(blocked.length)
    const todo = [tileAt(this.world, this.player.x, this.player.y)]
    seen[todo[0]] = 1
    while (todo.length) {
      const k = todo.pop()!
      for (const n of [k - 1, k + 1, k - w, k + w]) if (n >= 0 && n < seen.length && !seen[n] && !blocked[n]) { seen[n] = 1; todo.push(n) }
    }
    return seen
  }

  get regionHere(): number {
    return this.area.region[tileAt(this.area, this.player.x, this.player.y)]
  }

  get placeName(): string {
    return this.area.kind === 'town' ? this.area.name : `${REGIONS[this.regionHere]} lands`
  }

  /** Sends the player walking to a point; to a place's entrance if the point is on that place. */
  walkTo(x: number, y: number) {
    const p = this.player
    const site = this.area.sites.find(s => {
      const reach = s.kind === 'keep' ? 1.9 : s.kind === 'door' ? 1.1 : 1.3
      return Math.hypot(s.x - x, s.y - y) < reach
    })
    this.goingTo = site ?? null
    this.path = site ? findPath(this.area, p.x, p.y, site.ex, site.ey) : findPath(this.area, p.x, p.y, x, y)
  }

  stop() { this.path = []; this.goingTo = null }

  /** Enters the site the player stands before. Only towns, and the way out of them, lead anywhere yet. */
  enter() {
    const s = this.near
    if (!s) return
    if (s.kind === 'exit') { this.leaveTown(); return }
    if (s.kind === 'town') { this.enterTown(s); return }
    this.notice = s.kind === 'keep' ? `${s.name} is barred. Its master isn\u2019t receiving visitors yet.`
      : s.kind === 'dungeon' ? `${s.name} is sealed for now.`
        : `${s.name}: closed for now.`
  }

  private enterTown(site: Site) {
    this.town = site
    this.move(makeTown(site))
    const a = this.area
    this.actors = []
    for (let i = 0; i < 60 && this.actors.length < 9; i++) {
      const x = 8 + this.random() * 24, y = 10 + this.random() * 16
      if (a.blocked[tileAt(a, x, y)]) continue
      this.actors.push(this.actor('villager', site.region, 'Villager', 0, x, y, 1.5))
    }
  }

  private leaveTown() {
    const site = this.town!
    this.town = null
    this.move(this.world, site.ex, site.ey + 0.8)
    this.actors = this.foes
    this.grace = 2
  }

  private move(area: Area, x = area.start.x, y = area.start.y) {
    this.area = area
    this.player.x = x
    this.player.y = y
    this.player.vx = this.player.vy = 0
    this.player.facing = area.kind === 'town' ? -Math.PI / 2 : Math.PI / 2
    this.near = null
    this.stop()
    this.version++
  }

  /** Ends a meeting: the foe is left standing for a while and the player gets a head start. */
  dismiss() {
    if (!this.encounter) return
    const f = this.encounter.foe
    f.mood = 'dazed'
    f.timer = 5
    this.grace = 2.5
    this.encounter = null
  }

  step(dt: number, steer: Steer) {
    if (this.encounter) return
    this.time += dt
    this.grace -= dt
    this.stepPlayer(dt, steer)
    for (const a of this.actors) this.stepActor(a, dt)
    this.look()
  }

  private stepPlayer(dt: number, steer: Steer) {
    const p = this.player
    let { x, y } = steer
    const push = Math.hypot(x, y)
    if (push > 1) { x /= push; y /= push }
    if (push > 0.05) this.stop()
    else if (this.path.length) {
      const t = this.path[0], dx = t.x - p.x, dy = t.y - p.y, d = Math.hypot(dx, dy)
      if (d < (this.path.length > 1 ? 0.25 : 0.08)) this.path.shift()
      else { const s = this.path.length === 1 ? Math.min(1, d * 3 + 0.2) : 1; x = (dx / d) * s; y = (dy / d) * s }
    }
    const here = tileAt(this.area, p.x, p.y)
    const road = this.area.ground[here] === Ground.Road || this.area.ground[here] === Ground.Bridge
    const pace = p.speed * (road ? 1.22 : this.area.region[here] === Black ? 0.85 : 1)
    this.drive(p, x * pace, y * pace, dt, 14)
  }

  private stepActor(a: Actor, dt: number) {
    a.timer -= dt
    const p = this.player
    const toPlayer = Math.hypot(p.x - a.x, p.y - a.y)
    if (a.mood === 'dazed') {
      this.drive(a, 0, 0, dt, 10)
      if (a.timer < 0) { a.mood = 'home'; a.timer = 6 }
      return
    }
    if (a.strength > 0) {
      const leash = Math.hypot(a.hx - a.x, a.hy - a.y)
      if (a.mood === 'chase') {
        if (toPlayer > 9 || leash > 16) { a.mood = 'home'; a.timer = 5 }
        else if (toPlayer < 0.62 && this.grace <= 0) { this.stop(); this.encounter = { foe: a }; return }
      } else if (a.mood !== 'home' || a.timer < 0) {
        if (this.grace <= 0 && toPlayer < 4.2 + a.strength * 0.4) { a.mood = 'chase'; a.timer = 0 }
      }
    }
    let gx: number, gy: number, pace: number
    if (a.mood === 'chase') {
      // A short pause of surprise gives the player a moment to see it coming.
      gx = p.x; gy = p.y
      pace = a.timer < -0.45 ? a.speed : 0
      if (pace === 0) a.facing = Math.atan2(gy - a.y, gx - a.x)
    } else {
      if (a.mood === 'home') { a.tx = a.hx; a.ty = a.hy; if (Math.hypot(a.hx - a.x, a.hy - a.y) < 0.6) { a.mood = 'wander'; a.timer = 1 } }
      else if (a.timer < 0) {
        a.timer = 1.5 + this.random() * 3.5
        const turn = this.random() * 6.28, far = this.random() < 0.35 ? 0 : 1 + this.random() * 3
        a.tx = a.hx + Math.cos(turn) * far
        a.ty = a.hy + Math.sin(turn) * far
        if (far === 0) { a.tx = a.x; a.ty = a.y }
      }
      gx = a.tx; gy = a.ty
      pace = a.strength > 0 ? 1.6 : a.speed
    }
    const dx = gx - a.x, dy = gy - a.y, d = Math.hypot(dx, dy)
    if (d < 0.12 || pace === 0) this.drive(a, 0, 0, dt, 10)
    else this.drive(a, (dx / d) * pace, (dy / d) * pace, dt, 9)
  }

  private drive(a: Actor, vx: number, vy: number, dt: number, grip: number) {
    const t = 1 - Math.exp(-grip * dt)
    a.vx += (vx - a.vx) * t
    a.vy += (vy - a.vy) * t
    const ox = a.x, oy = a.y
    const nx = a.x + a.vx * dt
    if (this.free(nx, a.y)) a.x = nx
    else if (vx) this.slip(a, 0, Math.abs(a.vx) * dt, nx - a.x)
    const ny = a.y + a.vy * dt
    if (this.free(a.x, ny)) a.y = ny
    else if (vy) this.slip(a, Math.abs(a.vy) * dt, 0, ny - a.y)
    const moved = Math.hypot(a.x - ox, a.y - oy)
    a.stride += moved
    if (Math.hypot(vx, vy) > 0.3) {
      const want = Math.atan2(vy, vx)
      const diff = Math.atan2(Math.sin(want - a.facing), Math.cos(want - a.facing))
      a.facing += diff * (1 - Math.exp(-16 * dt))
    }
    if (moved < 0.0005) { a.vx *= 0.8; a.vy *= 0.8 }
  }

  /** Walking square into the corner of something slides round it rather than stopping dead. */
  private slip(a: Actor, sx: number, sy: number, ahead: number) {
    if (sy > 0) {
      for (const s of [-1, 1]) if (this.free(a.x + ahead, a.y + s * 0.3) && this.free(a.x, a.y + s * sy * 0.7)) { a.y += s * sy * 0.7; return }
    } else if (sx > 0) {
      for (const s of [-1, 1]) if (this.free(a.x + s * 0.3, a.y + ahead) && this.free(a.x + s * sx * 0.7, a.y)) { a.x += s * sx * 0.7; return }
    }
  }

  private free(x: number, y: number): boolean {
    const a = this.area
    for (const u of [-RADIUS, RADIUS])
      for (const v of [-RADIUS, RADIUS]) {
        const i = Math.floor(x + u), j = Math.floor(y + v)
        if (i < 0 || j < 0 || i >= a.w || j >= a.h || a.blocked[j * a.w + i]) return false
      }
    return true
  }

  /** What is within reach, and walking in where the player was sent there or crosses the way out. */
  private look() {
    const p = this.player
    let near: Site | null = null, best = Infinity
    for (const s of this.area.sites) {
      const d = Math.hypot(s.ex - p.x, s.ey - p.y)
      const reach = s.kind === 'keep' ? 1.5 : s.kind === 'exit' ? 0.9 : 1
      if (d < reach && d < best) { near = s; best = d }
    }
    this.near = near
    if (!near) return
    const arrived = this.goingTo === near && this.path.length === 0
    if (near.kind === 'exit' && p.y > this.area.h - 1) this.enter()
    else if (arrived) { this.goingTo = null; this.enter() }
  }
}

import { type Area, Black, groundAt, Ground, Hurdle, REGIONS, type Site, tileAt } from './area.ts'
import { type Behavior, LOOT, rollMob, runningPace, type Traits } from './mobs.ts'
import { makeOverworld } from './overworld.ts'
import { findPath, type Point } from './path.ts'
import { rng } from './rng.ts'
import { makeTown } from './town.ts'

// Everything that lives and moves, with no idea of how it is drawn.

export type Look = 'knight' | 'cleric' | 'merfolk' | 'wizard' | 'skeleton' | 'zombie' | 'goblin' | 'brute' | 'elf' | 'wolf' | 'courier' | 'villager' | 'hero'

/** idle: about its own business.  fallen: down a hole, about to be set back. peek and trip: a courier's nerves, while it flees. bolt: it has had enough, and is off for good. */
export type Mood = 'idle' | 'notice' | 'chase' | 'flee' | 'home' | 'hidden' | 'fallen' | 'peek' | 'trip' | 'bolt'

export interface Actor {
  id: number
  look: Look
  region: number
  name: string
  /** What sort of mob it is; the player and villagers have none. */
  traits: Traits | null
  size: number
  x: number
  y: number
  /** Height above the ground, in tiles. */
  z: number
  vx: number
  vy: number
  vz: number
  /** A shove, which dies away by itself. */
  kx: number
  ky: number
  /** Where it faces, in the world, as an angle. */
  facing: number
  /** Distance walked, which drives the legs. */
  stride: number
  mood: Mood
  timer: number
  /** Seconds left of being stunned, and of not being stunned again. */
  stun: number
  numb: number
  running: number
  /** How far it has lately gone along a road. */
  road: number
  /** Seconds of being chased that a courier has left in it before it bolts. */
  nerve: number
  /** Which way it last went round something: it keeps to that side rather than dithering. */
  side: number
  hx: number
  hy: number
  tx: number
  ty: number
  /** The last sound ground it stood on. */
  safeX: number
  safeY: number
}

/** A meeting, where a duel will begin one day. For now it is over in a moment, by itself. */
export interface Encounter { foe: Actor; how: 'caught' | 'ambush' | 'challenge' | 'loot'; left: number }
const MEETING = 0.5

/** Something that happened in a moment, for whoever draws the world to make a show of. */
export interface Happening { kind: 'swing' | 'hit' | 'block' | 'pop' | 'land' | 'jump' | 'fall' | 'rustle' | 'trip' | 'parry' | 'die' | 'spin' | 'bolt' | 'escape'; x: number; y: number; region: number; actor: Actor }

export const WALK = 4.4
const GRAVITY = 21.7
const LEAP = 6.1
/** How high one must be to clear a low obstacle, and how high its top is to stand on. */
const CLEARS = 0.2
export const LEDGE = 0.4
/** How near in height a mob must be to take hold of the player. */
const HOLD = 0.55
const SWING_EVERY = 0.42
/** How high one level of ground is, in tiles. */
export const STEP = 0.5
/** The sweep of a blow, which is drawn just as it strikes: how far it reaches, how wide to each side, how high, how long it takes, and in how many jumps. */
export const SLASH = { reach: 1.43, inner: 0.4, half: 1.3, up: 0.6, time: 0.2, frames: 4 }
/** How far round the sweep has come at a time since its start, from -half to half, or null when it is over. */
export function sweptTo(since: number): number | null {
  if (since >= SLASH.time) return null
  return -SLASH.half + ((Math.floor((since / SLASH.time) * SLASH.frames) + 1) / SLASH.frames) * SLASH.half * 2
}
/** What of a mob counts as struck when the slash is seen to touch it, for one of the player's size: its body, without what it holds or wears on its head. */
const BODY = { half: 0.36, tall: 1.6, deep: 0.6 }
/** How hard an ambusher springs. Until it comes down on the player, about half a second, it can be parried. */
const SPRING = LEAP * 1.05
/** How long a courier takes over a fall, of which the last part is getting up. */
export const TRIP = 1.15

/** A road is quicker, but only for those who follow it: they must have gone so far along it first, and it takes hold over so much more. */
const ROAD = { pace: 1.22, after: 1.5, over: 0.7 }
/** How long after a blow it can still be flicked round to the rear, how long the spin takes, how long the player may take to bring the cursor back, and what is left of their pace meanwhile. */
const FLICK = { window: 0.28, turn: 0.07, spin: 0.3, back: 0.7, pace: 0.45, after: 0.9 }
/** How much faster than the player a courier is once it bolts. */
const BOLT = 2.4

export interface Steer {
  /** The direction the player is pushing, in the world, with length up to 1. */
  x: number
  y: number
  /** Whether they have let go altogether, rather than having the cursor close by. */
  released?: boolean
}

const turnTo = (from: number, to: number) => Math.atan2(Math.sin(to - from), Math.cos(to - from))

export class Sim {
  readonly world: Area
  area: Area
  readonly player: Actor
  readonly color: number
  actors: Actor[] = []
  /** The site, and the guard, the player stands before, if any. */
  near: Site | null = null
  guard: Actor | null = null
  encounter: Encounter | null = null
  /** The way the player has been sent, if they have been, and what they are to enter or challenge at the end of it. */
  path: Point[] = []
  private errand: Site | Actor | null = null
  private stuck = 0
  /** Something to tell the player, which whoever shows it takes away. */
  notice: string | null = null
  /** What has happened since whoever draws the world last looked, which it empties. */
  happenings: Happening[] = []
  time = 0
  /** Changes whenever the player steps into another area, so a renderer knows to load it. */
  version = 0
  /** Seconds since the player last swung. */
  sinceSwing = 9
  /** Which way the blow went, and whom it has already struck. */
  swungAt = 0
  private readonly struck = new Set<number>()
  /** The way the player was running as the last blow began, and how long it can still be flicked round. */
  private ranTo = 0
  private flickLeft = 0
  private spun = false
  /** Seconds since the player spun, while they still run on by themselves; Infinity when they don't. */
  private carried = Infinity
  /** How far off a thing is sure to be out of sight. */
  horizon = 15
  /** How steeply the world is seen, as rise over run, so that what looks struck is struck. */
  slope = 0.84
  private mobs: Actor[] = []
  private town: Site | null = null
  private grace = 2
  private freeze = 0
  private reached: Uint8Array = new Uint8Array(0)
  private nextId = 0
  private readonly random = rng(99)

  constructor(seed: number, color: number) {
    this.color = color
    this.world = makeOverworld(seed)
    this.area = this.world
    const keep = this.world.sites.find(s => s.kind === 'keep' && s.region === color)!
    const home = this.world.sites
      .filter(s => s.kind === 'town' && s.region === color)
      .sort((a, b) => Math.hypot(a.x - keep.x, a.y - keep.y) - Math.hypot(b.x - keep.x, b.y - keep.y))[0] ?? keep
    this.player = this.actor('hero', color, 'You', null, home.ex, home.ey + 0.9)
    this.player.facing = Math.PI / 2
    this.populate()
    this.actors = this.mobs
  }

  private actor(look: Look, region: number, name: string, traits: Traits | null, x: number, y: number): Actor {
    return {
      id: this.nextId++, look, region, name, traits, size: traits?.size ?? 1, x, y, z: 0, vx: 0, vy: 0, vz: 0, kx: 0, ky: 0,
      facing: this.random() * 6.28, stride: 0, mood: 'idle', timer: this.random() * 3, stun: 0, numb: 0, running: 0, road: 0, nerve: 16 + this.random() * 12, side: 1,
      hx: x, hy: y, tx: x, ty: y, safeX: x, safeY: y,
    }
  }

  /** Puts one mob into the overworld. */
  spawn(behavior: Behavior, x: number, y: number, strength: number, region = this.world.region[tileAt(this.world, x, y)]): Actor {
    const t = rollMob(behavior, region, strength, this.random)
    const a = this.actor(t.look, region, t.name, t, x, y)
    if (behavior === 'ambush') { a.mood = 'hidden'; a.timer = 0 }
    if (behavior === 'guard') a.facing = Math.PI / 2
    this.mobs.push(a)
    return a
  }

  private populate() {
    const { w, h, blocked, hurdle, sites, ground } = this.world
    this.reached = this.flood()
    // The further from where the player starts, the harder.
    const hardness = (x: number, y: number) => {
      const far = Math.hypot(x - this.player.x, y - this.player.y) / (w * 0.6)
      return Math.max(1, Math.min(5, 1 + Math.floor(far * 3.2 + this.random() * 1.6)))
    }
    const scatter = (behavior: Behavior, count: number, apart: number, away: number, fits: (x: number, y: number) => boolean = () => true) => {
      for (let tries = 0, n = 0; tries < 9000 && n < count; tries++) {
        const x = Math.floor(this.random() * w), y = Math.floor(this.random() * h), k = y * w + x
        if (blocked[k] || hurdle[k] || !this.reached[k] || !fits(x, y)) continue
        if (Math.hypot(x - this.player.x, y - this.player.y) < away) continue
        if (sites.some(s => Math.hypot(s.x - x, s.y - y) < 5)) continue
        if (this.mobs.some(f => Math.hypot(f.x - x, f.y - y) < apart)) continue
        this.spawn(behavior, x + 0.5, y + 0.5, hardness(x, y))
        n++
      }
    }
    // Every place that matters has someone standing before it.
    for (const s of sites) {
      if (s.kind === 'keep') this.spawn('guard', s.ex + 1.1, s.ey + 0.2, 5, s.region)
      else if (s.kind === 'dungeon') this.spawn('guard', s.ex + 1, s.ey, hardness(s.x, s.y), s.region)
      else if (s.kind === 'shrine') this.spawn('guard', s.x, s.y, hardness(s.x, s.y), s.region)
    }
    // Ambushers lie beside the roads, where people pass.
    const byRoad = (x: number, y: number) => {
      if (ground[y * w + x] !== Ground.Natural) return false
      for (let v = -2; v <= 2; v++) for (let u = -2; u <= 2; u++) if (ground[(y + v) * w + x + u] === Ground.Road) return true
      return false
    }
    scatter('ambush', 16, 9, 14, byRoad)
    scatter('flee', 5, 12, 18)
    scatter('roam', 85, 6, 9)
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

  /** Sends the player walking to a point; to a place's entrance, and in, if the point is on that place. */
  walkTo(x: number, y: number) {
    const site = this.area.sites.find(s => Math.hypot(s.x - x, s.y - y) < (s.kind === 'keep' ? 1.9 : s.kind === 'door' ? 1.1 : 1.3))
    this.send(site?.ex ?? x, site?.ey ?? y, site ?? null)
  }

  /** Sends the player to a guard, to challenge it. */
  visit(guard: Actor) { this.send(guard.x, guard.y, guard) }

  private send(x: number, y: number, errand: Site | Actor | null) {
    if (this.encounter) return
    // Guards can't be walked through, so the way leads round them, but for the one it leads to.
    const { blocked } = this.area
    const posts = this.actors.filter(a => a.traits?.behavior === 'guard' && a !== errand).map(a => tileAt(this.area, a.x, a.y)).filter(k => !blocked[k])
    for (const k of posts) blocked[k] = 1
    this.path = findPath(this.area, this.player.x, this.player.y, x, y)
    for (const k of posts) blocked[k] = 0
    this.errand = errand
    this.stuck = 0
  }

  stop() { this.path = []; this.errand = null }

  jump() {
    const p = this.player
    if (this.encounter || p.mood === 'fallen' || !this.grounded(p)) return
    p.vz = LEAP
    this.happen('jump', p)
  }

  /** The ambusher now springing at the player, which can be parried, if there is one. */
  get ambusher(): Actor | null {
    const p = this.player
    return this.actors.find(a => a.traits?.behavior === 'ambush' && a.mood === 'chase' && Math.hypot(a.x - p.x, a.y - p.y) < 4.5) ?? null
  }

  /** Strikes at what is in front of the player. It wounds nothing: it throws back and stuns, and only for a while. But an ambusher is met in its leap, wherever it comes from, and that is the end of it. */
  swing(toward?: number) {
    const p = this.player
    if (this.encounter || p.mood === 'fallen' || this.sinceSwing < SWING_EVERY) return
    this.sinceSwing = 0
    this.struck.clear()
    const foe = this.ambusher
    if (foe) toward = Math.atan2(foe.y - p.y, foe.x - p.x)
    if (toward !== undefined) p.facing = toward
    this.swungAt = p.facing
    this.spun = false
    this.happen('swing', p)
    this.ranTo = Math.atan2(p.vy, p.vx)
    this.flickLeft = !foe && Math.hypot(p.vx, p.vy) > 1.5 ? FLICK.window : 0
    if (foe) {
      this.happen('parry', foe)
      this.kill(foe)
      this.freeze = 0.12
      this.grace = Math.max(this.grace, 0.8)
    }
  }

  /** Which way the player is running, while the blow just begun can still be flicked round; or null. */
  get flickable(): number | null { return this.flickLeft > 0 ? this.ranTo : null }

  /** Carries the blow on round to the rear: the player spins right about, strikes, and runs on the way they were going, a little slowed. */
  flick() {
    if (this.flickLeft <= 0 || this.encounter) return
    this.flickLeft = 0
    this.sinceSwing = 0
    this.swungAt = this.ranTo + Math.PI
    this.spun = true
    this.carried = 0
    this.happen('spin', this.player)
  }

  /** Strikes whoever the slash is touching at this moment of its sweep, once each. */
  private sweep() {
    const to = sweptTo(this.sinceSwing)
    if (to === null) return
    const p = this.player
    for (const a of this.actors) {
      if (!a.traits || a.mood === 'hidden' || a.mood === 'fallen' || this.struck.has(a.id) || !this.slashed(a, to)) continue
      this.struck.add(a.id)
      const give = 1 - a.traits.poise
      if (give <= 0 || a.numb > 0) { this.happen('block', a); continue }
      const dx = a.x - p.x, dy = a.y - p.y, away = Math.hypot(dx, dy) > 0.01 ? Math.atan2(dy, dx) : this.swungAt
      a.kx = Math.cos(away) * (5 + give * 7)
      a.ky = Math.sin(away) * (5 + give * 7)
      a.stun = 0.5 + give * 1.3
      // It can't be held for ever: once it comes round, it shrugs off blows for a time.
      a.numb = a.stun + 1.6
      this.freeze = 0.05
      this.happen('hit', a)
    }
  }

  /**
   * Whether the slash, so far round, is seen to touch a mob. Mobs are drawn as upright cards and the slash lies flat, so
   * this carries each point of the slash along the line of sight to the mob's card, and asks whether it falls on its body.
   */
  private slashed(a: Actor, to: number): boolean {
    const p = this.player, dx = a.x - p.x, dy = a.y - p.y, d = Math.hypot(dx, dy)
    if (d > 4) return false
    const half = BODY.half * a.size, tall = BODY.tall * a.size, deep = 0.2 + BODY.deep * a.size
    // A tall mob standing behind the player covers the slash on the screen, but isn't struck by it.
    if (d > 0.3 && Math.abs(turnTo(this.swungAt, Math.atan2(dy, dx))) > SLASH.half + Math.asin(Math.min(1, half / d))) return false
    const up = this.lift(p) - this.lift(a) + SLASH.up
    for (let r = SLASH.inner; r <= SLASH.reach + 0.001; r += (SLASH.reach - SLASH.inner) / 6)
      for (let w = -SLASH.half; w <= to + 0.001; w += SLASH.half / 10) {
        const x = Math.cos(this.swungAt + w) * r, y = Math.sin(this.swungAt + w) * r, at = up + (dy - y) * this.slope
        // Heads far in front of the slash cross it on the screen too, but no one takes that for a touch.
        if (Math.abs(x - dx) < half && Math.abs(dy - y) < deep && at > 0 && at < tall) return true
      }
    return false
  }

  /** Ends a mob for good. */
  private kill(a: Actor) {
    this.happen('die', a)
    this.remove(a)
  }

  private remove(a: Actor) {
    for (const from of new Set([this.mobs, this.actors])) {
      const i = from.indexOf(a)
      if (i >= 0) from.splice(i, 1)
    }
    if (this.guard === a) this.guard = null
    if (this.errand === a) this.stop()
  }

  /** The one button for doing things: it strikes at a mob within reach, or else enters or challenges what is near, or else strikes. */
  act(toward?: number) {
    const p = this.player
    const threatened = this.actors.some(a => a.traits && a.traits.behavior !== 'guard' && a.mood !== 'hidden' && a.stun <= 0 && Math.hypot(a.x - p.x, a.y - p.y) < SLASH.reach + a.size * 0.3)
    if (!threatened && !this.ambusher && (this.guard || this.near)) this.enter()
    else this.swing(toward)
  }

  /** Challenges the guard, or enters the site, that the player stands before. */
  enter() {
    const s = this.near
    if (this.guard) { this.meet(this.guard, 'challenge'); return }
    if (!s) return
    if (s.kind === 'exit') { this.leaveTown(); return }
    if (s.kind === 'town') { this.enterTown(s); return }
    this.notice = s.kind === 'dungeon' ? `${s.name} is sealed for now.` : `${s.name}: closed for now.`
  }

  private meet(foe: Actor, how: Encounter['how']) {
    this.stop()
    this.player.vx = this.player.vy = 0
    this.flickLeft = 0
    this.carried = Infinity
    this.encounter = { foe, how, left: MEETING }
  }

  private enterTown(site: Site) {
    this.town = site
    this.move(makeTown(site))
    const a = this.area
    this.actors = []
    for (let i = 0; i < 60 && this.actors.length < 9; i++) {
      const x = 8 + this.random() * 24, y = 10 + this.random() * 16
      if (a.blocked[tileAt(a, x, y)]) continue
      this.actors.push(this.actor('villager', site.region, 'Villager', null, x, y))
    }
  }

  private leaveTown() {
    const site = this.town!
    this.town = null
    this.move(this.world, site.ex, site.ey + 0.8)
    this.actors = this.mobs
    this.grace = 2
  }

  private move(area: Area, x = area.start.x, y = area.start.y) {
    this.area = area
    const p = this.player
    p.x = p.safeX = x
    p.y = p.safeY = y
    p.vx = p.vy = p.vz = p.kx = p.ky = p.z = 0
    p.facing = area.kind === 'town' ? -Math.PI / 2 : Math.PI / 2
    this.near = this.guard = null
    this.stop()
    this.flickLeft = p.road = 0
    this.carried = Infinity
    // A moment to see where one has come out, as the cursor is still wherever it was.
    this.freeze = 0.3
    this.version++
  }

  /** Ends a meeting. Until there are duels, the player is taken to have won it, and the mob is no more. */
  dismiss() {
    if (!this.encounter) return
    const foe = this.encounter.foe
    this.encounter = null
    this.grace = 2.5
    this.kill(foe)
  }

  private happen(kind: Happening['kind'], actor: Actor) {
    this.happenings.push({ kind, x: actor.x, y: actor.y, region: actor.region, actor })
    if (this.happenings.length > 60) this.happenings.shift()
  }

  step(dt: number, steer: Steer) {
    if (this.encounter) {
      if ((this.encounter.left -= dt) <= 0) this.dismiss()
      return
    }
    if (this.freeze > 0) { this.freeze -= dt; return }
    this.time += dt
    this.grace -= dt
    this.sinceSwing += dt
    this.flickLeft -= dt
    this.stepPlayer(dt, steer)
    // The body stays with the blow while it lasts, whichever way the feet go.
    if (this.spun && this.sinceSwing < FLICK.spin) this.player.facing = this.ranTo + this.spin(this.sinceSwing)
    else if (this.sinceSwing < SLASH.time) this.player.facing = this.swungAt
    this.sweep()
    for (const a of [...this.actors]) {
      this.stepActor(a, dt)
      if (this.encounter) return
    }
    this.look()
  }

  private footing(a: Actor): number {
    const plain = this.area.region[tileAt(this.area, a.x, a.y)] === Black ? 0.85 : 1
    return this.onRoad(a) ? plain + (ROAD.pace - plain) * Math.max(0, Math.min(1, (a.road - ROAD.after) / ROAD.over)) : plain
  }

  private onRoad(a: Actor): boolean {
    const g = this.area.ground[tileAt(this.area, a.x, a.y)]
    return g === Ground.Road || g === Ground.Bridge
  }

  /** How far round a spin has turned: quickly to the rear, there while the blow lasts, and on round to the front. */
  private spin(since: number): number {
    if (since < FLICK.turn) return (since / FLICK.turn) * Math.PI
    return since < SLASH.time ? Math.PI : Math.PI * (1 + (since - SLASH.time) / (FLICK.spin - SLASH.time))
  }

  /** How high an actor's feet are, wherever it is. */
  private lift(a: Actor): number { return groundAt(this.area, a.x, a.y) * STEP + a.z }

  /** Puts an actor somewhere near without lifting or lowering it, whatever the ground does. */
  private place(a: Actor, x: number, y: number) {
    const was = this.lift(a)
    a.x = x
    a.y = y
    a.z += was - this.lift(a)
  }

  private stepPlayer(dt: number, steer: Steer) {
    const p = this.player
    if (p.mood === 'fallen') { this.climbOut(p, dt); return }
    let { x, y } = steer, slowed = 1
    if (this.carried < Infinity) {
      // The cursor is behind the player now, which isn't meant as a wish to turn back: they run on until it is brought round.
      this.carried += dt
      const ahead = x * Math.cos(this.ranTo) + y * Math.sin(this.ranTo) > 0.2
      if (this.carried > FLICK.back || (this.carried > FLICK.spin && (ahead || steer.released))) this.carried = Infinity
      else {
        slowed = this.carried < FLICK.spin ? FLICK.pace : FLICK.after
        if (this.path.length) x = y = 0
        else { x = Math.cos(this.ranTo); y = Math.sin(this.ranTo) }
      }
    }
    const push = Math.hypot(x, y)
    if (push > 1) { x /= push; y /= push }
    if (push > 0.05) this.stop()
    else if (this.path.length) [x, y] = this.alongPath(dt)
    // Following a cursor, one walks into things: where the straight way is shut and one a little to the side isn't, take that.
    if (push > 0.05 && this.grounded(p)) {
      const want = Math.atan2(y, x), hard = Math.min(1, push)
      for (const off of [0, 0.45, 0.9]) {
        const side = [p.side, -p.side].find(s => this.open(p, want + off * s, 0.42, true) && this.open(p, want + off * s, 0.75, true))
        if (side === undefined) continue
        if (off) { p.side = side; x = Math.cos(want + off * side) * hard; y = Math.sin(want + off * side) * hard }
        break
      }
    }
    // In the air it is the leap that carries, whatever lies below.
    const pace = WALK * slowed * (this.grounded(p) ? this.footing(p) : Math.max(1.05, this.footing(p)))
    this.drive(p, x * pace, y * pace, dt, this.grounded(p) ? 14 : 6)
    for (const a of this.actors) {
      if (a.traits?.behavior !== 'guard') continue
      const dx = p.x - a.x, dy = p.y - a.y, d = Math.hypot(dx, dy), room = 0.3 + a.size * 0.28
      if (d < room && d > 0.001) {
        const nx = a.x + (dx / d) * room, ny = a.y + (dy / d) * room
        if (this.free(p, nx, ny)) this.place(p, nx, ny)
      }
    }
  }

  /** Which way to push to keep to the path. Sent somewhere by a click, the player sees to the jumping. */
  private alongPath(dt: number): [number, number] {
    const p = this.player, last = this.path.length === 1, t = this.path[0]
    const dx = t.x - p.x, dy = t.y - p.y, d = Math.hypot(dx, dy)
    this.stuck = Math.hypot(p.vx, p.vy) < 0.4 ? this.stuck + dt : 0
    if (this.stuck > 0.7) { this.stop(); return [0, 0] }
    if (d < (last ? 0.08 : 0.25)) { this.path.shift(); return this.path.length ? this.alongPath(0) : [0, 0] }
    // Caught by the shoulder on a corner, a jump is what helps too.
    if (this.hurdleAhead(p, dx / d, dy / d) || this.ledgeAhead(p, dx / d, dy / d) || this.stuck > 0.15) this.jump()
    const pace = last && this.grounded(p) ? Math.min(1, d * 3 + 0.2) : 1
    return [(dx / d) * pace, (dy / d) * pace]
  }

  private stepActor(a: Actor, dt: number) {
    const t = a.traits, p = this.player
    if (a.mood === 'fallen') { this.climbOut(a, dt); return }
    a.timer -= dt
    a.numb -= dt
    if (!t) { this.stroll(a, dt, 1.5); return }
    const toPlayer = Math.hypot(p.x - a.x, p.y - a.y)
    if (t.behavior === 'guard') {
      if (toPlayer < t.sight) a.facing += turnTo(a.facing, Math.atan2(p.y - a.y, p.x - a.x)) * (1 - Math.exp(-6 * dt))
      return
    }
    if (a.stun > 0) { a.stun -= dt; this.drive(a, 0, 0, dt, 8); if (t.behavior === 'flee') { a.nerve -= dt; this.touch(a, toPlayer) } return }
    if (a.mood === 'flee' || a.mood === 'peek' || a.mood === 'trip') a.nerve -= dt
    const wary = this.grace <= 0 && p.mood !== 'fallen'
    if (!['chase', 'flee', 'peek', 'trip', 'bolt'].includes(a.mood)) a.running = Math.max(0, a.running - dt * 1.5)

    switch (a.mood) {
      case 'hidden':
        // A stir in the leaves is all the warning there is.
        if (toPlayer < 7 && a.timer < 0) { a.timer = 1.6 + this.random() * 2.2; this.happen('rustle', a) }
        if (wary && a.numb <= 0 && toPlayer < t.sight) {
          a.mood = 'chase'
          a.vz = SPRING
          a.facing = Math.atan2(p.y - a.y, p.x - a.x)
          this.happen('pop', a)
        }
        return
      case 'notice':
        // A short pause of surprise gives the player a moment to see it coming.
        a.facing = Math.atan2(p.y - a.y, p.x - a.x)
        this.drive(a, 0, 0, dt, 10)
        if (a.timer < 0) { a.mood = t.behavior === 'flee' ? 'flee' : 'chase'; a.timer = 1.2 + this.random() * 1.2 }
        return
      case 'chase': {
        const lost = t.behavior === 'ambush' ? 14 : 9
        if (toPlayer > lost || Math.hypot(a.hx - a.x, a.hy - a.y) > lost + 8) { a.mood = 'home'; a.timer = 5; return }
        if (this.touch(a, toPlayer)) return
        if (t.behavior === 'ambush' && !this.grounded(a)) this.spring(a, dt)
        else this.run(a, p.x - a.x, p.y - a.y, dt)
        return
      }
      case 'flee': {
        if (this.touch(a, toPlayer)) return
        if (a.nerve < 0) { a.mood = 'bolt'; a.timer = 6; this.happen('bolt', a); return }
        // Once it has got away it settles wherever it got to.
        if (toPlayer > 13) { a.mood = 'idle'; a.hx = a.x; a.hy = a.y; a.timer = 1; return }
        if (a.timer < 0) {
          a.timer = 1.7 + this.random() * 1.7
          if (this.random() < LOOT[t.loot].trips) { a.mood = 'trip'; a.timer = TRIP; this.happen('trip', a); return }
          // It dares to look back only with some ground between them.
          if (toPlayer > 3.2) { a.mood = 'peek'; a.timer = 0.35 + this.random() * 0.3; return }
        }
        const [x, y] = this.wayOut(a, p)
        this.run(a, x, y, dt)
        return
      }
      case 'bolt': {
        if (this.touch(a, toPlayer)) return
        if (toPlayer > this.horizon || a.timer < 0) {
          this.happen('escape', a)
          this.notice = `The ${a.name} got away.`
          this.remove(a)
          return
        }
        const [x, y] = this.wayOut(a, p)
        this.run(a, x, y, dt)
        return
      }
      case 'peek':
        if (this.touch(a, toPlayer)) return
        this.drive(a, 0, 0, dt, 14)
        a.facing = Math.atan2(p.y - a.y, p.x - a.x)
        if (a.timer < 0 || toPlayer < 2.4) { a.mood = 'flee'; a.timer = 1.7 + this.random() * 1.7 }
        return
      case 'trip':
        // It slides on its face, lies there, and scrambles up.
        if (this.touch(a, toPlayer)) return
        this.drive(a, 0, 0, dt, 4)
        if (a.timer < 0) { a.mood = 'flee'; a.timer = 2 + this.random() * 1.5 }
        return
      case 'home': {
        const far = Math.hypot(a.hx - a.x, a.hy - a.y)
        if (far < 0.6) {
          if (t.behavior === 'ambush') { a.mood = 'hidden'; a.numb = 30; a.x = a.hx; a.y = a.hy; a.vx = a.vy = 0; a.timer = 3; return }
          a.mood = 'idle'
          a.timer = 1
        } else if (t.behavior === 'ambush' && toPlayer > 14) { a.x = a.hx; a.y = a.hy; return }
        a.tx = a.hx
        a.ty = a.hy
        break
      }
    }
    if (wary && toPlayer < t.sight && (a.mood === 'idle' || a.timer < 0) && t.behavior !== 'ambush') {
      a.mood = 'notice'
      a.timer = t.behavior === 'flee' ? 0.25 : 0.45
      return
    }
    this.stroll(a, dt, 1.6)
  }

  /** In its leap an ambusher bears down so as to land on the player, and not to hang over them. */
  private spring(a: Actor, dt: number) {
    const p = this.player, dx = p.x - a.x, dy = p.y - a.y, d = Math.max(0.01, Math.hypot(dx, dy))
    const left = (a.vz + Math.sqrt(Math.max(0, a.vz * a.vz + 2 * GRAVITY * (this.lift(a) - groundAt(this.area, p.x, p.y) * STEP - HOLD)))) / GRAVITY
    const pace = Math.min(a.traits!.pace * WALK, d / Math.max(0.06, left))
    this.drive(a, (dx / d) * pace, (dy / d) * pace, dt, 14)
  }

  /** Whether a mob has hold of the player; if so, they meet. */
  private touch(a: Actor, toPlayer: number): boolean {
    if (this.grace > 0 || toPlayer > 0.36 + a.size * 0.26 || Math.abs(this.lift(a) - this.lift(this.player)) > HOLD) return false
    const b = a.traits!.behavior
    this.meet(a, b === 'flee' ? 'loot' : b === 'ambush' ? 'ambush' : 'caught')
    return true
  }

  private stroll(a: Actor, dt: number, pace: number) {
    if (a.mood === 'idle' && a.timer < 0) {
      a.timer = 1.5 + this.random() * 3.5
      const turn = this.random() * 6.28, rest = this.random() < 0.35, far = 1 + this.random() * 3
      a.tx = rest ? a.x : a.hx + Math.cos(turn) * far
      a.ty = rest ? a.y : a.hy + Math.sin(turn) * far
    }
    const dx = a.tx - a.x, dy = a.ty - a.y, d = Math.hypot(dx, dy)
    if (d < 0.12) this.drive(a, 0, 0, dt, 10)
    else this.drive(a, (dx / d) * pace, (dy / d) * pace, dt, 9)
  }

  /** Runs towards a direction as fast as the mob now can, going round what stands in the way. */
  private run(a: Actor, dx: number, dy: number, dt: number) {
    const t = a.traits!
    a.running += dt
    const pace = WALK * (a.mood === 'bolt' ? BOLT : 1) * runningPace(t, {
      footing: this.footing(a), running: a.running, onHomeGround: this.area.region[tileAt(this.area, a.x, a.y)] === a.region,
    })
    const want = Math.atan2(dy, dx)
    let go = want
    for (const off of [0, 0.45, 0.9, 1.35, 1.8]) {
      const side = [a.side, -a.side].find(s => this.open(a, want + off * s, 0.45) && this.open(a, want + off * s, 0.9))
      if (side === undefined) continue
      go = want + off * side
      if (off) a.side = side
      break
    }
    const x = Math.cos(go), y = Math.sin(go)
    if (t.jumps && this.grounded(a) && this.hurdleAhead(a, x, y)) a.vz = LEAP
    this.drive(a, x * pace, y * pace, dt, 9)
  }

  private open(a: Actor, angle: number, far: number, leaps = !!a.traits?.jumps): boolean {
    const x = a.x + Math.cos(angle) * far, y = a.y + Math.sin(angle) * far
    if (x < 1 || y < 1 || x > this.area.w - 1 || y > this.area.h - 1) return false
    const k = tileAt(this.area, x, y)
    return !this.area.blocked[k] && (!this.area.hurdle[k] || leaps)
  }

  /** The best direction to flee in: away, but not into a corner, and not doubling back without need. */
  private wayOut(a: Actor, from: Actor): [number, number] {
    const away = Math.atan2(a.y - from.y, a.x - from.x), v = Math.hypot(a.vx, a.vy)
    let best = -Infinity, go = away
    for (let i = 0; i < 16; i++) {
      const w = (i / 16) * Math.PI * 2
      let clear = 0
      while (clear < 5 && this.open(a, w, 0.6 + clear * 0.8)) clear++
      const score = Math.cos(turnTo(away, w)) + clear * 0.3 + (v > 0.5 ? Math.cos(turnTo(Math.atan2(a.vy, a.vx), w)) * 0.35 : 0) - (clear === 0 ? 5 : 0)
      if (score > best) { best = score; go = w }
    }
    return [Math.cos(go), Math.sin(go)]
  }

  private drive(a: Actor, vx: number, vy: number, dt: number, grip: number) {
    const t = 1 - Math.exp(-grip * dt)
    a.vx += (vx - a.vx) * t
    a.vy += (vy - a.vy) * t
    const fade = Math.exp(-7 * dt)
    a.kx *= fade
    a.ky *= fade
    // Everyone but the player hops up a rise without being told.
    const v = Math.hypot(vx, vy)
    if (a !== this.player && v > 0.3 && this.grounded(a) && this.ledgeAhead(a, vx / v, vy / v)) a.vz = LEAP * 0.95
    const ox = a.x, oy = a.y, was = this.lift(a)
    const nx = a.x + (a.vx + a.kx) * dt
    if (this.free(a, nx, a.y)) a.x = nx
    else if (vx) this.slip(a, 0, Math.abs(a.vx) * dt, nx - a.x)
    const ny = a.y + (a.vy + a.ky) * dt
    if (this.free(a, a.x, ny)) a.y = ny
    else if (vy) this.slip(a, Math.abs(a.vy) * dt, 0, ny - a.y)
    a.z += was - this.lift(a)
    const moved = Math.hypot(a.x - ox, a.y - oy)
    a.road = this.onRoad(a) ? Math.min(ROAD.after + ROAD.over, a.road + moved) : Math.max(0, a.road - moved * 3)
    if (this.grounded(a)) a.stride += moved
    if (Math.hypot(vx, vy) > 0.3) a.facing += turnTo(a.facing, Math.atan2(vy, vx)) * (1 - Math.exp(-16 * dt))
    if (moved < 0.0005) { a.vx *= 0.8; a.vy *= 0.8 }
    this.fall(a, dt)
  }

  /** Walking square into the corner of something slides round it rather than stopping dead. */
  private slip(a: Actor, sx: number, sy: number, ahead: number) {
    for (const s of [-1, 1]) {
      const px = sy > 0 ? 0 : s, py = sy > 0 ? s : 0, by = (sx + sy) * 0.7
      const ax = sy > 0 ? ahead : 0, ay = sy > 0 ? 0 : ahead
      if (this.free(a, a.x + ax + px * 0.3, a.y + ay + py * 0.3) && this.free(a, a.x + px * by, a.y + py * by)) { a.x += px * by; a.y += py * by; return }
    }
  }

  private free(a: Actor, x: number, y: number): boolean {
    const { w, h, blocked, hurdle } = this.area, r = Math.min(0.4, 0.24 * Math.max(1, a.size))
    if (this.tooHigh(a, x, y, r)) return false
    // Over an obstacle already, or high enough to clear one, nothing about it stops anyone.
    let over = a.z > CLEARS
    for (const u of [-r, r])
      for (const v of [-r, r]) {
        const i = Math.floor(x + u), j = Math.floor(y + v)
        if (i < 0 || j < 0 || i >= w || j >= h || blocked[j * w + i]) return false
        if (hurdle[j * w + i] && !over) {
          if (!this.touchesHurdle(a, r)) return false
          over = true
        }
      }
    return true
  }

  /** Whether going to a point near by runs into the face of a rise that the feet aren't above. */
  private tooHigh(a: Actor, x: number, y: number, r: number): boolean {
    const top = this.lift(a) + 0.1, high = (u: number, v: number) => groundAt(this.area, u, v) * STEP > top
    if (high(x, y)) return true
    // Having stepped down off a rise the body still overlaps it, which mustn't hold it there.
    const shoulders = (u: number, v: number, pu: number, pv: number) =>
      high(x + u, y + v) || [-r, r].some(s => high(x + u + pu * s, y + v + pv * s) && !high(a.x + pu * s, a.y + pv * s) && !high(a.x + u + pu * s, a.y + v + pv * s))
    const dx = x - a.x, dy = y - a.y
    return (dx !== 0 && shoulders(Math.sign(dx) * r, 0, 0, 1)) || (dy !== 0 && shoulders(0, Math.sign(dy) * r, 1, 0))
  }

  private touchesHurdle(a: Actor, r: number): boolean {
    const { w, hurdle } = this.area
    for (const u of [-r, r]) for (const v of [-r, r]) if (hurdle[Math.floor(a.y + v) * w + Math.floor(a.x + u)]) return true
    return false
  }

  private hurdleAhead(a: Actor, dx: number, dy: number): boolean {
    const { hurdle } = this.area
    return !hurdle[tileAt(this.area, a.x, a.y)] && hurdle[tileAt(this.area, a.x + dx * 0.62, a.y + dy * 0.62)] > 0
  }

  private ledgeAhead(a: Actor, dx: number, dy: number): boolean {
    return groundAt(this.area, a.x + dx * 0.62, a.y + dy * 0.62) > groundAt(this.area, a.x, a.y)
  }

  /** How high the thing is that a walker's middle is over: the top of a log or a wall can be stood on. */
  private floor(a: Actor): number {
    const u = this.area.hurdle[tileAt(this.area, a.x, a.y)]
    return u === Hurdle.AlongX || u === Hurdle.AlongY ? LEDGE : 0
  }

  grounded(a: Actor): boolean { return a.vz <= 0 && a.z <= this.floor(a) + 0.001 }

  private fall(a: Actor, dt: number) {
    const pit = this.area.hurdle[tileAt(this.area, a.x, a.y)] === Hurdle.Pit
    const floor = this.floor(a)
    if (a.vz > 0 || a.z > floor || pit) {
      a.vz -= GRAVITY * dt
      a.z += a.vz * dt
      if (pit && a.z < -0.05) { a.mood = 'fallen'; a.timer = 0.55; this.stopFor(a); this.happen('fall', a); return }
      if (!pit && a.z <= floor) {
        if (a.vz < -3) this.happen('land', a)
        a.z = floor
        a.vz = 0
      }
    } else a.z = floor
    if (a.z === 0 && !this.touchesHurdle(a, 0.24)) { a.safeX = a.x; a.safeY = a.y }
  }

  private stopFor(a: Actor) {
    a.vx = a.vy = a.kx = a.ky = 0
    if (a === this.player) this.stop()
  }

  /** Down a hole: a moment out of sight, then back on the ground one jumped from, no worse for it. */
  private climbOut(a: Actor, dt: number) {
    a.timer -= dt
    a.z = Math.max(-1.6, a.z + a.vz * dt)
    a.vz -= GRAVITY * dt
    if (a.timer > 0) return
    a.x = a.safeX
    a.y = a.safeY
    a.z = a.vz = 0
    a.mood = a === this.player || !a.traits ? 'idle' : 'home'
    a.timer = 1
    if (a === this.player) this.grace = Math.max(this.grace, 0.8)
  }

  /** What is within reach, doing what the player was sent to do there, and walking out of a town across its edge. */
  private look() {
    const p = this.player
    let near: Site | null = null, best = Infinity
    for (const s of this.area.sites) {
      const d = Math.hypot(s.ex - p.x, s.ey - p.y)
      const reach = s.kind === 'keep' ? 1.5 : s.kind === 'exit' ? 0.9 : 1
      if (d < reach && d < best) { near = s; best = d }
    }
    this.near = near
    this.guard = this.actors.find(a => a.traits?.behavior === 'guard' && Math.hypot(a.x - p.x, a.y - p.y) < 1.2 + a.size * 0.3) ?? null
    if (near?.kind === 'exit' && p.y > this.area.h - 1) this.enter()
    else if (this.errand && (this.errand === this.guard || (!this.path.length && this.errand === near))) { this.stop(); this.enter() }
    else if (!this.path.length) this.errand = null
  }
}

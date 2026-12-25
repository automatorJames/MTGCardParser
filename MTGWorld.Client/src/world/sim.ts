import type { BeastLook } from '../art/bestiary.ts'
import { type Area, Black, groundAt, GROWTH, Ground, Hurdle, REGIONS, type Site, SOLID, tileAt, WATER, wetAt, type PropType } from './area.ts'
import { hourAt } from './day.ts'
import { breathe, type Den, makeDungeon, TIPTOE } from './dungeon.ts'
import { type Behavior, type Gait, GAITS, GRIT, LOOT, nextGait, PERSON, rollMob, runningPace, strayedBy, SULK, TETHER, type Traits } from './mobs.ts'
import { makeOverworld } from './overworld.ts'
import { townsfolk } from './people.ts'
import { findPath, findTiles, type Point } from './path.ts'
import { hash2, rng } from './rng.ts'
import { makeRoom } from './room.ts'
import { type Grade, keeperSays, makeShop, PLACES, shopGrades, shopName, tableTalk } from './shop.ts'
import { makeTown } from './town.ts'

// Everything that lives and moves, with no idea of how it is drawn.

export type Look = BeastLook | 'knight' | 'merfolk' | 'wizard' | 'skeleton' | 'goblin' | 'brute' | 'elf' | 'wolf' | 'golem' | 'construct' | 'scarecrow' | 'drifter' | 'courier' | 'villager' | 'hero'

/** idle: about its own business.  fallen: down a hole, about to be set back. peek and trip: a courier's nerves, while it flees. bolt: it has had enough, and is off for good. */
export type Mood = 'idle' | 'notice' | 'chase' | 'flee' | 'home' | 'hidden' | 'fallen' | 'peek' | 'trip' | 'bolt' | 'fume' | 'squeeze'
/** What a mob does with itself while it fumes. */
export type Antic = 'glare' | 'hop' | 'stamp' | 'huff' | 'turn'
const ANTICS: Record<Antic, number> = { glare: 0.7, hop: 1.1, stamp: 0.9, huff: 1.2, turn: 1 }
/** Seconds a mob goes on trying to get at a player who stands where it can't. */
const PATIENCE = 1.2
/** How long nothing can touch the player after a meeting, and how far everyone keeps from one who hasn't stirred since. */
export const SHIELD = 2.5
const BERTH = 3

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
  /** Seconds left of being stunned, and in which it has no mind to go after the player. */
  stun: number
  numb: number
  /** How many more blows it will put up with, once it has been struck; and whether that was the last, which it is yet to show. */
  grit: number
  fedUp: boolean
  running: number
  /** How it is running at this moment of a chase, what that makes of its pace, and how long it will go on so. */
  gait: Gait
  gaitPace: number
  gaitGoal: number
  gaitLeft: number
  /** The way round what lies between it and the player, if anything does, and seconds until it looks again. */
  route: Point[]
  replan: number
  /** Seconds of being chased that a courier has left in it before it bolts. */
  nerve: number
  /** Which way it last went round something: it keeps to that side rather than dithering. */
  side: number
  hx: number
  hy: number
  tx: number
  ty: number
  /** Where it last stood in its own land. */
  bx: number
  by: number
  /** The last sound ground it stood on. */
  safeX: number
  safeY: number
  /** While giving chase to a player who stands still: how near it has come, and how long it has come no nearer. */
  best: number
  /** Whether it was going round something when last looked at. */
  round: boolean
  vain: number
  antic: Antic
  /** The one before that. */
  anticWas: Antic
  /** Settles the looks of one of the townsfolk; what they have to say, and how much of it they have said. */
  variant: number
  lines: string[]
  said: number
  /** Seconds it will stand and wait for the player, who is on the way to it. */
  waits: number
  /** Which way it faces while it stays where it is, if it does; and the counter it serves at, which is what one goes to in order to deal with it. */
  stays?: number
  serves?: Site
}

/** What the player comes by or asks for that has to do with cards, which is for others to see to: a card found, so rare, at a place that has only the one, or carried by a courier; or a shop to trade in. */
export type Want = { kind: 'ante'; foe: string; deck: string; strength: number; life: number } | { kind: 'found'; rarity: number; place: string | null } | { kind: 'trade'; shop: number; grade: Grade; name: string; keeper: string; says: string }

/** Something the player can go up to and do something with. */
export type Interest = Site | Actor
export const isActor = (o: Interest): o is Actor => 'mood' in o

/** What someone is saying, or what the player sees in a thing, for as long as it takes to read. */
export interface Speech { of: Interest; text: string; left: number }

/** A meeting. It is over in a moment, by itself, unless whoever shows the world has the two sit down to a duel: then it lasts until that is settled. */
export interface Encounter { foe: Actor; how: 'caught' | 'ambush' | 'challenge' | 'loot'; left: number; dueling?: boolean }
export const MEETING = 0.5

/** Something that happened in a moment, for whoever draws the world to make a show of. */
export interface Happening { kind: 'swing' | 'hit' | 'block' | 'pop' | 'land' | 'jump' | 'fall' | 'rustle' | 'trip' | 'parry' | 'die' | 'bolt' | 'escape' | 'splash' | 'stamp' | 'fume' | 'squeeze' | 'wriggle' | 'phew' | 'chest' | 'shut' | 'purr' | 'notice' | 'surge' | 'kindle' | 'lit' | 'gate' | 'smash' | 'jingle' | 'snore' | 'whistle' | 'hush' | 'ah' | 'sneeze' | 'tame' | 'clear' | 'quit' | 'oof'; x: number; y: number; region: number; actor: Actor; /** How hard, for a splash. */ force: number }

export const WALK = 4.4
const GRAVITY = 21.7
const LEAP = 6.1
/** How fast a jump over something carries, beside a walk: a little further than it might, so that what looks as if it can be cleared is. */
const HOP = 1.18
/** What looks as though it might be jumped, and can't be. Nobody would try it with a tree. */
const TOO_BIG = new Set<PropType>(['rock', 'peak', 'bones', 'cog', 'pillar', 'crystal', 'husk', 'well', 'stall'])
/** How long the player is about it when they have tried: thrown back, sat there, and up again. */
export const OOF = 1.05
/** How high one must be to clear a low obstacle, and how high its top is to stand on. */
const CLEARS = 0.2
export const LEDGE = 0.4
/** How near in height a mob must be to take hold of the player. */
const HOLD = 0.55
/** A blow may cut the last one short and start over, as fast as anyone can press, so that it can be played like an instrument. But no one is struck more often than this, however fast it goes. */
const SWING_EVERY = 0.06, STRUCK_EVERY = 0.3
/** For how long before the player comes down a jump may already be asked for, to follow at once; for how long after, one still counts as following; and for how long after taking off a press is only the finger bouncing. */
export const AGAIN = { early: 0.16, late: 0.2, bounce: 0.12 }
/** How near one must be to talk to someone. */
const TALK = 1.3
/** How long the player holds out a hand. */
export const REACH_TIME = 0.4
/** How high one level of ground is, in tiles. */
export const STEP = 0.5
/** How high water stands over its bed, how far below that bed's top the feet sink, which makes it waist-deep, and how fast one wades. */
export const SURFACE = 0.6 * STEP
const SINK = 0.3, WADE = 0.5
/** A blow, which is drawn just as it strikes: how far it reaches, how wide to each side, how high; how long the slash takes to open, in how many jumps, and how long it lasts in all; and how fast it can be swung about meanwhile, in radians a second. */
export const SLASH = { reach: 1.43, inner: 0.4, half: 1.3, up: 0.6, open: 0.16, frames: 4, time: 0.4, turn: 30 }
/** How many of its jumps the slash has opened by, from 1 to all of them, or 0 when the blow is over. */
export const slashFrame = (since: number): number => (since >= SLASH.time ? 0 : Math.min(SLASH.frames, Math.floor((since / SLASH.open) * SLASH.frames) + 1))
/** How far round a slash reaches that has opened so much, from -half to half. */
export const sweptTo = (frame: number): number => -SLASH.half + (frame / SLASH.frames) * SLASH.half * 2
/** How far behind or before its middle a mob is struck, for one of the player's size. How wide and tall it is to a blow is its girth: its body, without what it holds or wears on its head. */
const DEEP = 0.6
/** How hard an ambusher springs. Until it comes down on the player, about half a second, it can be parried. */
const SPRING = LEAP * 1.05
/** How long a courier takes over a fall, of which the last part is getting up. */
export const TRIP = 1.15

/** How much faster than the player a courier is once it bolts. */
const BOLT = 2.4

export interface Steer {
  /** The direction the player is pushing, in the world, with length up to 1. */
  x: number
  y: number
  /** Whether they have let go altogether, rather than having the cursor close by. */
  released?: boolean
  /** Which way they point, which is where a blow goes for as long as it lasts. */
  aim?: number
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
  private errand: Interest | null = null
  private stuck = 0
  /** Something to tell the player, which whoever shows it takes away. */
  notice: string | null = null
  /** What has happened since whoever draws the world last looked, which it empties. */
  happenings: Happening[] = []
  /** And what they have come by or asked for, likewise. */
  wants: Want[] = []
  time = 0
  get hour(): number { return hourAt(this.time) }
  /** Changes whenever the player steps into another area, so a renderer knows to load it. */
  version = 0
  /** Seconds since the player last swung. */
  sinceSwing = 9
  /** Seconds since the player last held out a hand, and which way. */
  sinceReach = 9
  private reachedTo = 0
  /** What the player does with their legs in this jump, if it takes them over something: 1 kicks them up behind, 2 clicks the heels. */
  trick: 0 | 1 | 2 = 0
  private passed = false
  /** In a town, what is in front of the player and within reach. */
  target: Interest | null = null
  speech: Speech | null = null
  /** The town outside, while the player is in one of its houses; the rooms they have been in; and those whose chests they left open. */
  private street: { area: Area; actors: Actor[]; door: Site } | null = null
  private readonly rooms = new Map<string, Area>()
  private readonly opened = new Set<Area>()
  private readonly emptied = new Set<Area>()
  /** The dungeon the player is down, by its door, and those they have been down, as they left them. */
  private delve: Site | null = null
  private readonly dungeons = new Map<Site, { area: Area; actors: Actor[] }>()
  /** A flight through the air that isn't the player's idea, and seconds left of being black with soot after it. */
  private blown: { x: number; y: number; t: number } | null = null
  soot = 0
  private jingled = 0
  private readonly seen = new Map<Site, number>()
  /** The way the player was going as they jumped off a path, until they land. */
  private coast: { x: number; y: number } | null = null
  /** Which way the blow went, and whom it has already struck. */
  swungAt = 0
  private readonly struck = new Map<number, number>()
  /** Which way round the blow goes: 1 is clockwise, as seen from above, and -1 back again; and within how many seconds another has to follow to go back. */
  sweepWay: 1 | -1 = 1
  /** How many have followed in time upon the first, and how many there have been in all. */
  streak = 0
  blows = 0
  private readonly hitBy = new Map<number, number>()
  measure = 0.7
  /** Seconds since the first of a run of blows, each cutting short the one before. */
  private sinceFirst = 9
  /** The last way the player was led before the blow, which they keep to while it lasts; and whether the blow keeps to its mark, as a parry does. */
  private course: Steer = { x: 0, y: 0 }
  private steady = false
  /** How far off a thing is sure to be out of sight. */
  horizon = 15
  /** How steeply the world is seen, as rise over run, so that what looks struck is struck. */
  slope = 0.84
  private mobs: Actor[] = []
  private town: Site | null = null
  /** How good a shop each town has. */
  readonly shops: Map<number, Grade>
  private grace = 2
  /** Seconds left, after a meeting, in which nothing can touch the player or goes after them; and whether they have stood still ever since that meeting, when nothing comes near them for as long as that lasts. */
  shield = 0
  private away = false
  /** Whether the jump the player is in began in water, which is no way to get along faster. */
  private soaked = false
  /** How long the player's jump is to last, given how long it would, for whoever has a reason to stretch it a little; and whether there is something to clear, when it mustn't be less. */
  airs: ((natural: number, clearing: boolean, atOnce: boolean) => number) | null = null
  /** Whether another jump is to follow as soon as the player is down; whether they have had their one try at asking for it in this jump; how long they have been down; and how many jumps have followed one another so far. */
  private again = false
  private tried = false
  private down = 9
  private aloft = 0
  private chain = 0
  /** Whether the jump is the player's own idea, and not a clicked walk's; and seconds since it came to grief on something too big, or null. */
  private bold = false
  oof: number | null = null
  private bounced = { x: 0, y: 0 }
  private heft = GRAVITY
  /** The mobs that have been sent away, if they have. */
  private banished: Actor[] | null = null
  private freeze = 0
  private reached: Uint8Array = new Uint8Array(0)
  private nextId = 0
  private readonly random = rng(99)

  constructor(seed: number, color: number, world = makeOverworld(seed)) {
    this.color = color
    this.world = world
    this.area = this.world
    const keep = this.world.sites.find(s => s.kind === 'keep' && s.region === color)!
    const home = this.world.sites
      .filter(s => s.kind === 'town' && s.region === color)
      .sort((a, b) => Math.hypot(a.x - keep.x, a.y - keep.y) - Math.hypot(b.x - keep.x, b.y - keep.y))[0] ?? keep
    this.player = this.actor('hero', color, 'You', null, home.ex, home.ey + 0.9)
    this.player.facing = Math.PI / 2
    this.shops = shopGrades(world, home)
    this.populate()
    this.actors = this.mobs
  }

  private actor(look: Look, region: number, name: string, traits: Traits | null, x: number, y: number): Actor {
    return {
      id: this.nextId++, look, region, name, traits, size: traits?.size ?? 1, x, y, z: 0, vx: 0, vy: 0, vz: 0, kx: 0, ky: 0,
      facing: this.random() * 6.28, stride: 0, mood: 'idle', timer: this.random() * 3, stun: 0, numb: 0, grit: 0, fedUp: false, running: 0, gait: 'press', gaitPace: 1, gaitGoal: 1, gaitLeft: 0, route: [], replan: 0, nerve: 16 + this.random() * 12, side: 1,
      hx: x, hy: y, tx: x, ty: y, bx: x, by: y, safeX: x, safeY: y, best: Infinity, round: false, vain: 0, antic: 'glare', anticWas: 'glare', variant: 0, lines: [], said: 0, waits: 0,
    }
  }

  /** Sends every mob in the overworld away, or has them back where they were. */
  peace(on: boolean) {
    if (on === !!this.banished) return
    if (on) this.banished = this.mobs.splice(0)
    else { this.mobs.push(...this.banished!); this.banished = null; this.grace = Math.max(this.grace, 1.5) }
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
      for (let tries = 0, n = 0; tries < 30000 && n < count; tries++) {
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
    const many = (w * h) / 42000
    scatter('ambush', Math.round(16 * many), 9, 14, byRoad)
    scatter('flee', Math.round(5 * many), 12, 18)
    scatter('roam', Math.round(85 * many), 6, 9)
  }

  private flood(): Uint8Array {
    const { w, blocked } = this.world
    const seen = new Uint8Array(blocked.length)
    // With the gates shut each land is a world of its own, and all of them are lived in.
    const todo = [this.player, ...this.world.sites.filter(s => s.kind === 'keep').map(s => ({ x: s.ex, y: s.ey }))].map(s => tileAt(this.world, s.x, s.y))
    for (const k of todo) seen[k] = 1
    while (todo.length) {
      const k = todo.pop()!
      for (const n of [k - 1, k + 1, k - w, k + w]) if (n >= 0 && n < seen.length && !seen[n] && !blocked[n]) { seen[n] = 1; todo.push(n) }
    }
    return seen
  }

  get regionHere(): number {
    return this.area.region[tileAt(this.area, this.player.x, this.player.y)]
  }

  /** Whether the player is among friends, where no blade is drawn. */
  get calm(): boolean { return this.area.kind === 'town' || this.area.kind === 'room' }

  get placeName(): string {
    return this.area.kind !== 'world' ? this.area.name : REGIONS[this.regionHere]
  }

  /** Sends the player walking to a point; to a place's entrance, and in, if the point is on that place. */
  walkTo(x: number, y: number) {
    const site = this.area.sites.find(s => Math.hypot(s.x - x, s.y - y) < (s.kind === 'keep' ? 1.9 : s.kind === 'town' ? 1.8 : s.kind === 'door' ? 1.1 : s.kind === 'thing' ? 0.8 : 1.3))
    this.send(site?.ex ?? x, site?.ey ?? y, site ?? null)
  }

  /** Sends the player to someone or something, to do there whatever is to be done. One of the townsfolk stands still for it. */
  visit(to: Interest) {
    if (isActor(to)) {
      if (to.lines.length) to.waits = 15
      this.send(to.x, to.y, to)
    } else this.send(to.ex, to.ey, to)
  }

  private send(x: number, y: number, errand: Interest | null) {
    if (this.encounter) return
    // Guards can't be walked through, so the way leads round them, but for the one it leads to.
    const { blocked } = this.area
    const posts = this.actors.filter(a => a.traits?.behavior === 'guard' && a !== errand).map(a => tileAt(this.area, a.x, a.y)).filter(k => !blocked[k])
    for (const k of posts) blocked[k] = 1
    this.release(errand)
    this.coast = null
    this.path = findPath(this.area, this.player.x, this.player.y, x, y)
    for (const k of posts) blocked[k] = 0
    this.errand = errand
    this.stuck = 0
  }

  stop() { this.path = []; this.release(null); this.errand = null }

  /** Whoever was standing still for the player needn't any longer, unless they are where the player is going now. */
  private release(next: Interest | null) { if (this.errand && this.errand !== next && isActor(this.errand)) this.errand.waits = 0 }

  /** Jumps, as the player asks. That calls off a walk they were sent on: they come down where the jump takes them, and stay. */
  jump() {
    const p = this.player
    if (this.path.length && !this.encounter && p.mood !== 'fallen') {
      const v = Math.hypot(p.vx, p.vy)
      this.stop()
      this.coast = v > 0.5 ? { x: p.vx / v, y: p.vy / v } : null
    }
    if (this.airborne) this.ask()
    else this.bold = this.leap()
  }

  /** Whether the player is in a jump, and not falling down a hole or being thrown about. */
  private get airborne(): boolean { return !this.encounter && !this.blown && this.oof === null && this.player.mood !== 'fallen' && !this.grounded(this.player) }

  /** Asks in mid-air for another jump. It has to be done just before coming down, and there is one try to a jump, or hammering away at the key would do as well as good timing. */
  private ask() {
    const p = this.player, fall = p.z - this.floor(p), left = (p.vz + Math.sqrt(p.vz ** 2 + 2 * this.heft * Math.max(0, fall))) / this.heft
    if (this.aloft < AGAIN.bounce) return
    if (!this.tried && p.vz < 0 && left <= AGAIN.early) this.again = true
    this.tried = true
  }

  /** Shows that there is someone at the mouse. */
  private stir() {
    if (!this.away) return
    this.away = false
    // One who comes back to a quiet screen gets a moment before the hunt is on again.
    if (this.shield <= 0) this.grace = Math.max(this.grace, 0.8)
  }

  private leap(atOnce = false): boolean {
    const p = this.player
    if (this.encounter || this.blown || this.oof !== null || p.mood === 'fallen' || !this.grounded(p)) return false
    this.stir()
    this.bold = false
    this.soaked = this.wading
    this.passed = false
    const v = Math.hypot(p.vx, p.vy), dx = v > 0.5 ? p.vx / v : Math.cos(p.facing), dy = v > 0.5 ? p.vy / v : Math.sin(p.facing)
    this.trick = [0.4, 0.7, 1, 1.3, 1.6, 1.9, 2.2].some(d => this.area.hurdle[tileAt(this.area, p.x + dx * d, p.y + dy * d)]) ? (this.random() < 0.6 ? 1 : 2) : 0
    // It goes as high however long it is to last.
    const long = (2 * LEAP) / GRAVITY, longer = this.airs ? this.airs(long, this.trick > 0 || this.soaked, atOnce) / long : 1
    p.vz = LEAP / longer
    this.heft = GRAVITY / longer ** 2
    // Whoever asked too soon has broken off the row, though they may of course jump.
    this.chain = atOnce || (this.down < AGAIN.late && !this.tried) ? this.chain + 1 : 0
    this.again = this.tried = false
    this.aloft = 0
    this.happen('jump', p, this.chain)
    return true
  }

  /** The ambusher now springing at the player, which can be parried, if there is one. */
  get ambusher(): Actor | null {
    const p = this.player
    return this.actors.find(a => a.traits?.behavior === 'ambush' && a.mood === 'chase' && Math.hypot(a.x - p.x, a.y - p.y) < 4.5) ?? null
  }

  /** Strikes at what is in front of the player, who may go on turning the blow about while it lasts. It wounds nothing: it throws back and stuns, and only for a while. But an ambusher is met in its leap, wherever it comes from, and that is the end of it. */
  swing(toward?: number) {
    const p = this.player
    // No blades are drawn in town.
    if (this.calm) { this.reachOut(toward); return }
    if (this.encounter || this.blown || this.oof !== null || p.mood === 'fallen' || this.sinceSwing < SWING_EVERY) return
    this.stir()
    // Only one that isn't cut out of another can parry, or hammering away would always do it.
    const fresh = this.sinceSwing >= SLASH.time, foe = fresh ? this.ambusher : null
    const follows = this.sinceSwing < this.measure
    this.streak = follows ? this.streak + 1 : 0
    this.sweepWay = follows && this.sweepWay === 1 ? -1 : 1
    this.blows++
    if (fresh) { this.sinceFirst = 0; this.struck.clear(); this.hitBy.clear() }
    this.sinceSwing = 0
    if (foe) toward = Math.atan2(foe.y - p.y, foe.x - p.x)
    if (toward !== undefined) p.facing = toward
    this.swungAt = p.facing
    this.happen('swing', p)
    this.steady = !!foe
    if (foe) {
      this.happen('parry', foe)
      this.kill(foe)
      this.freeze = 0.12
      this.grace = Math.max(this.grace, 0.8)
    }
  }

  /** Strikes whoever the slash is touching at this moment of its sweep, once each. */
  private sweep() {
    const frame = slashFrame(this.sinceSwing), to = sweptTo(frame), p = this.player
    if (!frame) return
    if (this.area.den) this.strikeThings(this.area.den, to)
    for (const a of this.actors) {
      if (!a.traits || a.mood === 'hidden' || a.mood === 'fallen' || this.hitBy.get(a.id) === this.blows || this.time < (this.struck.get(a.id) ?? 0) || !this.slashed(a, to)) continue
      // Once to a blow; and by a run of them, no sooner again than so.
      this.struck.set(a.id, this.time + STRUCK_EVERY)
      this.hitBy.set(a.id, this.blows)
      const give = 1 - a.traits.poise
      if (give <= 0) { this.happen('block', a); continue }
      const dx = a.x - p.x, dy = a.y - p.y, away = Math.hypot(dx, dy) > 0.01 ? Math.atan2(dy, dx) : this.swungAt
      a.kx = Math.cos(away) * (5 + give * 7)
      a.ky = Math.sin(away) * (5 + give * 7)
      a.stun = 0.5 + give * 1.3
      // Every blow counts, however soon after the last, and before long it has had enough.
      if (a.traits.behavior === 'roam' && !a.fedUp && a.numb <= 0) {
        a.grit ||= GRIT[Math.floor(this.random() * GRIT.length)]
        a.fedUp = --a.grit === 0
      }
      this.freeze = 0.05
      this.happen('hit', a)
    }
  }

  /** Fires that a spark will light, and pots, which were asking for it. */
  private strikeThings(den: Den, to: number) {
    const p = this.player
    const touched = (x: number, y: number) => {
      const off = turnTo(this.swungAt, Math.atan2(y - p.y, x - p.x)) * this.sweepWay
      return Math.hypot(x - p.x, y - p.y) < SLASH.reach + 0.3 && off > -SLASH.half - 0.25 && off < to + 0.25
    }
    for (const f of den.fires) {
      if (f.lit || !touched(f.site.x, f.site.y)) continue
      f.lit = true
      f.site.name = 'Brazier'
      this.happenAt('lit', f.site)
      if (den.open || den.fires.some(o => !o.lit)) continue
      den.open = true
      for (const k of den.gate) this.area.blocked[k] = 0
      const k = den.gate[1]
      this.happenAt('gate', { x: (k % this.area.w) + 0.5, y: Math.floor(k / this.area.w) + 0.5, region: f.site.region })
      this.notice = 'Somewhere to the north, a gate goes down.'
    }
    for (const q of den.pots) {
      if (!q.whole || !touched(q.x, q.y)) continue
      q.whole = false
      this.area.blocked[q.k] = 0
      this.happenAt('smash', { x: q.x, y: q.y, region: this.regionHere })
    }
  }

  /**
   * Whether the slash, so far round, is seen to touch a mob. Mobs are drawn as upright cards and the slash lies flat, so
   * this carries each point of the slash along the line of sight to the mob's card, and asks whether it falls on its body.
   */
  private slashed(a: Actor, to: number): boolean {
    const p = this.player, dx = a.x - p.x, dy = a.y - p.y, d = Math.hypot(dx, dy)
    if (d > 4) return false
    const [front, side, high] = a.traits?.girth ?? PERSON, half = (Math.abs(Math.cos(a.facing)) > Math.abs(Math.sin(a.facing)) * 0.9 ? side : front) * a.size, tall = high * a.size, deep = 0.2 + DEEP * a.size
    // A tall mob standing well behind the player covers the slash on the screen, but isn't struck by it. One a little behind is, if an end of the slash reaches it.
    if (d > 0.3 && Math.abs(turnTo(this.swungAt, Math.atan2(dy, dx))) > SLASH.half + 0.35 + Math.asin(Math.min(1, half / d))) return false
    const up = this.lift(p) - this.lift(a) + SLASH.up
    for (let r = SLASH.inner; r <= SLASH.reach + 0.001; r += (SLASH.reach - SLASH.inner) / 6)
      for (let w = -SLASH.half; w <= to + 0.001; w += SLASH.half / 10) {
        // Towards its ends the slash is drawn only far out; there is nothing of it close to the player there.
        if (Math.abs(w) > 1 && r < 1) continue
        const x = Math.cos(this.swungAt + w * this.sweepWay) * r, y = Math.sin(this.swungAt + w * this.sweepWay) * r, at = up + (dy - y) * this.slope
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
    if (this.calm) { this.reachOut(toward); return }
    const threatened = this.actors.some(a => a.traits && a.traits.behavior !== 'guard' && a.mood !== 'hidden' && a.stun <= 0 && Math.hypot(a.x - p.x, a.y - p.y) < SLASH.reach + a.size * 0.3)
    if (!threatened && !this.ambusher && (this.guard || this.near)) this.enter()
    else this.swing(toward)
  }

  /** Holds out a hand, and does what there is to do with whatever is in front of the player. */
  private reachOut(toward?: number, to: Interest | null = this.target) {
    const p = this.player
    if (this.sinceReach < REACH_TIME) return
    this.sinceReach = 0
    this.reachedTo = to ? Math.atan2(to.y - p.y, to.x - p.x) : (toward ?? p.facing)
    if (!to) return
    if (isActor(to)) {
      to.waits = 0
      this.say(to, to.lines[to.said++ % to.lines.length])
    } else this.use(to)
  }

  /** Does with a thing or a door what one does with it. */
  private use(to: Site) {
    const den = this.area.den
    if (to.kind === 'exit') this.leave()
    else if (to.kind === 'door') this.enterHouse(to)
    else if (to.piece === 'chest') this.useChest(to)
    else if (to.piece === 'counter') {
      const id = this.town!.id
      this.wants.push({ kind: 'trade', shop: id, grade: this.shops.get(id) ?? 0, name: this.area.name, keeper: to.name, says: keeperSays(this.random, this.shops.get(id) ?? 0) })
    }
    else if (den?.fires.some(f => f.site === to && !f.lit)) this.swing(Math.atan2(to.y - this.player.y, to.x - this.player.x))
    else if (to.lines) {
      if (to.piece === 'cat' || (to.piece === 'dragon' && den?.dragon.tame)) this.happenAt('purr', to)
      const n = this.seen.get(to) ?? 0
      this.seen.set(to, n + 1)
      this.say(to, to.lines[n % to.lines.length])
    }
  }

  /** Whether the chest in the room the player is in stands open. It stays as it was left. */
  get chestOpen(): boolean { return this.opened.has(this.area) }

  private useChest(chest: Site) {
    const open = !this.chestOpen
    if (open) this.opened.add(this.area)
    else this.opened.delete(this.area)
    this.happenAt(open ? 'chest' : 'shut', chest)
    this.say(chest, chest.lines![open ? 0 : 1])
    if (open && !this.emptied.has(this.area)) {
      this.emptied.add(this.area)
      if (this.area.den) this.wants.push({ kind: 'found', rarity: 3, place: `den/${this.delve!.id}` })
      else if (this.area.prize !== undefined) this.wants.push({ kind: 'found', rarity: this.area.prize, place: `chest/${this.town!.id}` })
    }
    const d = this.area.den?.dragon
    if (!open || !d || d.tame) return
    d.tame = true
    d.tickle = d.voiced = 0
    d.speak = 3.2
    Object.assign(d.site, { name: 'Dragon', verb: 'Pet', lines: ['She leans into it. The floor hums.', 'Her scales are as warm as a stove.', 'One wing lifts, to let you at the good spot.'] })
  }

  private say(of: Interest, text: string) { this.speech = { of, text, left: 1.8 + text.length * 0.055 } }

  /** Goes out of the house, the town or the dungeon the player is in, from wherever in it they are. */
  leave() {
    if (this.encounter) return
    if (this.area.kind === 'dungeon') this.leaveDungeon()
    else if (this.area.kind === 'room') this.leaveHouse()
    else if (this.area.kind === 'town') this.leaveTown()
  }

  private enterHouse(door: Site) {
    this.street = { area: this.area, actors: this.actors, door }
    const key = `${this.town!.id}/${door.id}`
    let room = this.rooms.get(key)
    if (!room) this.rooms.set(key, (room = door.id === 0 ? makeShop(door, shopName(this.world, this.town!, this.shops)) : makeRoom(door, this.prizeBehind(door))))
    this.move(room)
    this.actors = door.id === 0 ? this.patrons(room) : []
  }

  /** One house in each town has a card in its chest: how rare a one, or undefined for the others. */
  private prizeBehind(door: Site): number | undefined {
    const { id } = this.town!, luck = hash2(id, 1, 77)
    return door.id === 1 + Math.floor(hash2(id, 2, 77) * 7) ? (luck < 0.45 ? 0 : luck < 0.85 ? 1 : 2) : undefined
  }

  /** Who is in a shop: whoever keeps it, two at each table, and someone looking about. The same people each time. */
  private patrons(room: Area): Actor[] {
    // They come from all over, so that none is out in the street as well.
    const { id, region } = this.town!, r = rng(7000 + id * 13), people = townsfolk(r, (region + 1 + (id % 8)) % 9, this.town!.name, 'the next town', 14).filter(o => o.size > 0.85).slice(0, 6)
    const counter = room.sites.find(s => s.piece === 'counter')!, talk = tableTalk(r, PLACES.seats.length)
    return people.map((one, i) => {
      const keeper = i === 0, seat = i === 5 ? null : keeper ? PLACES.keeper : PLACES.seats[i - 1], at = seat ?? PLACES.about
      const who = Object.assign(this.actor('villager', region, one.name, null, at.x, at.y), { variant: one.variant, lines: one.lines.filter((_, n) => n !== 1), size: one.size })
      if (seat) who.facing = who.stays = seat.facing
      if (!keeper && seat) who.lines = [...talk[i - 1], ...one.lines.slice(0, 1)]
      if (keeper) {
        // Whatever else they do, they sell cards; and they are dealt with over the counter.
        who.name = counter.name = `${one.name.split(' ')[0]} the Shopkeeper`
        who.lines = []
        who.serves = counter
      }
      return who
    })
  }

  /** Back to the street just as it was. */
  private leaveHouse() {
    const { area, actors, door } = this.street!
    this.street = null
    this.move(area, door.ex, door.ey + 0.35, Math.PI / 2)
    this.actors = actors
  }

  private enterDungeon(site: Site) {
    let down = this.dungeons.get(site)
    if (!down) {
      const area = makeDungeon(site)
      down = { area, actors: [] }
      this.dungeons.set(site, down)
      for (const [x, y] of area.den.posts) {
        const t = rollMob('roam', site.region, 2, this.random)
        down.actors.push(this.actor(t.look, site.region, t.name, t, x, y))
      }
    }
    this.delve = site
    this.move(down.area)
    this.actors = down.actors
    this.grace = 2
  }

  private leaveDungeon() {
    const site = this.delve!
    this.delve = null
    this.move(this.world, site.ex, site.ey + 0.8)
    this.actors = this.mobs
    this.grace = 2
  }

  /** Lights the torches as the player comes by, and sees to the dragon and what she makes of them. */
  private stepDen(den: Den, dt: number) {
    const p = this.player, d = den.dragon, here = p.y < den.threshold && !this.blown
    for (const t of den.torches) if (!t.lit && Math.hypot(t.x - p.x, t.y - p.y) < 6.5) { t.lit = true; this.happenAt('kindle', { x: t.x, y: t.y, region: this.regionHere }) }
    if (den.coins.has(tileAt(this.area, p.x, p.y)) && this.grounded(p) && Math.abs(p.stride - this.jingled) > 0.6) { this.jingled = p.stride; this.happenAt('jingle', { x: p.x, y: p.y, region: this.regionHere }) }
    const v = Math.hypot(p.vx, p.vy), noise = !here ? 0 : v > TIPTOE || !this.grounded(p) ? Math.max(0.5, v / WALK) : this.sinceSwing < SLASH.time ? 0.8 : 0
    const heard = breathe(d, dt, noise, this.random)
    if (heard) this.happenAt(heard, d.site)
    if (heard === 'sneeze') {
      this.stop()
      this.blown = { x: p.x, y: p.y, t: 0 }
      this.soot = 9
    }
    if (d.speak > 0 && (d.speak -= dt) <= 0) { this.say(d.site, 'Mm? Oh. Take it, dear. I have two.'); this.happenAt('tame', d.site) }
  }

  /** Tumbles through the air to the mat at the door of her chamber. */
  private fly(dt: number) {
    const p = this.player, b = this.blown!, { x, y } = this.area.den!.mat
    b.t = Math.min(1, b.t + dt / 0.85)
    p.x = p.safeX = b.x + (x - b.x) * b.t
    p.y = p.safeY = b.y + (y - b.y) * b.t
    p.z = Math.sin(b.t * Math.PI) * 2.4
    p.vx = p.vy = p.vz = p.kx = p.ky = 0
    p.facing = -Math.PI / 2
    if (b.t < 1) return
    p.z = 0
    this.blown = null
    this.happen('land', p)
  }
  get tumbling(): number { return this.blown ? Math.max(0.001, this.blown.t) : 0 }

  /** Challenges the guard, or enters the site, that the player stands before. */
  enter() {
    if (this.calm) { this.reachOut(); return }
    const s = this.near
    if (this.guard) { this.meet(this.guard, 'challenge'); return }
    if (!s) return
    if (this.area.kind === 'dungeon') this.use(s)
    else if (s.kind === 'town') this.enterTown(s)
    else if (s.kind === 'dungeon') this.enterDungeon(s)
    else this.notice = `${s.name}: closed for now.`
  }

  private meet(foe: Actor, how: Encounter['how']) {
    this.stop()
    this.player.vx = this.player.vy = 0
    this.encounter = { foe, how, left: MEETING }
    if (how === 'loot') this.wants.push({ kind: 'found', rarity: foe.traits!.loot - 1, place: null })
    else if (foe.traits!.deck) this.wants.push({ kind: 'ante', foe: foe.name, deck: foe.traits!.deck, strength: foe.traits!.strength, life: foe.traits!.life })
  }

  private enterTown(site: Site) {
    this.town = site
    this.move(makeTown(site))
    const a = this.area
    this.actors = []
    // The same people live there each time.
    const r = rng(9000 + site.id * 31)
    const next = this.world.sites.filter(s => s.kind === 'town' && s !== site).sort((u, v) => Math.hypot(u.x - site.x, u.y - site.y) - Math.hypot(v.x - site.x, v.y - site.y))[0]
    const folk = townsfolk(r, site.region, site.name, next?.name ?? 'the next town', 12)
    for (let i = 0; i < 400 && folk.length; i++) {
      const x = 8 + r() * 24, y = 10 + r() * 16
      if (a.blocked[tileAt(a, x, y)] || this.actors.some(o => Math.hypot(o.x - x, o.y - y) < 2)) continue
      const one = folk.pop()!, who = this.actor('villager', site.region, one.name, null, x, y)
      this.actors.push(Object.assign(who, { variant: one.variant, lines: one.lines, size: one.size }))
    }
  }

  private leaveTown() {
    const site = this.town!
    this.town = null
    this.move(this.world, site.ex, site.ey + 0.8)
    this.actors = this.mobs
    this.grace = 2
  }

  private move(area: Area, x = area.start.x, y = area.start.y, facing = area.kind === 'world' ? Math.PI / 2 : -Math.PI / 2) {
    this.area = area
    const p = this.player
    p.x = p.safeX = x
    p.y = p.safeY = y
    p.vx = p.vy = p.vz = p.kx = p.ky = p.z = 0
    this.blown = this.oof = null
    p.facing = facing
    this.near = this.guard = this.target = this.speech = this.coast = null
    this.stop()
    this.course = { x: 0, y: 0 }
    // A moment to see where one has come out, as the cursor is still wherever it was.
    this.freeze = 0.3
    this.version++
  }

  /** The two sit down to a duel, and the world waits for them. */
  duel() { if (this.encounter) this.encounter.dueling = true }

  /**
   * Ends a meeting. A mob that was beaten is no more. One that wasn't makes off, card and all, and a guard stays where it
   * is. A meeting with nothing to play for counts as won.
   */
  dismiss(won = true) {
    if (!this.encounter) return
    const foe = this.encounter.foe
    this.encounter = null
    this.shield = SHIELD
    this.away = true
    if (won) this.kill(foe)
    else if (foe.traits!.behavior !== 'guard') {
      foe.mood = 'bolt'
      foe.timer = 6
      foe.nerve = -1
      this.happen('bolt', foe)
    }
  }

  private happen(kind: Happening['kind'], actor: Actor, force = 0) {
    this.happenings.push({ kind, x: actor.x, y: actor.y, region: actor.region, actor, force })
    if (this.happenings.length > 60) this.happenings.shift()
  }

  /** As much, but of a thing and not of anyone. */
  private happenAt(kind: Happening['kind'], s: { x: number; y: number; region: number }) { this.happenings.push({ kind, x: s.x, y: s.y, region: s.region, actor: this.player, force: 0 }) }

  step(dt: number, steer: Steer) {
    if (this.encounter) {
      if (!this.encounter.dueling && (this.encounter.left -= dt) <= 0) this.dismiss()
      return
    }
    if (this.freeze > 0) { this.freeze -= dt; return }
    this.time += dt
    this.grace -= dt
    this.shield = Math.max(0, this.shield - dt)
    if (Math.hypot(steer.x, steer.y) > 0.05 || this.path.length) this.stir()
    this.sinceSwing += dt
    this.sinceFirst += dt
    this.sinceReach += dt
    this.soot = Math.max(0, this.soot - dt)
    // While a blow lasts, pointing elsewhere turns the blow and not the walk, which goes on as it was. In a run of them that is so of the first alone, or whoever kept on striking could never turn.
    const striking = this.sinceSwing < SLASH.time, reaching = this.sinceReach < REACH_TIME, busy = this.sinceFirst < SLASH.time || reaching
    if (!busy || steer.released) this.course = steer
    this.stepPlayer(dt, busy && Math.hypot(this.course.x, this.course.y) > 0.05 ? this.course : steer)
    if (this.airborne) { this.down = 0; this.aloft += dt }
    else {
      if (this.again && this.grounded(this.player)) this.bold = this.leap(true)
      this.again = false
      this.down += dt
    }
    if (striking) {
      if (steer.aim !== undefined && !this.steady) {
        const turn = turnTo(this.swungAt, steer.aim), most = SLASH.turn * dt
        this.swungAt += Math.max(-most, Math.min(most, turn))
      }
      this.player.facing = this.swungAt
    } else if (reaching) this.player.facing = this.reachedTo
    this.sweep()
    if (this.area.den) this.stepDen(this.area.den, dt)
    if (this.speech && ((this.speech.left -= dt) <= 0 || Math.hypot(this.speech.of.x - this.player.x, this.speech.of.y - this.player.y) > ((!isActor(this.speech.of) && this.speech.of.reach) || 0) + 4.5)) this.speech = null
    for (const a of [...this.actors]) {
      // Far out of sight, whoever is only passing the time can do without.
      if (a.mood === 'idle' && Math.abs(a.x - this.player.x) + Math.abs(a.y - this.player.y) > 70) continue
      this.stepActor(a, dt)
      if (this.encounter) return
    }
    this.look(steer.aim)
  }

  /** For whoever is working on the game: puts the player down at a spot, or as near it as anyone can stand. */
  teleport(x: number, y: number): boolean {
    const { w, h, blocked, hurdle } = this.area, p = this.player
    if (this.encounter) return false
    let best = Infinity, at = -1
    for (let far = 0; far < 40 && best === Infinity; far += 6)
      for (let j = Math.max(1, Math.floor(y) - far); j <= Math.min(h - 2, Math.floor(y) + far); j++)
        for (let i = Math.max(1, Math.floor(x) - far); i <= Math.min(w - 2, Math.floor(x) + far); i++) {
          const k = j * w + i, d = Math.hypot(i + 0.5 - x, j + 0.5 - y)
          if (d < best && !hurdle[k] && (!blocked[k] || blocked[k] === WATER)) { best = d; at = k }
        }
    if (at < 0) return false
    this.stop()
    this.blown = this.oof = this.speech = this.coast = null
    this.again = false
    p.mood = 'idle'
    p.x = p.safeX = (at % w) + 0.5
    p.y = p.safeY = Math.floor(at / w) + 0.5
    p.vx = p.vy = p.vz = p.kx = p.ky = p.z = 0
    // As after coming out of a town, there is a moment to look about.
    this.grace = Math.max(this.grace, 1.5)
    return true
  }

  /** Whether the player is over water; only they ever go in. */
  private over(a: Actor, x = a.x, y = a.y): boolean { return a === this.player && wetAt(this.area, x, y) }

  /** Whether the player stands in water. */
  get wading(): boolean { return this.over(this.player) && this.player.z < SURFACE - 0.1 }

  private footing(a: Actor): number {
    if (this.over(a) && this.grounded(a)) return WADE
    return this.area.kind !== 'dungeon' && this.area.region[tileAt(this.area, a.x, a.y)] === Black ? 0.85 : 1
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
    if (this.blown) { this.fly(dt); return }
    if (p.mood === 'fallen') { this.oof = null; this.climbOut(p, dt); return }
    if (this.oof !== null) { this.recover(dt); return }
    let { x, y } = steer
    const push = Math.hypot(x, y)
    if (push > 1) { x /= push; y /= push }
    if (this.coast && push > 0.05) this.coast = null
    if (this.coast && this.grounded(p)) { this.coast = null; p.vx = p.vy = 0 }
    if (this.coast) ({ x, y } = this.coast)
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
    // In the air it is the leap that carries, whatever lies below; but a leap out of water carries no faster than wading.
    if (this.grounded(p)) this.soaked = false
    const pace = WALK * (this.grounded(p) ? this.footing(p) : this.soaked ? WADE : Math.max(this.trick ? HOP : 1.05, this.footing(p)))
    this.drive(p, x * pace, y * pace, dt, this.grounded(p) ? 24 : 7)
    if (this.bold && !this.grounded(p) && Math.hypot(x, y) > 0.3) this.bump(x, y)
    const under = this.area.hurdle[tileAt(this.area, p.x, p.y)]
    if (!this.grounded(p)) this.passed ||= under > 0
    else {
      this.trick = 0
      // To come down on top and step off the far side will do as well.
      if (this.passed && !under) { this.passed = false; this.happen('clear', p) }
    }
    for (const a of this.actors) {
      if (a.traits?.behavior !== 'guard') continue
      const dx = p.x - a.x, dy = p.y - a.y, d = Math.hypot(dx, dy), room = 0.3 + a.size * 0.28
      if (d < room && d > 0.001) {
        const nx = a.x + (dx / d) * room, ny = a.y + (dy / d) * room
        if (this.free(p, nx, ny)) this.place(p, nx, ny)
      }
    }
  }

  /** Sees whether a jump has come up square against something too big for it, once it is far enough off the ground to have been a fair try. */
  private bump(x: number, y: number) {
    const p = this.player, d = Math.hypot(x, y), dx = x / d, dy = y / d, i = Math.floor(p.x + dx * 0.45), j = Math.floor(p.y + dy * 0.45), k = j * this.area.w + i
    if (p.z - this.floor(p) < 0.3 || p.mood === 'fallen' || !this.area.blocked[k] || this.area.blocked[k] === WATER) return
    const tx = i + 0.5 - p.x, ty = j + 0.5 - p.y
    if ((tx * dx + ty * dy) / (Math.hypot(tx, ty) || 1) < 0.75) return
    if (!this.area.props.some(o => TOO_BIG.has(o.type) && Math.abs(o.x - i - 0.5) < 0.75 && Math.abs(o.y - j - 0.5) < 0.75)) return
    this.stop()
    this.bold = this.passed = false
    this.coast = null
    this.trick = this.oof = 0
    this.bounced = { x: -dx, y: -dy }
    this.heft = GRAVITY
    p.vz = 2.4
    p.vx = -dx * 2.6
    p.vy = -dy * 2.6
    this.happen('oof', p)
  }

  /** Flies back from it, sits there, and gets up again. */
  private recover(dt: number) {
    const p = this.player, up = !this.grounded(p), { x, y } = this.bounced
    this.oof! += dt
    this.drive(p, up ? x * 2.6 : 0, up ? y * 2.6 : 0, dt, up ? 6 : 12)
    // Looking at what did it all the while.
    p.facing = Math.atan2(-y, -x)
    if (this.oof! >= OOF && !up) this.oof = null
  }

  /** Which way to push to keep to the path. Sent somewhere by a click, the player sees to the jumping. */
  private alongPath(dt: number): [number, number] {
    const p = this.player, last = this.path.length === 1, t = this.path[0]
    const dx = t.x - p.x, dy = t.y - p.y, d = Math.hypot(dx, dy)
    this.stuck = Math.hypot(p.vx, p.vy) < 0.4 ? this.stuck + dt : 0
    if (this.stuck > 0.7) { this.stop(); return [0, 0] }
    if (d < (last ? 0.08 : 0.25)) { this.path.shift(); return this.path.length ? this.alongPath(0) : [0, 0] }
    // Caught by the shoulder on a corner, a jump is what helps too.
    if (this.hurdleAhead(p, dx / d, dy / d) || this.ledgeAhead(p, dx / d, dy / d) || this.stuck > 0.15) this.leap()
    const pace = last && this.grounded(p) ? Math.min(1, d * 3 + 0.2) : 1
    return [(dx / d) * pace, (dy / d) * pace]
  }

  private stepActor(a: Actor, dt: number) {
    const t = a.traits, p = this.player
    if (a.mood === 'fallen') { this.climbOut(a, dt); return }
    a.timer -= dt
    a.numb -= dt
    if (this.area.region[tileAt(this.area, a.x, a.y)] === a.region) { a.bx = a.x; a.by = a.y }
    if (!t) {
      a.waits -= dt
      const idle = a.waits <= 0 && this.speech?.of !== a
      if (idle && a.stays === undefined) { this.stroll(a, dt, 1.5); return }
      // Spoken to, or about to be, they stop and turn to the player.
      this.drive(a, 0, 0, dt, 10)
      a.facing += turnTo(a.facing, idle ? a.stays! : Math.atan2(p.y - a.y, p.x - a.x)) * (1 - Math.exp(-10 * dt))
      return
    }
    const toPlayer = Math.hypot(p.x - a.x, p.y - a.y)
    if (t.behavior === 'guard') {
      if (toPlayer < t.sight) a.facing += turnTo(a.facing, Math.atan2(p.y - a.y, p.x - a.x)) * (1 - Math.exp(-6 * dt))
      return
    }
    if (a.stun > 0) { a.stun -= dt; a.best = Infinity; a.vain = 0; this.drive(a, 0, 0, dt, 8); if (t.behavior === 'flee') { a.nerve -= dt; this.touch(a, toPlayer) } return }
    if (a.fedUp) { a.fedUp = false; this.quit(a, SULK) }
    if (['flee', 'peek', 'trip', 'squeeze'].includes(a.mood)) a.nerve -= dt
    // Couriers run from the player whatever the player has just been through.
    const flees = t.behavior === 'flee', spared = !flees && (this.shield > 0 || this.away)
    const wary = this.grace <= 0 && p.mood !== 'fallen' && !spared
    if (spared && (a.mood === 'chase' || a.mood === 'notice' || a.mood === 'fume')) { a.mood = 'home'; a.timer = 2 }
    if (this.away && !flees && a.mood !== 'hidden' && a.mood !== 'bolt' && a.mood !== 'squeeze' && this.keepOff(a, toPlayer, dt)) return
    if (!['chase', 'flee', 'peek', 'trip', 'bolt', 'squeeze'].includes(a.mood)) a.running = Math.max(0, a.running - dt * 1.5)

    switch (a.mood) {
      case 'hidden':
        // A slight stir in the leaves, from close by, is all the warning there is.
        if (toPlayer < 4.4 && a.timer < 0) { a.timer = 1.6 + this.random() * 2.2; this.happen('rustle', a) }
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
        if (a.timer < 0) { a.mood = t.behavior === 'flee' ? 'flee' : 'chase'; a.timer = 1.2 + this.random() * 1.2; a.gait = 'press'; a.gaitPace = a.gaitGoal = 1; a.gaitLeft = 0.5 }
        return
      case 'chase': {
        if (toPlayer > (t.behavior === 'ambush' ? 14 : 10)) { a.mood = 'home'; a.timer = 5; return }
        // So far from home, or over the border, it thinks better of it, even hard on their heels.
        if (this.fromHome(a) > TETHER.far || this.abroad(a) > TETHER.abroad) { this.quit(a, 4); return }
        if (this.touch(a, toPlayer)) return
        // Coming no nearer to someone who isn't even moving, it gives up trying, though not gladly.
        // How near is by the way it means to go, as going round something leads away at first.
        const left = this.wayLeft(a), round = a.route.length > 0, turned = round && !a.round
        a.round = round
        if (this.astir || left < a.best - 0.15 || turned) { a.best = left; a.vain = 0 }
        else if ((a.vain += dt) > PATIENCE && this.grounded(a)) { a.mood = 'fume'; a.antic = 'glare'; a.timer = ANTICS.glare; this.happen('fume', a); return }
        if (t.behavior === 'ambush' && !this.grounded(a)) this.spring(a, dt)
        else {
          if (t.behavior === 'roam') this.vary(a, toPlayer, dt)
          const [x, y] = this.pursue(a, dt)
          this.run(a, x, y, dt)
        }
        return
      }
      case 'fume':
        if (this.astir || toPlayer > 14) { a.mood = 'chase'; a.best = Infinity; a.vain = 0; return }
        if (this.touch(a, toPlayer)) return
        this.fume(a, dt)
        return
      case 'flee': {
        if (this.touch(a, toPlayer)) return
        if (a.nerve < 0) { a.mood = 'bolt'; a.timer = 6; this.happen('bolt', a); return }
        if (this.cornered(a, toPlayer) && this.squeeze(a)) return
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
          if (t.behavior === 'flee') this.notice = `The ${a.name} got away.`
          this.remove(a)
          return
        }
        if (this.cornered(a, toPlayer) && this.squeeze(a)) return
        const [x, y] = this.wayOut(a, p)
        this.run(a, x, y, dt)
        return
      }
      case 'squeeze':
        if (this.touch(a, toPlayer)) return
        this.wriggle(a, dt)
        return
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
    if (wary && toPlayer < t.sight && (a.mood === 'idle' || a.timer < 0) && t.behavior !== 'ambush' && (flees || (a.numb <= 0 && this.fromHome(a) < TETHER.near && this.abroad(a) < 1))) {
      a.mood = 'notice'
      a.timer = t.behavior === 'flee' ? 0.25 : 0.45
      this.happen('notice', a)
      return
    }
    if (t.still && a.mood === 'idle') this.drive(a, 0, 0, dt, 10)
    else this.stroll(a, dt, 1.6)
  }

  private fromHome(a: Actor): number { return Math.hypot(a.hx - a.x, a.hy - a.y) }

  /** How far it has come from the border of its own land, or 0 within it. */
  private abroad(a: Actor): number { return Math.hypot(a.bx - a.x, a.by - a.y) }

  /** Gives up on the player, and turns for home. */
  private quit(a: Actor, sulks: number) {
    a.mood = 'home'
    a.timer = 5
    a.numb = Math.max(a.numb, sulks)
    a.route = []
    this.happen('quit', a)
  }

  /** Which way to go after the player: straight at them, or round whatever is between. */
  private pursue(a: Actor, dt: number): [number, number] {
    const p = this.player, { w } = this.area
    if ((a.replan -= dt) < 0) {
      a.replan = 0.4 + this.random() * 0.15
      a.route = []
      if (!this.wayClear(a, p.x, p.y)) {
        a.route = findTiles(this.area, tileAt(this.area, a.x, a.y), tileAt(this.area, p.x, p.y), {
          enter: (k, from) => (this.shut(a, k) || (this.barred(a, k) && !a.traits!.jumps) ? Infinity : this.area.hurdle[k] ? 2 : groundAt(this.area, k % w, (k / w) | 0) > groundAt(this.area, from % w, (from / w) | 0) ? 1.4 : 1),
          diagonal: true, least: 1, limit: 1500,
        }).slice(1).map(k => ({ x: (k % w) + 0.5, y: ((k / w) | 0) + 0.5 }))
        // As far along it as can be gone to straight.
        let n = Math.min(a.route.length, 8) - 1
        while (n > 0 && !this.wayClear(a, a.route[n].x, a.route[n].y)) n--
        if (n > 0) a.route.splice(0, n)
      }
    }
    while (a.route.length && Math.hypot(a.route[0].x - a.x, a.route[0].y - a.y) < 0.35) a.route.shift()
    const to = a.route[0] ?? p
    return [to.x - a.x, to.y - a.y]
  }

  /** How far a mob still has to go to the player: along the way it has found, and straight on from its end. */
  private wayLeft(a: Actor): number {
    let { x, y } = a, d = 0
    for (const to of [...a.route, this.player]) { d += Math.hypot(to.x - x, to.y - y); x = to.x; y = to.y }
    return d
  }

  /** Whether a mob could go straight to a point, its shoulders included. */
  private wayClear(a: Actor, x: number, y: number): boolean {
    const dx = x - a.x, dy = y - a.y, d = Math.hypot(dx, dy) || 1, r = 0.3
    for (let s = 0.4; s < d; s += 0.4) for (const u of [-r, r]) {
      const k = tileAt(this.area, a.x + (dx / d) * s - (dy / d) * u, a.y + (dy / d) * s + (dx / d) * u)
      if (this.shut(a, k) || (this.barred(a, k) && !a.traits!.jumps)) return false
    }
    return true
  }

  /** Changes how it runs as the chase goes on. */
  private vary(a: Actor, gap: number, dt: number) {
    if ((a.gaitLeft -= dt) < 0) {
      const was = a.gait
      a.gait = nextGait(was, gap, this.random)
      const { pace, time } = GAITS[a.gait]
      a.gaitGoal = pace[0] + this.random() * (pace[1] - pace[0])
      a.gaitLeft = time[0] + this.random() * (time[1] - time[0])
      if (a.gait === 'surge') this.happen('surge', a)
    }
    a.gaitPace += (a.gaitGoal - a.gaitPace) * (1 - Math.exp(-7 * dt))
  }

  /** Whether the player is moving at all. */
  private get astir(): boolean { const p = this.player; return Math.hypot(p.vx, p.vy) > 0.3 || !this.grounded(p) }

  /** Vents on the spot, one antic after another and never the same twice running. */
  private fume(a: Actor, dt: number) {
    const p = this.player
    if (a.timer < 0 && this.grounded(a)) {
      const next = (Object.keys(ANTICS) as Antic[]).filter(k => k !== a.antic && k !== a.anticWas)
      a.anticWas = a.antic
      a.antic = next[Math.floor(this.random() * next.length)]
      a.timer = ANTICS[a.antic]
      if (a.antic === 'turn') this.happen('fume', a)
    }
    if (a.antic === 'hop' && a.timer > 0.2 && this.grounded(a)) a.vz = 3.1 + this.random() * 1.4
    if (a.antic === 'stamp') {
      const beat = Math.floor(a.timer / 0.15)
      if (beat !== Math.floor((a.timer + dt) / 0.15)) this.happen('stamp', a)
    }
    this.drive(a, 0, 0, dt, 12)
    // In a huff it turns its back, but can't help looking round again.
    const at = Math.atan2(p.y - a.y, p.x - a.x) + (a.antic === 'turn' && a.timer > 0.25 ? Math.PI : 0)
    a.facing += turnTo(a.facing, at) * (1 - Math.exp(-14 * dt))
  }

  /** Gives a wide berth to a player who may not be there at all: backs off from close by, and turns aside from coming close. Says whether it had to back off. */
  private keepOff(a: Actor, toPlayer: number, dt: number): boolean {
    if (toPlayer > BERTH + 1) return false
    const p = this.player
    if (toPlayer < BERTH) {
      const [x, y] = this.wayOut(a, p)
      this.drive(a, x * 2.4, y * 2.4, dt, 9)
      return true
    }
    if (a.mood !== 'idle' || (a.tx - a.x) * (p.x - a.x) + (a.ty - a.y) * (p.y - a.y) > 0) {
      const out = Math.atan2(a.y - p.y, a.x - p.x) + (this.random() - 0.5) * 1.6
      a.mood = 'idle'
      a.timer = 1.5 + this.random() * 2.5
      a.tx = a.x + Math.cos(out) * 2
      a.ty = a.y + Math.sin(out) * 2
    }
    return false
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
    if (this.grace > 0 || this.away || (this.shield > 0 && a.traits!.behavior !== 'flee') || toPlayer > 0.36 + a.size * 0.26 || Math.abs(this.lift(a) - this.lift(this.player)) > HOLD) return false
    const b = a.traits!.behavior
    // It has just been met, and is on its way.
    if (b !== 'flee' && (a.mood === 'bolt' || a.mood === 'squeeze')) return false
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
      gait: a.mood === 'chase' && t.behavior === 'roam' ? a.gaitPace : 1, footing: this.footing(a), running: a.running, onHomeGround: this.area.region[tileAt(this.area, a.x, a.y)] === a.region,
      strayed: a.mood === 'chase' && t.behavior === 'roam' ? strayedBy(this.fromHome(a), this.abroad(a)) : null,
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
    this.drive(a, x * pace, y * pace, dt, t.grip)
  }

  private open(a: Actor, angle: number, far: number, leaps = !!a.traits?.jumps): boolean {
    const x = a.x + Math.cos(angle) * far, y = a.y + Math.sin(angle) * far
    if (x < 1 || y < 1 || x > this.area.w - 1 || y > this.area.h - 1) return false
    const k = tileAt(this.area, x, y)
    // The player is led round a stone as round a tree, unless they jump it.
    return !this.shut(a, k) && (!this.barred(a, k) || (leaps && !(a === this.player && this.area.hurdle[k] === Hurdle.Low)))
  }

  /** Whether a tile can't be gone onto at all, and whether something on it has to be jumped. For the player, water is neither. */
  private shut(a: Actor, k: number): boolean { const b = this.area.blocked[k]; return b === SOLID || (b === WATER && a !== this.player) || (b === GROWTH && a.mood !== 'squeeze') }
  /** Whether the player is close and every way that leads away from them is shut within a step or two. */
  private cornered(a: Actor, toPlayer: number): boolean {
    if (toPlayer > 4.5 || !this.grounded(a)) return false
    const away = Math.atan2(a.y - this.player.y, a.x - this.player.x)
    return ![0, 0.4, -0.4, 0.8, -0.8].some(off => [0.5, 1, 1.5].every(d => this.open(a, away + off, d)))
  }

  /** Looks for a way to force through trees and rocks to open ground beyond, where no one can follow, and starts on it. */
  private squeeze(a: Actor): boolean {
    const p = this.player, { blocked, hurdle, w, h } = this.area, away = Math.atan2(a.y - p.y, a.x - p.x)
    let best = -Infinity
    for (let i = 0; i < 24; i++) {
      const go = (i / 24) * Math.PI * 2, c = Math.cos(go), s = Math.sin(go), lean = Math.cos(turnTo(away, go))
      if (lean < 0) continue
      let through = false, clear = 0
      for (let d = 0.3; d < 8; d += 0.2) {
        const under = [-0.28, 0, 0.28].map(u => ({ x: a.x + c * d - s * u, y: a.y + s * d + c * u }))
        if (under.some(q => q.x < 1 || q.y < 1 || q.x > w - 1 || q.y > h - 1)) break
        const ks = under.map(q => tileAt(this.area, q.x, q.y))
        if (ks.some(k => blocked[k] === SOLID || blocked[k] === WATER || hurdle[k] === Hurdle.Pit)) break
        if (ks.some(k => blocked[k] === GROWTH || hurdle[k])) { through = true; clear = 0; continue }
        if (!through || (clear += 0.2) < 0.6) continue
        const score = lean * 2 - d * 0.22
        if (score > best) { best = score; a.tx = a.x + c * d; a.ty = a.y + s * d }
        break
      }
    }
    if (best === -Infinity) return false
    if (a.mood !== 'squeeze') { a.vain = 0; this.happen('squeeze', a) }
    a.mood = 'squeeze'
    a.timer = 0.9
    return true
  }

  /** Works its way through in lurches, and thinks again if the player has gone round to meet it. */
  private wriggle(a: Actor, dt: number) {
    const dx = a.tx - a.x, dy = a.ty - a.y, d = Math.hypot(dx, dy), in_ = this.area.blocked[tileAt(this.area, a.x, a.y)] === GROWTH
    const was = Math.floor(a.vain / 0.16)
    a.vain += dt
    if (in_ && Math.floor(a.vain / 0.16) !== was) this.happen('wriggle', a)
    if (d < 0.2) {
      // Out of one tight spot and into another, it goes straight on.
      if (this.cornered(a, Math.hypot(this.player.x - a.x, this.player.y - a.y)) && this.squeeze(a)) return
      a.mood = a.nerve < 0 ? 'bolt' : 'flee'
      a.timer = a.nerve < 0 ? 6 : 1.6 + this.random()
      this.happen('phew', a)
      return
    }
    if (a.timer < 0) {
      a.timer = 0.9
      const p = this.player
      if (dx * (p.x - a.x) + dy * (p.y - a.y) > 0 && Math.hypot(p.x - a.x, p.y - a.y) < d + 2) this.squeeze(a)
    }
    if (this.hurdleAhead(a, dx / d, dy / d) && this.grounded(a)) a.vz = LEAP
    const pace = WALK * (in_ ? 0.3 + 0.5 * Math.abs(Math.sin(a.vain * 9)) : 1)
    this.drive(a, (dx / d) * pace, (dy / d) * pace, dt, 14)
  }

  private barred(a: Actor, k: number): boolean { return this.area.hurdle[k] > 0 && !(a === this.player && this.area.hurdle[k] === Hurdle.Pit && this.area.ground[k] === Ground.Bridge) }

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
    const { w, h } = this.area, r = Math.min(0.4, 0.24 * Math.max(1, a.size))
    if (this.tooHigh(a, x, y, r)) return false
    // Over an obstacle already, or high enough to clear one, nothing about it stops anyone.
    let over = a.z > CLEARS
    for (const u of [-r, r])
      for (const v of [-r, r]) {
        const i = Math.floor(x + u), j = Math.floor(y + v)
        if (i < 0 || j < 0 || i >= w || j >= h || this.shut(a, j * w + i)) return false
        if (this.barred(a, j * w + i) && !over) {
          if (!this.touchesHurdle(a, r)) return false
          over = true
        }
      }
    return true
  }

  /** Whether going to a point near by runs into the face of a rise that the feet aren't above. */
  private tooHigh(a: Actor, x: number, y: number, r: number): boolean {
    const top = this.lift(a) + 0.1, high = (u: number, v: number) => (this.over(a, u, v) ? -SINK : groundAt(this.area, u, v) * STEP) > top
    if (high(x, y)) return true
    // Having stepped down off a rise the body still overlaps it, which mustn't hold it there.
    const shoulders = (u: number, v: number, pu: number, pv: number) =>
      high(x + u, y + v) || [-r, r].some(s => high(x + u + pu * s, y + v + pv * s) && !high(a.x + pu * s, a.y + pv * s) && !high(a.x + u + pu * s, a.y + v + pv * s))
    const dx = x - a.x, dy = y - a.y
    return (dx !== 0 && shoulders(Math.sign(dx) * r, 0, 0, 1)) || (dy !== 0 && shoulders(0, Math.sign(dy) * r, 1, 0))
  }

  private touchesHurdle(a: Actor, r: number): boolean {
    const { w } = this.area
    for (const u of [-r, r]) for (const v of [-r, r]) if (this.barred(a, Math.floor(a.y + v) * w + Math.floor(a.x + u))) return true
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
    if (this.over(a)) return -SINK
    const u = this.area.hurdle[tileAt(this.area, a.x, a.y)]
    // A stone holds up only who comes down on the middle of it: at its edge one is over it.
    if (u === Hurdle.Low) return Math.hypot(a.x - Math.floor(a.x) - 0.5, a.y - Math.floor(a.y) - 0.5) < 0.34 ? LEDGE : 0
    return u === Hurdle.AlongX || u === Hurdle.AlongY ? LEDGE : 0
  }

  grounded(a: Actor): boolean { return a.vz <= 0 && a.z <= this.floor(a) + 0.001 }

  private fall(a: Actor, dt: number) {
    const wet = this.over(a), pit = !wet && this.area.hurdle[tileAt(this.area, a.x, a.y)] === Hurdle.Pit
    const floor = this.floor(a), was = a.z
    if (a.vz > 0 || a.z > floor || pit) {
      a.vz -= (a === this.player ? this.heft : GRAVITY) * dt
      a.z += a.vz * dt
      if (wet && was > SURFACE !== a.z > SURFACE) this.happen('splash', a, a.vz < 0 ? -a.vz : 1)
      if (pit && a.z < -0.05) { a.mood = 'fallen'; a.timer = 0.55; this.stopFor(a); this.happen('fall', a); return }
      if (!pit && a.z <= floor) {
        if (a.vz < -3 && !wet) this.happen('land', a)
        a.z = floor
        a.vz = 0
        if (a === this.player) this.heft = GRAVITY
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
  private look(aim?: number) {
    const p = this.player
    const within: Site[] = []
    let near: Site | null = null, best = Infinity
    for (const s of this.area.sites) {
      // A thing can be reached from all round it, and anywhere else only from in front.
      const thing = s.kind === 'thing', d = Math.hypot((thing ? s.x : s.ex) - p.x, (thing ? s.y : s.ey) - p.y)
      const reach = s.reach ?? (thing ? 1.35 : s.kind === 'keep' ? 1.5 : s.kind === 'exit' ? 0.9 : 1)
      if (d < reach) within.push(s)
      if (d < reach && d < best) { near = s; best = d }
    }
    this.near = near
    this.guard = this.actors.find(a => a.traits?.behavior === 'guard' && Math.hypot(a.x - p.x, a.y - p.y) < 1.2 + a.size * 0.3) ?? null
    this.target = null
    if (this.calm) {
      // In front is where the player points, or failing that where they face.
      const before = (at: number | undefined): Interest | null => {
        if (at === undefined) return null
        let found: Interest | null = null, least = Infinity
        for (const o of [...this.actors.filter(a => a.lines.length), ...within]) {
          const d = Math.hypot(o.x - p.x, o.y - p.y), off = Math.abs(turnTo(at, Math.atan2(o.y - p.y, o.x - p.x)))
          if ((isActor(o) && d > TALK) || off > 1.2) continue
          if (d + off < least) { found = o; least = d + off }
        }
        return found
      }
      this.target = before(aim) ?? before(p.facing)
      const to = this.errand
      if (to && (isActor(to) ? Math.hypot(to.x - p.x, to.y - p.y) < TALK : !this.path.length && within.includes(to))) {
        this.stop()
        this.reachOut(undefined, to)
        // They stay turned to it, so that it is what is in front from then on.
        p.facing = this.reachedTo
        return
      }
    }
    if (near?.kind === 'exit' && p.y > this.area.h - 1) this.leave()
    else if (this.errand && (this.errand === this.guard || (!this.path.length && this.errand === near))) { this.stop(); this.enter() }
    else if (!this.path.length) this.errand = null
  }
}

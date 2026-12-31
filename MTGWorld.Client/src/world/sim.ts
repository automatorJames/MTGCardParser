import { type Area, REGIONS, type Site, tileAt } from './area.ts'
import { begun } from './season.ts'
import { dawnsBy, hourAt } from './day.ts'
import { heldBy } from './guardians/index.ts'
import { raiseHome } from './map/home.ts'
import { nookSpots } from './nooks/lay.ts'
import type { Behavior } from './mobs.ts'
import { makeOverworld } from './overworld.ts'
import type { Point } from './path.ts'
import { rng } from './rng.ts'
import { type Grade, shopGrades } from './shop.ts'
import { type Actor, AGAIN, BARE, type Encounter, GRAVITY, type Happening, type Interest, isActor, type Kit, type Knack, NO_KNACK, REACH_TIME, type Scene, SLASH, type Speech, type Steer, SURFACE, turnTo, type Want } from './sim/types.ts'
import { grounded, over } from './sim/body.ts'
import { airborne, jump, leap, stepPlayer, stir, stop, teleport, visit, walkTo } from './sim/walk.ts'
import { act, ambusher, pressed, sweep, swing, threatened } from './sim/blow.ts'
import { stepActor } from './sim/pursuit.ts'
import { enterTown } from './places/town.ts'
import type { Plan } from './rooms/plan.ts'
import { enter, goInside, leave, look, within } from './sim/places.ts'
import { makeSystems } from './systems/index.ts'
import type { System } from './systems/system.ts'
import { dismiss, settle, skip } from './sim/meeting.ts'
import { noStall } from './sim/round.ts'
import { actor, flood, populate, release, spawn, putAt } from './sim/people.ts'
import { recall, recalled, resume, settled, type Snapshot, snapshot } from './sim/snapshot.ts'

export type { Snapshot }
export { settled }
export * from './sim/types.ts'

// Everything that lives and moves, with no idea of how it is drawn.
// The state is here, and what is done with it is in the files under sim/.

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
  /** Something for the player to watch, while which they can do nothing else. Whoever sets it takes it away again. */
  scene: Scene | null = null
  /** The way the player has been sent, if they have been, and what they are to enter or challenge at the end of it. */
  path: Point[] = []
  errand: Interest | null = null
  stuck = 0
  /** Where the player was a moment ago on a walk they were sent on. */
  passing = { x: 0, y: 0 }
  /** Where they stand wedged into something solid, and for how long they have. */
  readonly wedge = { x: 0, y: 0, for: 0 }
  /** What holds the player up who is led by the cursor, and the way round it. */
  readonly stall = noStall()
  /** Something to tell the player, which whoever shows it takes away. */
  notice: string | null = null
  /** What has happened since whoever draws the world last looked, which it empties. */
  happenings: Happening[] = []
  /** And what they have come by or asked for, likewise. */
  wants: Want[] = []
  time = 0
  get hour(): number { return this.held ?? hourAt(this.time) }
  /** The hour at which the day is held, if it is, by whoever is looking at the game: time goes by all the same. */
  held: number | null = null
  /** Changes whenever the player steps into another area, so a renderer knows to load it. */
  version = 0
  /** Seconds since the player last swung. */
  sinceSwing = 9
  /** Seconds since the player last held out a hand, and which way. */
  sinceReach = 9
  reachedTo = 0
  /** What the player does with their legs in this jump, if it takes them over something: 1 kicks them up behind, 2 clicks the heels. */
  trick: 0 | 1 | 2 = 0
  passed = false
  /** In a town, what is in front of the player and within reach. */
  target: Interest | null = null
  speech: Speech | null = null
  /** The way in to where the player is, from the overworld on: each area left behind, who is in it, and by which of its sites they left it. */
  readonly trail: { area: Area; actors: Actor[]; by: Site }[] = []
  /** The insides they have been in, by where those are (where), as they left them; and those whose chests stand open, and whose have given up what was in them. */
  readonly insides = new Map<string, { plan: Plan; area: Area; actors: Actor[] | null }>()
  readonly opened = new Set<string>()
  readonly emptied = new Set<string>()
  /** Whom they have beaten of those who are one of a kind (Actor.post). */
  readonly beaten = new Set<string>()
  /** The one of a kind they were up against when the game was last left, if they were. */
  against: string | null = null
  /** What is remembered of insides they haven't been back to since. */
  past: Record<string, unknown> = {}
  /** The latest set that is out, by its place in the order of them all (SET_NAMES in mobs.ts). */
  released: number
  /** How things stand with the sets, which goes for who roams. */
  season = begun()
  /** Where the player began. */
  readonly home: { x: number; y: number }
  /** The house of the player's parents, where a new game begins (systems/first.ts): it is always there, and theirs to go to. */
  readonly house: Site | null
  /** How many times the sun has come up. */
  day = 0
  /** A flight through the air that isn't the player's idea, and seconds left of being black with soot after it. */
  blown: { x: number; y: number; t: number; to: { x: number; y: number } } | null = null
  soot = 0
  /** How many of its lines each thing has had read. */
  readonly told = new Map<Site, number>()
  /** The way the player was going as they jumped off a path, until they land. */
  coast: { x: number; y: number } | null = null
  /** Which way the blow went, and whom it has already struck. */
  swungAt = 0
  readonly struck = new Map<number, number>()
  /** Which way round the blow goes: 1 is clockwise, as seen from above, and -1 back again; and within how many seconds another has to follow to go back. */
  sweepWay: 1 | -1 = 1
  /** How many have followed in time upon the first, and how many there have been in all. */
  streak = 0
  blows = 0
  readonly hitBy = new Map<number, number>()
  measure = 0.7
  /** Seconds since the first of a run of blows, each cutting short the one before. */
  sinceFirst = 9
  /** The last way the player was led before the blow, which they keep to while it lasts; and whether the blow keeps to its mark, as a parry does. */
  course: Steer = { x: 0, y: 0 }
  steady = false
  /** How far off a thing is sure to be out of sight. */
  horizon = 15
  /** How steeply the world is seen, as rise over run, so that what looks struck is struck. */
  slope = 0.84
  mobs: Actor[] = []
  /** How good a shop each town has. */
  readonly shops: Map<number, Grade>
  grace = 2
  /** Seconds left, after a meeting, in which nothing can touch the player or goes after them; and whether they have stood still ever since that meeting, when nothing comes near them for as long as that lasts. */
  shield = 0
  away = false
  /** What a small one's talent does for the player's legs just now. */
  knack: Readonly<Knack> = NO_KNACK
  /** What their equipment does for them. */
  kit: Readonly<Kit> = BARE
  /** Whether the jump the player is in began in water, which is no way to get along faster. */
  soaked = false
  /** How long the player's jump is to last, given how long it would, for whoever has a reason to stretch it a little; and whether there is something to clear, when it mustn't be less, or it is to last for two. */
  airs: ((natural: number, clearing: boolean, atOnce: boolean, twice?: boolean) => number) | null = null
  /** How long the jump is to last if it is a long one (sim/flight.ts), or 0; how fast a jump carries, beside a walk; and whether the player is in the air because they jumped, and didn't merely step off an edge. */
  span = 0
  carry = 1.05
  leapt = false
  /** Whether another jump is to follow as soon as the player is down; whether they have had their one try at asking for it in this jump; how long they have been down; and how many jumps have followed one another so far. */
  again = false
  tried = false
  down = 9
  aloft = 0
  chain = 0
  /** Whether the jump is the player's own idea, and not a clicked walk's; and seconds since it came to grief on something too big, or null. */
  bold = false
  oof: number | null = null
  bounced = { x: 0, y: 0 }
  heft = GRAVITY
  /** The mobs that have been sent away, if they have. */
  banished: Actor[] | null = null
  freeze = 0
  reached: Uint8Array = new Uint8Array(0)
  nextId = 0
  readonly random = rng(99)

  /** Without from it is a new game, and with it one gone on with. */
  constructor(seed: number, color: number, world = makeOverworld(seed), { released = 0, from, fours = [], figure = 0 }: { released?: number; /** What the player looks like (art/characters.ts, MAN and WOMAN). */ figure?: number; from?: Snapshot | null; /** Season.fours. */ fours?: readonly number[] } = {}) {
    this.color = color
    this.world = world
    this.area = this.world
    const keep = this.world.sites.find(s => s.kind === 'keep' && s.region === color)!
    const home = this.world.sites
      .filter(s => s.kind === 'town' && s.region === color)
      .sort((a, b) => Math.hypot(a.x - keep.x, a.y - keep.y) - Math.hypot(b.x - keep.x, b.y - keep.y))[0] ?? keep
    this.player = actor(this, 'hero', color, 'You', null, home.ex, home.ey + 0.9)
    this.player.facing = Math.PI / 2
    this.player.variant = figure
    this.shops = shopGrades(world, home)
    this.home = { x: this.player.x, y: this.player.y }
    this.house = home.kind === 'town' ? raiseHome(world, home, () => nookSpots(world, flood(this))) : null
    this.released = released
    if (from) recall(this, from)
    this.day = dawnsBy(this.time)
    this.season = { ...this.season, fours, ...(from?.systems?.seasons as { since: number } | undefined) }
    populate(this)
    this.actors = this.mobs
    for (const s of this.systems) if (from?.systems?.[s.name] !== undefined) recalled(s.name, () => s.load?.(this, from.systems[s.name]))
    if (from) resume(this, from)
    for (const s of this.systems) s.begin?.(this)
  }

  /** Sends every mob in the overworld away, or has them back where they were. Those who hold the passes stay, or there would be no getting through, and so do those a new game begins with. */
  peace(on: boolean) {
    if (on === !!this.banished) return
    if (on) { const stay = this.mobs.filter(a => heldBy(a.post) || a.post?.startsWith('first/')); this.banished = this.mobs.splice(0).filter(a => !stay.includes(a)); this.mobs.push(...stay) }
    else { this.mobs.unshift(...this.banished!); this.banished = null; this.grace = Math.max(this.grace, 1.5) }
  }

  get regionHere(): number {
    return this.area.region[tileAt(this.area, this.player.x, this.player.y)]
  }

  /** Whether the player is among friends, where no blade is drawn. */
  get calm(): boolean { return this.area.kind === 'town' || this.area.kind === 'room' }

  /** The town the player is in, or in a house of, or null. */
  get town(): Site | null { return this.trail.findLast(t => t.by.kind === 'town')?.by ?? null }

  /** Where the player is, as it is remembered: the kinds and numbers of the sites that lead there, as in town/12/door/3, or nothing in the overworld. */
  get where(): string { return this.trail.reduce((way, t) => within(way, t.by), '') }

  get placeName(): string {
    return this.area.kind !== 'world' ? this.area.name : REGIONS[this.regionHere]
  }

  /** Whether the chest in the room the player is in stands open. Once opened it stays open, and what was in it is the player's. (In older games one could shut it again, but not fill it.) */
  get chestOpen(): boolean { return this.opened.has(this.where) || this.emptied.has(this.where) }

  get tumbling(): number { return this.blown ? Math.max(0.001, this.blown.t) : 0 }

  /** The two sit down to a duel, and the world waits for them. */
  duel() { if (this.encounter) this.encounter.dueling = true }

  happen(kind: Happening['kind'], actor: Actor, force = 0) {
    this.note({ kind, x: actor.x, y: actor.y, region: actor.region, actor, force })
  }

  /** As much, but of a thing and not of anyone. */
  happenAt(kind: Happening['kind'], s: { x: number; y: number; region: number }, force = 0) { this.note({ kind, x: s.x, y: s.y, region: s.region, actor: this.player, force }) }

  private note(h: Happening) {
    this.happenings.push(h)
    if (this.happenings.length > 60) this.happenings.shift()
    for (const s of this.systems) s.happened?.(this, h)
  }

  /** What goes on in the world by itself (systems/), and one of them by its name. */
  readonly systems = makeSystems()
  system<T extends System = System>(name: string): T { return this.systems.find(s => s.name === name) as T }

  step(dt: number, steer: Steer) {
    if (this.encounter) {
      if (!this.encounter.dueling && (this.encounter.left -= dt) <= 0) dismiss(this)
      return
    }
    if (this.freeze > 0) { this.freeze -= dt; return }
    if (this.scene) steer = { x: 0, y: 0, released: true }
    this.time += dt
    this.grace -= dt
    this.shield = Math.max(0, this.shield - dt)
    if (Math.hypot(steer.x, steer.y) > 0.05 || this.path.length) stir(this)
    this.sinceSwing += dt
    this.sinceFirst += dt
    this.sinceReach += dt
    this.soot = Math.max(0, this.soot - dt)
    // While a blow lasts, pointing elsewhere turns the blow and not the walk, which goes on as it was. In a run of them that is so of the first alone, or whoever kept on striking could never turn.
    const striking = this.sinceSwing < SLASH.time, reaching = this.sinceReach < REACH_TIME, busy = this.sinceFirst < SLASH.time || reaching
    if (!busy || steer.released) this.course = steer
    stepPlayer(this, dt, busy && Math.hypot(this.course.x, this.course.y) > 0.05 ? this.course : steer)
    if (airborne(this)) { this.down = 0; this.aloft += dt }
    else {
      if (this.again && grounded(this, this.player)) this.bold = leap(this, true)
      this.again = false
      // Down for too long, the row of jumps is over.
      if ((this.down += dt) >= AGAIN.late) this.chain = 0
    }
    if (striking) {
      if (steer.aim !== undefined && !this.steady) {
        const turn = turnTo(this.swungAt, steer.aim), most = SLASH.turn * dt
        this.swungAt += Math.max(-most, Math.min(most, turn))
      }
      this.player.facing = this.swungAt
    } else if (reaching) this.player.facing = this.reachedTo
    sweep(this)
    if (dawnsBy(this.time) > this.day) { this.day = dawnsBy(this.time); for (const s of this.systems) s.dawn?.(this, this.day) }
    for (const s of this.systems) s.step?.(this, dt)
    if (this.speech && ((this.speech.left -= dt) <= 0 || Math.hypot(this.speech.of.x - this.player.x, this.speech.of.y - this.player.y) > ((!isActor(this.speech.of) && this.speech.of.reach) || 0) + 4.5)) this.speech = null
    for (const a of [...this.actors]) {
      // Far out of sight, whoever is only passing the time can do without.
      if (a.mood === 'idle' && Math.abs(a.x - this.player.x) + Math.abs(a.y - this.player.y) > 70) continue
      stepActor(this, a, dt)
      if (this.encounter) return
    }
    look(this, steer.aim)
  }

  /** Whether what is being said is part of a talk, which a click anywhere goes on with: the first minutes, a guardian who has been beaten. */
  get talking(): boolean { return !!this.speech && this.systems.some(s => s.talking?.(this)) }
  /** Goes on with it, without waiting until it could have been read. */
  hear() { const on = this.systems.filter(s => s.talking?.(this)); this.speech = null; for (const s of on) s.hear?.(this) }

  /** Whether the player stands in water. */
  get wading(): boolean { return over(this, this.player) && this.player.z < SURFACE - 0.1 }

  // What others ask of it, each of which is in the file under sim/ that has to do with it.

  /** Puts one mob into the overworld. */
  spawn(behavior: Behavior, x: number, y: number, strength: number, region?: number): Actor { return spawn(this, behavior, x, y, strength, region) }
  /** Sends the player walking to a point; to a place's entrance, and in, if the point is on that place. */
  walkTo(x: number, y: number) { if (!this.scene) walkTo(this, x, y) }
  /** Sends the player to someone or something, to do there whatever is to be done. */
  visit(to: Interest) { if (!this.scene) visit(this, to) }
  /** Calls off a walk they were sent on. */
  stop() { stop(this) }
  jump() { if (!this.scene) jump(this) }
  /** Strikes, or in town holds out a hand. */
  swing(toward?: number) { if (!this.scene) swing(this, toward) }
  /** The one button for doing things. at is whoever or whatever the cursor is over, if that is known. */
  act(toward?: number, at: Interest | null = null) { if (!this.scene) act(this, toward, at) }
  /** Challenges the guard, or enters the site, that the player stands before. */
  enter() { if (!this.scene) enter(this) }
  enterTown(site: Site) { enterTown(this, site) }
  enterHouse(door: Site) { goInside(this, door) }
  /** Goes out of the house, the town or the dungeon the player is in, from wherever in it they are. */
  leave() { if (!this.scene) leave(this) }
  /** Ends a meeting, won or not. */
  dismiss(won = true) { dismiss(this, won) }
  /** Ends a meeting as though it had never been, for whoever is working on the game. */
  skip() { skip(this) }
  /** No duel is waiting any more in a game taken up again: last is how the latest one went. */
  settle(last: { post: string | null; won: boolean | null } | null) { settle(this, last) }
  /** For whoever is working on the game: puts the player down at a spot, or as near it as anyone can stand. */
  teleport(x: number, y: number): boolean { return teleport(this, x, y) }
  /** The ambusher now springing at the player, which can be parried, if there is one. */
  get ambusher(): Actor | null { return ambusher(this) }
  /** What there is to remember of the game as it stands, to go on from with another Sim. */
  snapshot(): Snapshot { return snapshot(this) }
  /** Another set is out, and its creatures with it. */
  release(released: number) { release(this, released) }
  /** For whoever is trying things out: that set is the latest from now on, be it an earlier one, and the roads are full of what is out with it. */
  putAt(released: number) { putAt(this, released) }
  /** Whether there is a mob within reach of a blow. */
  get threatened(): boolean { return threatened(this) }
  /** Whether one of them is after the player. */
  get pressed(): boolean { return pressed(this) }
  grounded(a: Actor): boolean { return grounded(this, a) }
}

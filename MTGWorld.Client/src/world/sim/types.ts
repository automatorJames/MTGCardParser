import type { BeastLook } from '../../art/bestiary.ts'
import type { Site } from '../area.ts'
import type { Gait, Traits } from '../mobs.ts'
import type { Sim } from '../sim.ts'
import type { Point } from '../path.ts'
import type { Grade } from '../shop.ts'

// What the simulation deals in: who and what there is, what happens, and the numbers that others go by too.

export type Look = BeastLook | 'knight' | 'merfolk' | 'wizard' | 'skeleton' | 'goblin' | 'brute' | 'elf' | 'wolf' | 'golem' | 'construct' | 'scarecrow' | 'drifter' | 'courier' | 'villager' | 'hero'
  /** Any other, which is seen to in art/looks. */
  | (string & {})

/** idle: about its own business.  fallen: down a hole, about to be set back. peek and trip: a courier's nerves, while it flees. bolt: it has had enough, and is off for good. */
export type Mood = 'idle' | 'notice' | 'chase' | 'flee' | 'home' | 'hidden' | 'fallen' | 'peek' | 'trip' | 'bolt' | 'fume' | 'squeeze'
/** What a mob does with itself while it fumes. */
export type Antic = 'glare' | 'hop' | 'stamp' | 'huff' | 'turn'
/** How long nothing can touch the player after a meeting. */
export const SHIELD = 2.5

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
  /** For how long it is sure of its feet, having stumbled or not when it last came close. */
  sure?: number
  /** An ambusher's spring: seconds left of gathering itself for it; how hard it is drawn down while in the air, if not like everyone; and how long it still needs to get hold of the player. */
  gather?: number
  heft?: number
  grasp?: number
  /** The way round what lies between it and the player, if anything does, and seconds until it looks again. */
  route: Point[]
  replan: number
  /** Seconds of being chased that a courier has left in it before it bolts. */
  nerve: number
  /** Whether a courier has seen the player and run: from then on it is caught or it is gone, and never goes back to its business. */
  fled?: boolean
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
  /** For how many seconds one that hunts has had no way to a player who is far off. */
  lost?: number
  /** Where it last was more than a step away from, and for how long it has been no further. */
  pin?: { x: number; y: number; long: number }
  antic: Antic
  /** The one before that. */
  anticWas: Antic
  /** Settles the looks of one of the townsfolk; what they have to say, and how much of it they have said. */
  variant: number
  lines: string[]
  said: number
  /** Seconds it will stand and wait for the player, who is on the way to it. */
  waits: number
  /** Which of those who live in the towns it is (talk/who.ts), if it is one of them. */
  soul?: string
  /** For a child at a game in a card shop, which of them it is there (shops/house.ts). */
  kid?: number
  /** Which way it faces while it stays where it is, if it does; and the counter it serves at, which is what one goes to in order to deal with it. */
  stays?: number
  serves?: Site
  /** What it is remembered by, if it is one of a kind and not one of many: once beaten, it is never there again (Sim.beaten). A site's guard goes by its kind and number, as in keep/12. */
  post?: string
  /** Which step of its picture to draw, if not one of its walk: a pose of its own (art/beasts/robbers.ts, POSE). */
  pose?: number
  /** Does its thinking and moving, at every step, in place of what the simulation would have it do (sim/pursuit.ts). */
  mind?: (sim: Sim, me: Actor, dt: number) => void
}

/** What the player comes by or asks for that has to do with cards, which is for others to see to: a card found, so rare, at a place that has only the one, or carried by a courier; or a shop to trade in. */
export type Want = { kind: 'ante'; foe: string; deck: string; strength: number; life: number; /** What they say to it, and the address among the player's own on the server where the duel is begun, if it isn't the usual one. */ says?: string; by?: string; /** Whom of the one of a kind it is with (Actor.post). */ place?: string } | { kind: 'found'; rarity: number; place: string | null; /** Out of which chest (Sim.where), if it was in one. */ chest?: string } | { kind: 'trade'; shop: number; grade: Grade; name: string; keeper: string; says: string; land?: number; look?: string }
  /** To open one of the screens (ui/screens), by its name, with whatever that screen wants to know. The world waits until it is closed. */
  | { kind: 'open'; screen: string; with?: unknown }
  /** To do something else that is for the page or the game's server, by its name (ui/asks). */
  | { kind: 'ask'; ask: string; with?: unknown }

/** Something the player can go up to and do something with. */
export type Interest = Site | Actor
export const isActor = (o: Interest): o is Actor => 'mood' in o

/** What someone is saying, or what the player sees in a thing, for as long as it takes to read. */
export interface Speech { of: Interest; text: string; left: number }

/** A meeting. It is over in a moment, by itself, unless whoever shows the world has the two sit down to a duel: then it lasts until that is settled. */
export interface Encounter { foe: Actor; how: 'caught' | 'ambush' | 'challenge' | 'loot'; left: number; dueling?: boolean }
export const MEETING = 0.5

/** What the player is made to watch, standing still: where to look, so high over the ground, and from how near, where 1 is as always. */
export interface Scene { x: number; y: number; up: number; near: number }

/** Something that happened in a moment, for whoever draws the world to make a show of. A new kind needs only be used: see render/shows and sound/noises for what is seen and heard of it. */
export interface Happening { kind: 'swing' | 'hit' | 'block' | 'pop' | 'ambush' | 'stumble' | 'land' | 'jump' | 'fall' | 'rustle' | 'trip' | 'parry' | 'die' | 'bolt' | 'escape' | 'splash' | 'stamp' | 'fume' | 'squeeze' | 'wriggle' | 'phew' | 'chest' | 'shut' | 'purr' | 'notice' | 'surge' | 'kindle' | 'lit' | 'gate' | 'smash' | 'jingle' | 'snore' | 'whistle' | 'hush' | 'ah' | 'sneeze' | 'tame' | 'clear' | 'quit' | 'oof' | (string & {}); x: number; y: number; region: number; actor: Actor; /** How hard, for a splash. */ force: number }

export const WALK = 4.4
export const GRAVITY = 21.7
export const LEAP = 6.1
/** How long the player is about it when they have tried: thrown back, sat there, and up again. */
export const OOF = 1.05
/** How high the top of a low obstacle is, to stand on. */
export const LEDGE = 0.4
/** For how long before the player comes down a jump may already be asked for, to follow at once; for how long after, one still counts as following; and for how long after taking off a press is only the finger bouncing. */
export const AGAIN = { early: 0.16, late: 0.2, bounce: 0.12 }
/** How many jumps have to follow one another in time before the last sounds as high as they go; from there on the tune is played hard (sound/hard.ts). */
export const ROW = 5
/** How long the player holds out a hand. */
export const REACH_TIME = 0.4
/** How high one level of ground is, in tiles. */
export const STEP = 0.5
/** How high water stands over its bed, how far below that bed's top the feet sink, which makes it waist-deep, and how fast one wades. */
export const SURFACE = 0.6 * STEP
export const SINK = 0.3, WADE = 0.5
/** How fast one gets along among trees that make way. */
export const BRUSH = 0.6
/** What the one along with the player does for their legs (systems/talents.ts): how fast they go in water, and on a road; the trees that let them through, a byte to a tile; whether they needn't jump a rise; and from how much of the usual distance they are noticed. */
export interface Knack { wade: number; road: number; woods: Uint8Array | null; climbs: boolean; seen: number }
export const NO_KNACK: Readonly<Knack> = { wade: WADE, road: 1, woods: null, climbs: false, seen: 1 }
/** What the player's equipment does for them on foot (systems/gear.ts): how much faster they go in the open, and on a road; how fast in water at least; from how much of the usual distance they are noticed; how much further their light and their map reach; how many seconds longer they are left alone after a duel; and how much longer whoever they strike is stunned. */
export interface Kit { pace: number; road: number; wade: number; seen: number; light: number; chart: number; calm: number; stun: number }
export const BARE: Readonly<Kit> = { pace: 1, road: 1, wade: 0, seen: 1, light: 1, chart: 1, calm: 0, stun: 1 }
/** A blow, which is drawn just as it strikes: how far it reaches, how wide to each side, how high; how long the slash takes to open, in how many jumps, and how long it lasts in all; and how fast it can be swung about meanwhile, in radians a second. */
export const SLASH = { reach: 1.43, inner: 0.4, half: 1.3, up: 0.6, open: 0.16, frames: 4, time: 0.4, turn: 30 }
/** How many of its jumps the slash has opened by, from 1 to all of them, or 0 when the blow is over. */
export const slashFrame = (since: number): number => (since >= SLASH.time ? 0 : Math.min(SLASH.frames, Math.floor((since / SLASH.open) * SLASH.frames) + 1))
/** How far round a slash reaches that has opened so much, from -half to half. */
export const sweptTo = (frame: number): number => -SLASH.half + (frame / SLASH.frames) * SLASH.half * 2
/** How long a courier takes over a fall, of which the last part is getting up. */
export const TRIP = 1.15

export interface Steer {
  /** The direction the player is pushing, in the world, with length up to 1. */
  x: number
  y: number
  /** Whether they have let go altogether, rather than having the cursor close by. */
  released?: boolean
  /** The spot they are led to, if it is known: how far they are meant to go, should something be in the way (sim/round.ts). */
  to?: Point
  /** Which way they point, which is where a blow goes for as long as it lasts. */
  aim?: number
}

export const turnTo = (from: number, to: number) => Math.atan2(Math.sin(to - from), Math.cos(to - from))

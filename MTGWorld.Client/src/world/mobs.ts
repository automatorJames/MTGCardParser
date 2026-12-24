import type { Look } from './sim.ts'
import { COLORS, isNeutral } from './area.ts'
import { pick, type Rng } from './rng.ts'

// What mobs are like, as data. Nothing here moves anything: the simulation reads these numbers and acts on them, so a
// new kind of mob, or a new reason for one to be fast or big, is a change to this file alone.

/**
 * roam: wanders, and gives chase to whoever comes near.
 * guard: stands at its post and never leaves it; it fights when challenged.
 * ambush: lies hidden until someone is close, then springs, too fast to get away from; but it can be parried in its leap.
 * flee: carries something worth having, and runs from the player; but it is nervous, and looks back, and trips.
 */
export type Behavior = 'roam' | 'guard' | 'ambush' | 'flee'

export interface Traits {
  behavior: Behavior
  /** How good its deck is and how well it plays it, 1 to 5. */
  strength: number
  /** Its starting life total, which is what makes it big or small. */
  life: number
  /** How large it is drawn and how much room it takes; 1 is the player's size. */
  size: number
  /** Its speed at a run, as a multiple of the player's walk: above 1 it gains on them. */
  pace: number
  /** How well it stands up to a blow: 0 is thrown and stunned in full, 1 isn't moved at all. */
  poise: number
  /** How near the player must come before it notices them, in tiles. */
  sight: number
  /** How many seconds it can run flat out before it tires. */
  wind: number
  /** How good a thing it carries, as a place in LOOT; 0 is nothing. */
  loot: number
  /** Whether it can leap what the player has to jump over. */
  jumps: boolean
}

interface Kind {
  look: Look
  name: string
  /** The slowest and fastest of its kind. */
  pace: [number, number]
  life: [number, number]
  poise: number
  jumps?: boolean
}

/** What a courier may carry, from the commonest to the rarest. The better it is, the faster they run and the surer their feet. */
export const LOOT = [
  { name: '', courier: '', odds: 0, pace: 0, trips: 0 },
  { name: 'common', courier: 'Scurrying Courier', odds: 0.45, pace: 1.03, trips: 0.4 },
  { name: 'uncommon', courier: 'Nimble Courier', odds: 0.3, pace: 1.06, trips: 0.33 },
  { name: 'rare', courier: 'Gilded Courier', odds: 0.18, pace: 1.1, trips: 0.27 },
  { name: 'mythic', courier: 'Fabled Courier', odds: 0.07, pace: 1.15, trips: 0.2 },
] as const

function rollLoot(r: Rng): number {
  let t = r()
  for (let i = 1; i < LOOT.length; i++) if ((t -= LOOT[i].odds) < 0) return i
  return 1
}

/** Who roams each land. White, blue, black, red, green, then the heath, the flats and the works, where strays from anywhere turn up too; and the land with no color. */
const ROAMERS: Kind[][] = [
  [
    { look: 'knight', name: 'Errant Knight', pace: [0.96, 1.12], life: [18, 32], poise: 0.4 },
    { look: 'cleric', name: 'Sun Cleric', pace: [0.9, 1.08], life: [14, 26], poise: 0.1 },
  ],
  [
    { look: 'merfolk', name: 'Merfolk Raider', pace: [0.98, 1.16], life: [14, 24], poise: 0.15 },
    { look: 'wizard', name: 'Tide Mage', pace: [0.88, 1.07], life: [10, 22], poise: 0 },
  ],
  [
    { look: 'skeleton', name: 'Bone Duelist', pace: [0.96, 1.14], life: [10, 20], poise: 0 },
    { look: 'zombie', name: 'Shambler', pace: [0.52, 0.74], life: [20, 40], poise: 0.35 },
  ],
  [
    { look: 'goblin', name: 'Goblin Hothead', pace: [1.04, 1.18], life: [8, 16], poise: 0, jumps: true },
    { look: 'brute', name: 'Crag Brute', pace: [0.66, 0.92], life: [26, 40], poise: 0.6 },
  ],
  [
    { look: 'elf', name: 'Elvish Ranger', pace: [1.0, 1.16], life: [12, 22], poise: 0.1, jumps: true },
    { look: 'wolf', name: 'Dire Wolf', pace: [1.07, 1.2], life: [10, 26], poise: 0.15, jumps: true },
  ],
  [
    { look: 'scarecrow', name: 'Walking Scarecrow', pace: [0.94, 1.14], life: [10, 22], poise: 0 },
    { look: 'drifter', name: 'Moor Drifter', pace: [0.98, 1.14], life: [14, 26], poise: 0.15, jumps: true },
  ],
  [
    { look: 'drifter', name: 'Salt Nomad', pace: [1.0, 1.16], life: [14, 26], poise: 0.15, jumps: true },
    { look: 'golem', name: 'Chalk Golem', pace: [0.9, 1.08], life: [22, 36], poise: 0.65 },
  ],
  [
    { look: 'golem', name: 'Rusted Golem', pace: [0.62, 0.9], life: [26, 40], poise: 0.65 },
    { look: 'golem', name: 'Tin Soldier', pace: [1.0, 1.16], life: [8, 14], poise: 0.1 },
  ],
  [
    { look: 'myr', name: 'Myr Tinker', pace: [1.0, 1.17], life: [8, 16], poise: 0, jumps: true },
    { look: 'construct', name: 'Brass Construct', pace: [0.72, 1.0], life: [22, 38], poise: 0.6 },
  ],
]

const AMBUSHERS: { look: Look; name: string }[] = [
  { look: 'wolf', name: 'Grass Stalker' }, { look: 'merfolk', name: 'Reef Lurker' }, { look: 'skeleton', name: 'Grave Riser' },
  { look: 'goblin', name: 'Rubble Rat' }, { look: 'wolf', name: 'Thicket Fang' },
  { look: 'scarecrow', name: 'Heather Lurker' }, { look: 'drifter', name: 'Salt Creeper' }, { look: 'golem', name: 'Scrap Snapper' },
  { look: 'golem', name: 'Waking Husk' },
]
const GUARDS: { look: Look; name: string }[] = [
  { look: 'knight', name: 'Sunlit Warden' }, { look: 'wizard', name: 'Tidewarden' }, { look: 'skeleton', name: 'Bone Warden' },
  { look: 'brute', name: 'Cinder Warden' }, { look: 'elf', name: 'Rootwarden' },
  { look: 'scarecrow', name: 'Crow Warden' }, { look: 'drifter', name: 'Salt Warden' }, { look: 'golem', name: 'Brass Warden' },
  { look: 'construct', name: 'Silver Warden' },
]

const LEAST_LIFE = 8, MOST_LIFE = 40
export const LEAST_SIZE = 0.75, MOST_SIZE = 1.9
/** Guards all have a great deal of life, and would tower over everything if drawn to it. */
export const GUARD_SIZE = 0.78

/** A bigger life total is a bigger mob: 20 life stands a little taller than the player. */
export function sizeOf(life: number): number {
  const t = Math.max(0, Math.min(1, (life - LEAST_LIFE) / (MOST_LIFE - LEAST_LIFE)))
  return LEAST_SIZE + t * (MOST_SIZE - LEAST_SIZE)
}

export type Rolled = Traits & { look: Look; name: string }

const between = (r: Rng, [lo, hi]: [number, number]) => lo + r() * (hi - lo)

/** Makes one mob of a behaviour, at home in a land, about as hard as asked. */
export function rollMob(behavior: Behavior, region: number, strength: number, r: Rng, loot = 0): Rolled {
  const mob = (t: Partial<Rolled> & Pick<Rolled, 'look' | 'name' | 'life' | 'pace' | 'poise'>): Rolled =>
    ({ behavior, strength, sight: 4.2 + strength * 0.4, wind: 10 + r() * 4, loot: 0, jumps: false, ...t, size: sizeOf(t.life) * (behavior === 'guard' ? GUARD_SIZE : 1) })
  switch (behavior) {
    case 'roam': {
      const k = pick(r, ROAMERS[isNeutral(region) && r() < 0.35 ? Math.floor(r() * COLORS) : region])
      // The strong ones tend to the top of their kind's range of life.
      const lean = Math.min(1, Math.max(0, r() * 0.7 + (strength - 1) * 0.1))
      const life = Math.round(k.life[0] + lean * (k.life[1] - k.life[0]))
      return mob({ look: k.look, name: k.name, life, pace: between(r, k.pace), poise: k.poise, jumps: !!k.jumps })
    }
    case 'guard': return mob({ ...GUARDS[region], strength: Math.max(4, strength), life: Math.round(between(r, [30, 40])), pace: 0, poise: 1, sight: 5 })
    case 'ambush': return mob({ ...AMBUSHERS[region], life: Math.round(between(r, [12, 24])), pace: between(r, [1.95, 2.3]), poise: 1, sight: 2.4, wind: Infinity, jumps: true })
    case 'flee': {
      const carries = loot || rollLoot(r), l = LOOT[carries]
      return mob({ look: 'courier', name: l.courier, life: Math.round(between(r, [8, 12])), pace: l.pace + between(r, [-0.01, 0.01]), poise: 0, sight: 7, wind: between(r, [11, 15]), loot: carries })
    }
  }
}

/**
 * How a mob runs from one moment to the next in a pursuit. It presses on, then surges, then flags, over and over, so that
 * no two chases go alike and none is over until it is over.
 */
export type Gait = 'press' | 'surge' | 'flag'
export const GAITS: Record<Gait, { pace: [number, number]; time: [number, number] }> = {
  press: { pace: [1, 1.14], time: [0.6, 1.3] },
  surge: { pace: [1.35, 1.65], time: [0.7, 1.4] },
  flag: { pace: [0.6, 0.82], time: [0.4, 0.8] },
}

/** What comes after a gait, with the player so far off. */
export function nextGait(was: Gait, gap: number, r: Rng): Gait {
  const t = r()
  // Having got its breath back, it comes on with a will.
  if (was === 'flag') return t < 0.75 ? 'surge' : 'press'
  // It may snatch too soon and stumble, just as it has them.
  if (was === 'surge') return t < (gap < 1.7 ? 0.3 : 0.4) ? 'flag' : 'press'
  return t < (gap > 3 ? 0.7 : 0.55) ? 'surge' : t < 0.8 ? 'flag' : 'press'
}

/** What is so at the moment a mob takes a step. Add to this whatever a new rule needs to know. */
export interface PaceContext {
  /** How the ground suits running: the player gets the same. */
  footing: number
  /** How long it has been at a run, in seconds. */
  running: number
  /** Whether it stands on its own colour of land. */
  onHomeGround: boolean
  /** How it is running just now in a pursuit; 1 is its own pace. */
  gait: number
  /** How far a roamer giving chase has let itself be drawn from its own ground: 0 until it begins to have doubts, 1 where it turns back. */
  strayed: number | null
}

/**
 * How far from where it lives a mob goes at full speed, and where it gives up the chase, however close it is. In between it
 * runs ever slower. spur and drag are what that makes of its pace at the one and at the other. And abroad is how far it will
 * go beyond the border of the land it lives in, which it likes less with every step.
 */
export const TETHER = { near: 18, far: 30, spur: 1.15, drag: 0.6, abroad: 4.5 }
export const strayedBy = (far: number, abroad: number): number => Math.max(0, Math.min(1, Math.max((far - TETHER.near) / (TETHER.far - TETHER.near), abroad / TETHER.abroad)))
/** How many blows it takes before a mob has had enough of the player, and for how many seconds it then leaves them be. */
export const GRIT = [1, 2, 3] as const
export const SULK = 25

type PaceRule = (m: Traits, c: PaceContext) => number

/** Everything that bears on how fast a mob runs. Each rule is a factor, and they are multiplied together. */
export const PACE_RULES: Record<string, PaceRule> = {
  footing: (_, c) => c.footing,
  tired: (m, c) => (c.running > m.wind ? 0.8 : 1),
  gait: (_, c) => c.gait,
  homeGround: (_, c) => (c.onHomeGround ? 1 : 0.94),
  strayed: (_, c) => (c.strayed === null ? 1 : TETHER.spur + (TETHER.drag - TETHER.spur) * c.strayed),
}

/** A mob's speed at a run just now, as a multiple of the player's walk. */
export const runningPace = (m: Traits, c: PaceContext): number =>
  Object.values(PACE_RULES).reduce((pace, rule) => pace * rule(m, c), m.pace)

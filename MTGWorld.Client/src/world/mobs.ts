import type { Look } from './sim.ts'
import { Colorless, COLORS, isNeutral, Works } from './area.ts'
import type { Rng } from './rng.ts'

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
  /** The creature whose deck it plays, or none for one that only runs. */
  deck: string | null
  /** How wide its body is to either side of its middle, seen from the front and from the side, and how tall, in tiles for one of size 1. */
  girth: Girth
  /** How fast it can change its mind about where it is running: the less, the wider it swings in a turn. */
  grip: number
  /** Whether it stands like a stone until it has noticed someone. */
  still: boolean
}

export type Girth = [front: number, side: number, tall: number]
/** What a person takes up. */
export const PERSON: Girth = [0.36, 0.36, 1.6]

/** A mob that is a card. */
export interface Rival {
  look: Look
  name: string
  strength: number
  /** The slowest and fastest of its kind. */
  pace: [number, number]
  life: [number, number]
  poise: number
  jumps?: boolean
  girth: Girth
  wind?: number
  grip?: number
  still?: boolean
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

/**
 * Who roams each land: five to a color, and five of no color, each a creature of Alpha or Beta that gives it its name, its
 * looks (art/bestiary.ts) and the heart of its deck (Rivals.cs on the server). How strong each is
 * follows from how its deck did in a round of games of all of them against all, and from how much life it has. The Jade Statue isn't a creature until it is woken, but there were only four artifacts that were.
 */
export const RIVALS: Rival[][] = [
  [
    { look: 'savannahLions', name: 'Savannah Lions', strength: 2, pace: [1.06, 1.18], life: [10, 18], poise: 0.1, jumps: true, girth: [0.5, 0.95, 1.8] },
    { look: 'pearledUnicorn', name: 'Pearled Unicorn', strength: 1, pace: [1.02, 1.16], life: [12, 20], poise: 0.1, jumps: true, girth: [0.34, 0.75, 1.9] },
    { look: 'whiteKnight', name: 'White Knight', strength: 3, pace: [0.98, 1.12], life: [16, 26], poise: 0.4, jumps: true, girth: [0.34, 0.6, 2.2] },
    { look: 'serraAngel', name: 'Serra Angel', strength: 5, pace: [0.98, 1.12], life: [20, 30], poise: 0.3, jumps: true, girth: [0.6, 0.6, 1.9] },
    { look: 'personalIncarnation', name: 'Personal Incarnation', strength: 4, pace: [0.62, 0.79], life: [28, 40], poise: 0.6, girth: [0.5, 0.4, 1.9] },
  ],
  [
    { look: 'prodigalSorcerer', name: 'Prodigal Sorcerer', strength: 1, pace: [0.84, 1.04], life: [10, 18], poise: 0, girth: [0.4, 0.4, 1.8] },
    { look: 'lordOfAtlantis', name: 'Lord of Atlantis', strength: 2, pace: [0.92, 1.1], life: [16, 26], poise: 0.2, girth: [0.45, 0.42, 2] },
    { look: 'airElemental', name: 'Air Elemental', strength: 4, pace: [1.04, 1.18], life: [14, 24], poise: 0, jumps: true, girth: [0.8, 0.95, 2.1] },
    { look: 'vesuvanDoppelganger', name: 'Vesuvan Doppelganger', strength: 3, pace: [0.94, 1.1], life: [16, 28], poise: 0.1, girth: [0.8, 0.75, 1.6] },
    { look: 'mahamotiDjinn', name: 'Mahamoti Djinn', strength: 5, pace: [0.66, 0.84], life: [28, 40], poise: 0.5, jumps: true, girth: [0.5, 0.4, 2.2] },
  ],
  [
    { look: 'royalAssassin', name: 'Royal Assassin', strength: 2, pace: [1.0, 1.14], life: [10, 18], poise: 0, jumps: true, girth: [0.44, 0.4, 1.7] },
    { look: 'sengirVampire', name: 'Sengir Vampire', strength: 3, pace: [0.96, 1.12], life: [20, 30], poise: 0.25, girth: [0.5, 0.45, 1.65] },
    { look: 'nightmare', name: 'Nightmare', strength: 4, pace: [1.08, 1.2], life: [18, 30], poise: 0.3, jumps: true, girth: [0.42, 0.9, 1.9] },
    { look: 'hypnoticSpecter', name: 'Hypnotic Specter', strength: 4, pace: [0.94, 1.1], life: [16, 26], poise: 0.1, jumps: true, girth: [0.45, 0.4, 2.2] },
    { look: 'lordOfThePit', name: 'Lord of the Pit', strength: 5, pace: [0.62, 0.79], life: [32, 40], poise: 0.6, jumps: true, girth: [0.75, 0.65, 2.1] },
  ],
  [
    { look: 'goblinBalloonBrigade', name: 'Goblin Balloon Brigade', strength: 1, pace: [0.66, 0.86], life: [10, 16], poise: 0, jumps: true, girth: [0.62, 0.62, 2.9] },
    { look: 'hurloonMinotaur', name: 'Hurloon Minotaur', strength: 2, pace: [1.0, 1.14], life: [18, 28], poise: 0.45, girth: [0.46, 0.5, 1.8] },
    { look: 'goblinKing', name: 'Goblin King', strength: 4, pace: [1.02, 1.16], life: [12, 20], poise: 0.1, jumps: true, girth: [0.45, 0.45, 1.8] },
    { look: 'twoHeadedGiant', name: 'Two-Headed Giant of Foriys', strength: 3, pace: [0.58, 0.77], life: [30, 40], poise: 0.65, girth: [0.65, 0.5, 2] },
    { look: 'shivanDragon', name: 'Shivan Dragon', strength: 5, pace: [0.96, 1.1], life: [30, 40], poise: 0.6, jumps: true, girth: [0.8, 1.15, 2.2] },
  ],
  [
    { look: 'llanowarElves', name: 'Llanowar Elves', strength: 2, pace: [1.02, 1.16], life: [10, 18], poise: 0.05, jumps: true, girth: [0.36, 0.42, 1.8] },
    { look: 'grizzlyBears', name: 'Grizzly Bears', strength: 1, pace: [0.96, 1.12], life: [14, 24], poise: 0.4, girth: [0.5, 0.95, 1.7] },
    { look: 'giantSpider', name: 'Giant Spider', strength: 2, pace: [0.88, 1.06], life: [18, 28], poise: 0.3, jumps: true, girth: [0.95, 0.95, 1.9] },
    { look: 'crawWurm', name: 'Craw Wurm', strength: 3, pace: [0.7, 0.9], life: [28, 38], poise: 0.55, girth: [0.8, 1.2, 2.1] },
    { look: 'forceOfNature', name: 'Force of Nature', strength: 5, pace: [0.56, 0.75], life: [32, 40], poise: 0.75, girth: [0.95, 0.9, 1.95] },
  ],
  // The three lands between the colors have no one of their own (homeOf).
  [], [], [],
  [
    { look: 'jadeStatue', name: 'Jade Statue', strength: 1, pace: [1.0, 1.14], life: [14, 24], poise: 0.5, still: true, girth: [0.55, 0.5, 2.1] },
    { look: 'livingWall', name: 'Living Wall', strength: 1, pace: [0.5, 0.64], life: [28, 40], poise: 0.8, girth: [0.95, 0.47, 2.3] },
    { look: 'clockworkBeast', name: 'Clockwork Beast', strength: 2, pace: [1.08, 1.2], life: [18, 28], poise: 0.4, wind: 5, girth: [0.5, 0.85, 2] },
    { look: 'obsianusGolem', name: 'Obsianus Golem', strength: 3, pace: [0.68, 0.88], life: [26, 36], poise: 0.65, girth: [0.75, 0.4, 2.1] },
    { look: 'juggernaut', name: 'Juggernaut', strength: 4, pace: [1.1, 1.2], life: [28, 38], poise: 0.9, grip: 2.2, girth: [0.95, 1.2, 2.2] },
  ],
]

/** The land whose creatures roam here: its own, or on ground of no one's any color's, and at the works mostly those of no color. */
const homeOf = (region: number, r: Rng): number => (!isNeutral(region) ? region : r() < (region === Works ? 0.65 : 0.12) ? Colorless : Math.floor(r() * COLORS))
/** Picks one of a land's five, the likelier the nearer it comes to the strength asked for: a dragon may be met near home, but seldom. */
function rival(region: number, strength: number, r: Rng): Rival {
  const all = RIVALS[homeOf(region, r)], odds = all.map(k => 0.4 ** Math.abs(k.strength - strength) + 0.015)
  let t = r() * odds.reduce((a, b) => a + b)
  return all.find((_, i) => (t -= odds[i]) < 0) ?? all[0]
}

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

/** How quickly most of them turn. */
const GRIP = 9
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
    ({ behavior, strength, sight: 4.2 + (t.strength ?? strength) * 0.4, wind: 10 + r() * 4, loot: 0, jumps: false, deck: null, girth: PERSON, grip: GRIP, still: false, ...t, size: sizeOf(t.life) * (behavior === 'guard' ? GUARD_SIZE : 1) })
  switch (behavior) {
    case 'roam': {
      const k = rival(region, strength, r)
      // The strong ones tend to the top of their kind's range of life.
      const lean = Math.min(1, Math.max(0, r() * 0.7 + (strength - 1) * 0.1))
      const life = Math.round(k.life[0] + lean * (k.life[1] - k.life[0]))
      return mob({ look: k.look, name: k.name, strength: k.strength, life, pace: between(r, k.pace), poise: k.poise, jumps: !!k.jumps, deck: k.name, girth: k.girth, grip: k.grip ?? GRIP, still: !!k.still, ...(k.wind ? { wind: k.wind + r() * 2 } : {}) })
    }
    case 'guard': return mob({ ...GUARDS[region], strength: Math.max(4, strength), deck: rival(region, Math.max(4, strength), r).name, life: Math.round(between(r, [30, 40])), pace: 0, poise: 1, sight: 5 })
    case 'ambush': return mob({ ...AMBUSHERS[region], deck: rival(region, strength, r).name, life: Math.round(between(r, [12, 24])), pace: between(r, [1.95, 2.3]), poise: 1, sight: 2.4, wind: Infinity, jumps: true })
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

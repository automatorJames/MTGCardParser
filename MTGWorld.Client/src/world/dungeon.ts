import { type Area, Hurdle, type Site, SOLID } from './area.ts'
import type { Rng } from './rng.ts'

// The inside of a dungeon. There is one plan for now, which every dungeon shares, built in the stone of its own land:
// a hall, a room of cold fires that open a gate, and the chamber of a dragon who is fast asleep, but not very.

/**
 * # wall, T a torch on a wall, . floor, o a hole, P a pillar, U a pot, B a cold brazier, G the gate, S a tablet to read,
 * M a mob, C the chest, D the dragon, H a heap of gold, c loose coins, X the way out.
 */
const PLAN = [
  '#####################',
  '####T####T#T####T####',
  '###...............###',
  '###.H...........H.###',
  '###...DDDDDDDDD...###',
  '###...DDDDDDDDD...###',
  '###...DDDDDDDDD...###',
  '###H.............H###',
  '###.......C.......###',
  '###..c.........c..###',
  '###.H....c.c....H.###',
  '###...............###',
  '###P...H.....H...P###',
  '###....c..H..c....###',
  '###...............###',
  '###..H...c.c...H..###',
  '###P......H......P###',
  '###...............###',
  '###...H..ccc..H...###',
  '###P.............P###',
  '###....H.....H....###',
  '###...............###',
  '###P....S........P###',
  '###...............###',
  '#########...#########',
  '#########...#########',
  '#########...#########',
  '#########GGG#########',
  '###T##T##...##T##T###',
  '##...o.........o...##',
  '##.B.o.........o.B.##',
  '##...o..P...P..o...##',
  '##oooo.........oooo##',
  '##...........U.....##',
  '##.U....M...M......##',
  '##......ooooo......##',
  '##......o...o......##',
  '##.U....o.B.o....U.##',
  '##......o...o......##',
  '##......ooooo......##',
  '##P...............P##',
  '##...U.........U...##',
  '#########...#########',
  '#########...#########',
  '#########ooo#########',
  '#########...#########',
  '######T##...##T######',
  '#####...........#####',
  '#####.P.......P.#####',
  '#####...........#####',
  '#####.U...S...U.#####',
  '#####...........#####',
  '#####.P.......P.#####',
  '#####...........#####',
  '#########...#########',
  '#########.X.#########',
]

const TABLETS = [
  // As they are come to from the north down.
  ['\u201cThe dragon is a light sleeper. Walk while she snores. When the snoring stops, stand still.\u201d', 'Below, in another hand: \u201cThe last snore whistles.\u201d'],
  ['\u201cThree cold braziers and one shut gate. Strike each brazier with your blade to light it, and the gate will open.\u201d', 'Somebody has added: \u201cMind the holes.\u201d'],
]

/** snore: nothing wakes her. hush: she has stopped, and hears whoever moves. */
export interface Dragon {
  site: Site
  phase: 'snore' | 'hush'
  /** Seconds to the end of this breath, or of the hush; and how many more breaths there are before the next hush. */
  left: number
  breaths: number
  /** Seconds since the hush fell, as no one can stop dead. */
  since: number
  /** How near she is to sneezing, 0 to 1, and how much of that she has given voice to. */
  tickle: number
  voiced: number
  /** Once she has seen who it is she doesn't mind them. */
  tame: boolean
  /** Seconds until she has something to say. */
  speak: number
}

export interface Den {
  fires: { site: Site; lit: boolean }[]
  gate: number[]
  open: boolean
  /** Torches catch as someone comes by. */
  torches: { x: number; y: number; lit: boolean }[]
  pots: { x: number; y: number; k: number; whole: boolean }[]
  pillars: [number, number][]
  heaps: [number, number][]
  coins: Set<number>
  posts: [number, number][]
  dragon: Dragon
  /** Where her chamber begins, going north, and where one is blown back to. */
  threshold: number
  mat: { x: number; y: number }
}

export const BREATH = 0.95
/** How fast one can go without a sound, in tiles a second. */
export const TIPTOE = 1.75
const LEEWAY = 0.35, TICKLE = 0.8

export function makeDungeon(site: Site): Area & { den: Den } {
  const w = PLAN[0].length, h = PLAN.length, blocked = new Uint8Array(w * h), hurdle = new Uint8Array(w * h), sites: Site[] = []
  const den: Omit<Den, 'dragon'> = { fires: [], gate: [], open: false, torches: [], pots: [], pillars: [], heaps: [], coins: new Set(), posts: [], threshold: 24, mat: { x: 10.5, y: 23 } }
  const thing = (name: string, x: number, y: number, more: Partial<Site>): Site => {
    const s: Site = { id: sites.length, kind: 'thing', name, region: site.region, x, y, ex: x, ey: y + 0.95, v: 0.5, ...more }
    sites.push(s)
    return s
  }
  let tablets = 0
  PLAN.forEach((row, j) => [...row].forEach((c, i) => {
    const k = j * w + i, x = i + 0.5, y = j + 0.5
    if ('#TPUBGSCDH'.includes(c)) blocked[k] = SOLID
    if (c === 'o') hurdle[k] = Hurdle.Pit
    if (c === 'T') den.torches.push({ x, y: j + 1, lit: false })
    if (c === 'P') den.pillars.push([x, y])
    if (c === 'U') den.pots.push({ x, y, k, whole: true })
    if (c === 'G') den.gate.push(k)
    if (c === 'H') den.heaps.push([x, y])
    if (c === 'c') den.coins.add(k)
    if (c === 'M') den.posts.push([x, y])
    if (c === 'B') den.fires.push({ lit: false, site: thing('Cold Brazier', x, y, { piece: 'fire', tall: 1.5, lines: ['The brazier is lit, and crackles nicely.'] }) })
    if (c === 'S') thing('Tablet', x, y, { piece: 'tablet', tall: 1.5, verb: 'Read', lines: TABLETS[tablets++] })
    if (c === 'C') thing('Dragon\u2019s Chest', x, y, { piece: 'chest', reach: 1.6, ex: x - 1.35, ey: y + 0.35, tall: 1.3, lines: ['A single card, still warm from being slept on.', 'You lower the lid, very gently.'] })
    if (c === 'X') sites.push({ id: 99, kind: 'exit', name: 'Daylight', region: site.region, x, y, ex: x, ey: y - 0.3, v: 0 })
  }))
  const lady = thing('Sleeping Dragon', 10.5, 5.5, { piece: 'dragon', reach: 4.4, tall: 3.1, ex: 7.5, ey: 8.2, lines: ['You reach out a hand to the sleeping dragon, and think better of it.', 'She is much bigger from here.'] })
  return {
    kind: 'dungeon', name: site.name, seed: 1, w, h, region: new Uint8Array(w * h).fill(site.region), level: new Uint8Array(w * h).fill(1),
    ground: new Uint8Array(w * h), blocked, hurdle, props: [], houses: [], sites, start: { x: 10.5, y: h - 2.4 },
    den: { ...den, dragon: { site: lady, phase: 'snore', left: BREATH, breaths: 2, since: 0, tickle: 0, voiced: 0, tame: false, speak: 0 } },
  }
}

/** Breathes for her. `noise` is how fast someone is moving in her chamber, 0 if no one is; `bump` a sudden noise. Says what is to be heard or seen of it. */
export function breathe(d: Dragon, dt: number, noise: number, r: Rng): 'snore' | 'whistle' | 'hush' | 'ah' | 'sneeze' | null {
  d.left -= dt
  if (d.phase === 'hush') {
    d.since += dt
    if (!d.tame && d.since > LEEWAY && noise > 0) {
      d.tickle += (dt * noise) / TICKLE
      if (d.tickle >= 1) { d.tickle = d.voiced = 0; d.phase = 'snore'; d.breaths = 2; d.left = 1.6; return 'sneeze' }
      if (d.tickle > 0.3 * (d.voiced + 1) && d.voiced < 3) { d.voiced++; return 'ah' }
    }
    if (d.left > 0) return null
    d.phase = 'snore'
    // Never so many that one could get right across her chamber on them.
    d.breaths = Math.floor(r() * 3)
  } else {
    d.tickle = Math.max(0, d.tickle - dt * 0.35)
    d.voiced = Math.min(d.voiced, Math.floor(d.tickle / 0.3))
    if (d.left > 0) return null
    if (d.breaths-- <= 0) {
      d.phase = 'hush'
      d.since = 0
      d.left = 1.2 + r() * 1.1
      return 'hush'
    }
  }
  d.left = BREATH
  return d.breaths === 0 ? 'whistle' : 'snore'
}

import { FULL, shares } from './season.ts'
import type { Look } from './sim.ts'
import { Colorless, COLORS, isNeutral, Works } from './area.ts'
import { AETHERDRIFT } from './rivals/aetherdrift.ts'
import { AETHERREVOLT } from './rivals/aetherrevolt.ts'
import { ALARA } from './rivals/alara.ts'
import { ALLEGIANCE } from './rivals/allegiance.ts'
import { ALLIANCES } from './rivals/alliances.ts'
import { ALLWILLBEONE } from './rivals/allwillbeone.ts'
import { ALPHA } from './rivals/alpha.ts'
import { AMONKHET } from './rivals/amonkhet.ts'
import { ANTIQUITIES } from './rivals/antiquities.ts'
import { APOCALYPSE } from './rivals/apocalypse.ts'
import { ARABIAN } from './rivals/arabian.ts'
import { AVACYN } from './rivals/avacyn.ts'
import { AVATAR } from './rivals/avatar.ts'
import { BATTLEFORZENDIKAR } from './rivals/battleforzendikar.ts'
import { BESIEGED } from './rivals/besieged.ts'
import { BETRAYERS } from './rivals/betrayers.ts'
import { BEYONDDEATH } from './rivals/beyonddeath.ts'
import { BLOOMBURROW } from './rivals/bloomburrow.ts'
import { BORNOFTHEGODS } from './rivals/bornofthegods.ts'
import { BROTHERSWAR } from './rivals/brotherswar.ts'
import { CAVERNS } from './rivals/caverns.ts'
import { CHAMPIONS } from './rivals/champions.ts'
import { COLDSNAP } from './rivals/coldsnap.ts'
import { CONFLUX } from './rivals/conflux.ts'
import { CORE2019 } from './rivals/core2019.ts'
import { CORE2020 } from './rivals/core2020.ts'
import { CORE2021 } from './rivals/core2021.ts'
import { CRIMSONVOW } from './rivals/crimsonvow.ts'
import { DARK } from './rivals/dark.ts'
import { DARKASCENSION } from './rivals/darkascension.ts'
import { DARKSTEEL } from './rivals/darksteel.ts'
import { DESTINY } from './rivals/destiny.ts'
import { DEVASTATION } from './rivals/devastation.ts'
import { DISSENSION } from './rivals/dissension.ts'
import { DOMINARIA } from './rivals/dominaria.ts'
import { DOMINARIAUNITED } from './rivals/dominariaunited.ts'
import { DRAGONSMAZE } from './rivals/dragonsmaze.ts'
import { DRAGONSOFTARKIR } from './rivals/dragonsoftarkir.ts'
import { DRAGONSTORM } from './rivals/dragonstorm.ts'
import { DUSKMOURN } from './rivals/duskmourn.ts'
import { ECLIPSED } from './rivals/eclipsed.ts'
import { ELDRAINE } from './rivals/eldraine.ts'
import { ELDRAZI } from './rivals/eldrazi.ts'
import { ELDRITCHMOON } from './rivals/eldritchmoon.ts'
import { ETERNITIES } from './rivals/eternities.ts'
import { EVENTIDE } from './rivals/eventide.ts'
import { EXODUS } from './rivals/exodus.ts'
import { FALLEN } from './rivals/fallen.ts'
import { FATEREFORGED } from './rivals/fatereforged.ts'
import { FIFTHDAWN } from './rivals/fifthdawn.ts'
import { FINALFANTASY } from './rivals/finalfantasy.ts'
import { FORGOTTENREALMS } from './rivals/forgottenrealms.ts'
import { FOUNDATIONS } from './rivals/foundations.ts'
import { FUTURESIGHT } from './rivals/futuresight.ts'
import { GATECRASH } from './rivals/gatecrash.ts'
import { GATEWATCH } from './rivals/gatewatch.ts'
import { GUILDPACT } from './rivals/guildpact.ts'
import { GUILDS } from './rivals/guilds.ts'
import { HOBBIT } from './rivals/hobbit.ts'
import { HOMELANDS } from './rivals/homelands.ts'
import { HORIZONS } from './rivals/horizons.ts'
import { HORIZONSTHREE } from './rivals/horizonsthree.ts'
import { HORIZONSTWO } from './rivals/horizonstwo.ts'
import { ICE_AGE } from './rivals/iceage.ts'
import { IKORIA } from './rivals/ikoria.ts'
import { INNISTRAD } from './rivals/innistrad.ts'
import { INVASION } from './rivals/invasion.ts'
import { IXALAN } from './rivals/ixalan.ts'
import { JUDGMENT } from './rivals/judgment.ts'
import { KALADESH } from './rivals/kaladesh.ts'
import { KALDHEIM } from './rivals/kaldheim.ts'
import { KARLOVMANOR } from './rivals/karlovmanor.ts'
import { KHANS } from './rivals/khans.ts'
import { LEGACY } from './rivals/legacy.ts'
import { LEGENDS } from './rivals/legends.ts'
import { LEGIONS } from './rivals/legions.ts'
import { LORWYN } from './rivals/lorwyn.ts'
import { MAGIC2010 } from './rivals/magic2010.ts'
import { MAGIC2011 } from './rivals/magic2011.ts'
import { MAGIC2012 } from './rivals/magic2012.ts'
import { MAGIC2013 } from './rivals/magic2013.ts'
import { MAGIC2014 } from './rivals/magic2014.ts'
import { MAGIC2015 } from './rivals/magic2015.ts'
import { MARCH } from './rivals/march.ts'
import { MASQUES } from './rivals/masques.ts'
import { MIDDLEEARTH } from './rivals/middleearth.ts'
import { MIDNIGHTHUNT } from './rivals/midnighthunt.ts'
import { MIRAGE } from './rivals/mirage.ts'
import { MIRRODIN } from './rivals/mirrodin.ts'
import { MORNINGTIDE } from './rivals/morningtide.ts'
import { NEMESIS } from './rivals/nemesis.ts'
import { NEONDYNASTY } from './rivals/neondynasty.ts'
import { NEWCAPENNA } from './rivals/newcapenna.ts'
import { NEWPHYREXIA } from './rivals/newphyrexia.ts'
import { NYX } from './rivals/nyx.ts'
import { ODYSSEY } from './rivals/odyssey.ts'
import { ONSLAUGHT } from './rivals/onslaught.ts'
import { ORIGINS } from './rivals/origins.ts'
import { PLANARCHAOS } from './rivals/planarchaos.ts'
import { PLANESHIFT } from './rivals/planeshift.ts'
import { PROPHECY } from './rivals/prophecy.ts'
import { RAVNICA } from './rivals/ravnica.ts'
import { REALITYFRACTURE } from './rivals/realityfracture.ts'
import { REBORN } from './rivals/reborn.ts'
import { RETURNTORAVNICA } from './rivals/returntoravnica.ts'
import { RIVALSOFIXALAN } from './rivals/rivalsofixalan.ts'
import { SAGA } from './rivals/saga.ts'
import { SAVIORS } from './rivals/saviors.ts'
import { SCARS } from './rivals/scars.ts'
import { SCOURGE } from './rivals/scourge.ts'
import { SECRETS } from './rivals/secrets.ts'
import { SHADOWMOOR } from './rivals/shadowmoor.ts'
import { SHADOWS } from './rivals/shadows.ts'
import { SPIDERMAN } from './rivals/spiderman.ts'
import { STRIXHAVEN } from './rivals/strixhaven.ts'
import { STRONGHOLD } from './rivals/stronghold.ts'
import { SUPERHEROES } from './rivals/superheroes.ts'
import { TEMPEST } from './rivals/tempest.ts'
import { THEROS } from './rivals/theros.ts'
import { THUNDERJUNCTION } from './rivals/thunderjunction.ts'
import { TIMESPIRAL } from './rivals/timespiral.ts'
import { TORMENT } from './rivals/torment.ts'
import { TURTLES } from './rivals/turtles.ts'
import { VISIONS } from './rivals/visions.ts'
import { WAROFTHESPARK } from './rivals/warofthespark.ts'
import { WEATHERLIGHT } from './rivals/weatherlight.ts'
import { WILDSOFELDRAINE } from './rivals/wildsofeldraine.ts'
import { WORLDWAKE } from './rivals/worldwake.ts'
import { ZENDIKAR } from './rivals/zendikar.ts'
import { ZENDIKARRISING } from './rivals/zendikarrising.ts'
import { grown, hasLearned } from './learned.ts'
import type { Rng } from './rng.ts'
import { AMBUSHERS, COURIERS, GUARD_LIFE, GUARDS } from './waylayers.ts'

// What mobs are like, as data. Nothing here moves anything: the simulation reads these numbers and acts on them, so a
// new kind of mob, or a new reason for one to be fast or big, is a change to this file alone.

/**
 * roam: wanders, and gives chase to whoever comes near.
 * hunt: lives in a dungeon or a castle, goes for whoever comes into the room, and doesn't leave off, whatever it is hit with.
 * guard: stands at its post and never leaves it; it fights when challenged.
 * ambush: lies hidden until someone is close, then springs, too fast to get away from; but it can be parried in its leap.
 * flee: carries something worth having, and runs from the player; but it is nervous, and looks back, and trips.
 */
export type Behavior = 'roam' | 'hunt' | 'guard' | 'ambush' | 'flee'
/** Whether it goes about on its feet and gives chase, in whatever way. */
export const prowls = (t: Traits | null | undefined): boolean => t?.behavior === 'roam' || t?.behavior === 'hunt'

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
  /** The set its card first came in, for a mob that is a card. */
  set: SetName | null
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
  /** The lands it roams: 0 to 4 for the colors in their order, 8 for the one of no color. */
  home: number[]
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
  { name: '', odds: 0, pace: 0, trips: 0 },
  { name: 'common', odds: 0.45, pace: 1.03, trips: 0.4 },
  { name: 'uncommon', odds: 0.3, pace: 1.06, trips: 0.33 },
  { name: 'rare', odds: 0.18, pace: 1.1, trips: 0.27 },
  { name: 'mythic', odds: 0.07, pace: 1.15, trips: 0.2 },
] as const

function rollLoot(r: Rng): number {
  let t = r()
  for (let i = 1; i < LOOT.length; i++) if ((t -= LOOT[i].odds) < 0) return i
  return 1
}

/**
 * The mobs that are cards, a set to a file (rivals/): each a creature that gives it its name, its looks (art/bestiary.ts) and
 * the heart of its deck (MTGWorld.Server/Rivals). How strong each is follows from how its deck did in a round of games of
 * all of them against all, and from how much life it has.
 */
/** In the order they came out, which is the order they come out in the game. */
const SETS = {
  'Alpha': ALPHA, 'Arabian Nights': ARABIAN, 'Antiquities': ANTIQUITIES, 'Legends': LEGENDS, 'The Dark': DARK,
  'Fallen Empires': FALLEN, 'Ice Age': ICE_AGE, 'Homelands': HOMELANDS, 'Alliances': ALLIANCES, 'Mirage': MIRAGE,
  'Visions': VISIONS, 'Weatherlight': WEATHERLIGHT, 'Tempest': TEMPEST, 'Stronghold': STRONGHOLD, 'Exodus': EXODUS,
  "Urza's Saga": SAGA, "Urza's Legacy": LEGACY, "Urza's Destiny": DESTINY, 'Mercadian Masques': MASQUES, 'Nemesis': NEMESIS,
  'Prophecy': PROPHECY, 'Invasion': INVASION, 'Planeshift': PLANESHIFT, 'Apocalypse': APOCALYPSE, 'Odyssey': ODYSSEY,
  'Torment': TORMENT, 'Judgment': JUDGMENT, 'Onslaught': ONSLAUGHT, 'Legions': LEGIONS, 'Scourge': SCOURGE,
  'Mirrodin': MIRRODIN, 'Darksteel': DARKSTEEL, 'Fifth Dawn': FIFTHDAWN,
  'Champions of Kamigawa': CHAMPIONS, 'Betrayers of Kamigawa': BETRAYERS, 'Saviors of Kamigawa': SAVIORS,
  'Ravnica: City of Guilds': RAVNICA, 'Guildpact': GUILDPACT, 'Dissension': DISSENSION, 'Coldsnap': COLDSNAP,
  'Time Spiral': TIMESPIRAL, 'Planar Chaos': PLANARCHAOS, 'Future Sight': FUTURESIGHT,
  'Lorwyn': LORWYN, 'Morningtide': MORNINGTIDE, 'Shadowmoor': SHADOWMOOR, 'Eventide': EVENTIDE,
  'Shards of Alara': ALARA, 'Conflux': CONFLUX, 'Alara Reborn': REBORN,
  'Magic 2010': MAGIC2010, 'Zendikar': ZENDIKAR, 'Worldwake': WORLDWAKE, 'Rise of the Eldrazi': ELDRAZI,
  'Magic 2011': MAGIC2011, 'Scars of Mirrodin': SCARS, 'Mirrodin Besieged': BESIEGED, 'New Phyrexia': NEWPHYREXIA,
  'Magic 2012': MAGIC2012, 'Innistrad': INNISTRAD, 'Dark Ascension': DARKASCENSION, 'Avacyn Restored': AVACYN,
  'Magic 2013': MAGIC2013, 'Return to Ravnica': RETURNTORAVNICA, 'Gatecrash': GATECRASH, "Dragon's Maze": DRAGONSMAZE,
  'Magic 2014': MAGIC2014, 'Theros': THEROS, 'Born of the Gods': BORNOFTHEGODS, 'Journey into Nyx': NYX,
  'Magic 2015': MAGIC2015, 'Khans of Tarkir': KHANS, 'Fate Reforged': FATEREFORGED, 'Dragons of Tarkir': DRAGONSOFTARKIR,
  'Magic Origins': ORIGINS, 'Battle for Zendikar': BATTLEFORZENDIKAR, 'Oath of the Gatewatch': GATEWATCH,
  'Shadows over Innistrad': SHADOWS, 'Eldritch Moon': ELDRITCHMOON,
  'Kaladesh': KALADESH, 'Aether Revolt': AETHERREVOLT,
  'Amonkhet': AMONKHET, 'Hour of Devastation': DEVASTATION,
  'Ixalan': IXALAN, 'Rivals of Ixalan': RIVALSOFIXALAN, 'Dominaria': DOMINARIA, 'Core Set 2019': CORE2019,
  'Guilds of Ravnica': GUILDS, 'Ravnica Allegiance': ALLEGIANCE, 'War of the Spark': WAROFTHESPARK, 'Modern Horizons': HORIZONS, 'Core Set 2020': CORE2020,
  'Throne of Eldraine': ELDRAINE, 'Theros Beyond Death': BEYONDDEATH, 'Ikoria: Lair of Behemoths': IKORIA, 'Core Set 2021': CORE2021,
  'Zendikar Rising': ZENDIKARRISING, 'Kaldheim': KALDHEIM, 'Strixhaven: School of Mages': STRIXHAVEN, 'Modern Horizons 2': HORIZONSTWO, 'Adventures in the Forgotten Realms': FORGOTTENREALMS,
  'Innistrad: Midnight Hunt': MIDNIGHTHUNT, 'Innistrad: Crimson Vow': CRIMSONVOW,
  'Kamigawa: Neon Dynasty': NEONDYNASTY, 'Streets of New Capenna': NEWCAPENNA,
  'Dominaria United': DOMINARIAUNITED, "The Brothers' War": BROTHERSWAR, 'Phyrexia: All Will Be One': ALLWILLBEONE, 'March of the Machine': MARCH,
  'The Lord of the Rings: Tales of Middle-earth': MIDDLEEARTH, 'Wilds of Eldraine': WILDSOFELDRAINE, 'The Lost Caverns of Ixalan': CAVERNS,
  'Murders at Karlov Manor': KARLOVMANOR,
  'Outlaws of Thunder Junction': THUNDERJUNCTION, 'Modern Horizons 3': HORIZONSTHREE, 'Bloomburrow': BLOOMBURROW, 'Duskmourn: House of Horror': DUSKMOURN, 'Foundations': FOUNDATIONS,
  'Aetherdrift': AETHERDRIFT, 'Tarkir: Dragonstorm': DRAGONSTORM,
  'Final Fantasy': FINALFANTASY, 'Edge of Eternities': ETERNITIES, "Marvel's Spider-Man": SPIDERMAN, 'Avatar: The Last Airbender': AVATAR, 'Lorwyn Eclipsed': ECLIPSED,
  'Teenage Mutant Ninja Turtles': TURTLES, 'Secrets of Strixhaven': SECRETS, 'Marvel Super Heroes': SUPERHEROES, 'The Hobbit': HOBBIT, 'Reality Fracture': REALITYFRACTURE,
}
export type SetName = keyof typeof SETS
/** The sets by name, in that order: how many are out is the place in it of the latest that is (Sim.released). */
export const SET_NAMES = Object.keys(SETS) as SetName[]
export const ROSTER: (Rival & { set: SetName })[] = Object.entries(SETS).flatMap(([set, all]) => all.map(k => ({ ...k, set: set as SetName })))
/** Who roams each land: a creature of several colors is at home in each of them. The three lands between have no one of their own (homeOf). */
export const RIVALS = Array.from({ length: Colorless + 1 }, (_, region) => ROSTER.filter(k => k.home.includes(region)))
const out: (typeof RIVALS)[] = []
/** The same, of the sets that are out, up to the one at that place in their order. Those of old sets have learned from later ones by then. */
export const rivalsOut = (released: number): typeof RIVALS =>
  (out[Math.max(0, Math.min(SET_NAMES.length - 1, released))] ??= RIVALS.map(land => land.filter(k => SET_NAMES.indexOf(k.set) <= released).map(k => (hasLearned(SET_NAMES.indexOf(k.set), released) ? grown(k) : k))))

/** The land whose creatures roam here: its own, or on ground of no one's any color's, and at the works mostly those of no color. */
const homeOf = (region: number, r: Rng): number => (!isNeutral(region) ? region : r() < (region === Works ? 0.65 : 0.12) ? Colorless : Math.floor(r() * COLORS))
/** How readily those of the latest set turn up in lands that aren't theirs: they have come to see the world. */
const VISITS = 0.3
type Known = (typeof ROSTER)[number]
const kinds = new Map<string, { set: number; all: { k: Known; at: number }[] }[]>()
/** Who may be met on the ground of a land, set by set, and how readily. */
function kindsIn(land: number, released: number) {
  const key = `${land}/${released}`, had = kinds.get(key)
  if (had) return had
  const last = SET_NAMES[Math.min(released, SET_NAMES.length - 1)], own = rivalsOut(released)[land]
  const all = [...own.map(k => ({ k, at: 1 })), ...(released ? ROSTER.filter(k => k.set === last && !k.home.includes(land)).map(k => ({ k, at: VISITS })) : [])]
  const sets = SET_NAMES.flatMap((name, set) => { const some = all.filter(x => x.k.set === name); return some.length ? [{ set, all: some }] : [] })
  kinds.set(key, sets)
  return sets
}
/**
 * Picks one of those who roam a land. First which set it is of, by how things stand with the sets (season.ts); then who, the likelier the nearer it comes to the strength asked for: a
 * dragon may be met near home, but seldom. A set with nobody of about that strength gives way to one that has somebody, or every new set would change how hard the land is.
 */
function rival(region: number, strength: number, r: Rng, released: number, how: { days: number; fours: readonly number[] }) {
  const sets = kindsIn(homeOf(region, r), released), share = shares(Math.min(released, SET_NAMES.length - 1), how.days, how.fours), near = (k: Known) => 0.4 ** Math.abs(k.strength - strength) + 0.015
  const one = <T>(l: readonly T[], odds: (x: T) => number): T => { const all = l.map(odds); let t = r() * all.reduce((a, b) => a + b, 0); return l.find((_, i) => (t -= all[i]) < 0) ?? l[0] }
  return one(one(sets, s => share[s.set] * Math.max(...s.all.map(x => near(x.k) * Math.sqrt(x.at)))).all, x => near(x.k) * x.at).k
}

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

/** What a mob can't be made without, and whatever else is known. The first are left out of the second: every look crossed with every look is more than the compiler will do. */
type Needed = 'look' | 'name' | 'life' | 'pace' | 'poise'
type Given = Pick<Rolled, Needed> & Partial<Omit<Rolled, Needed>>

const between = (r: Rng, [lo, hi]: [number, number]) => lo + r() * (hi - lo)

/** Makes one mob of a behavior, at home in a land, about as hard as asked, out of the sets up to the one released last. how is how long that has been out, and how many of each set's cards the player has (season.ts). */
export function rollMob(behavior: Behavior, region: number, strength: number, r: Rng, loot = 0, released = SET_NAMES.length - 1, how: { days: number; fours: readonly number[] } = { days: FULL, fours: [] }): Rolled {
  const mob = (t: Given): Rolled =>
    ({ behavior, strength, sight: 4.2 + (t.strength ?? strength) * 0.4, wind: 10 + r() * 4, loot: 0, jumps: false, set: null, deck: null, girth: PERSON, grip: GRIP, still: false, ...t, size: behavior === 'guard' ? sizeOf(Math.max(t.life, GUARD_LIFE[0])) * GUARD_SIZE : sizeOf(t.life) })
  switch (behavior) {
    case 'roam': {
      const k = rival(region, strength, r, released, how)
      // The strong ones tend to the top of their kind's range of life.
      const lean = Math.min(1, Math.max(0, r() * 0.7 + (strength - 1) * 0.1))
      const life = Math.round(k.life[0] + lean * (k.life[1] - k.life[0]))
      return mob({ look: k.look, name: k.name, strength: k.strength, life, pace: between(r, k.pace), poise: k.poise, jumps: !!k.jumps, set: k.set, deck: k.name, girth: k.girth, grip: k.grip ?? GRIP, still: !!k.still, ...(k.wind ? { wind: k.wind + r() * 2 } : {}) })
    }
    case 'hunt': return hunting(rollMob('roam', region, strength, r, loot, released, how))
    case 'guard': return mob({ ...GUARDS[region], strength: Math.max(GUARDS[region].strength ?? 4, strength), deck: GUARDS[region].name, life: Math.round(between(r, GUARDS[region].life ?? GUARD_LIFE)), pace: 0, poise: 1, sight: 5 })
    case 'ambush': return mob({ ...AMBUSHERS[region], deck: AMBUSHERS[region].name, life: Math.round(between(r, [12, 24])), pace: between(r, [1.95, 2.3]), poise: 1, sight: 2.4, wind: Infinity, jumps: true })
    case 'flee': {
      const carries = loot || rollLoot(r), l = LOOT[carries]
      return mob({ ...COURIERS[carries - 1], life: Math.round(between(r, [8, 12])), pace: l.pace + between(r, [-0.01, 0.01]), poise: 0, sight: 7, wind: between(r, [11, 15]), loot: carries })
    }
  }
}

/**
 * What living in a dungeon makes of one that would else roam: so much faster than its kind, and never slower than so, which is more than the player walks. least and most are as
 * Traits.pace is; surge is how much of a surge (GAITS) is left to it, being fast already; and sight is how far it sees in the room it is in.
 */
export const HUNT = { pace: 1.25, least: 1.15, most: 1.42, surge: 0.5, sight: 12, near: 6 }
export const hunting = (t: Rolled): Rolled => ({ ...t, behavior: 'hunt', pace: Math.max(HUNT.least, Math.min(HUNT.most, t.pace * HUNT.pace)), wind: Infinity, sight: Math.max(t.sight, HUNT.near) })

/**
 * How a mob runs from one moment to the next in a pursuit. It presses on, then surges, then flags, over and over, so that
 * no two chases go alike and none is over until it is over.
 */
export type Gait = 'press' | 'surge' | 'flag'
export const GAITS: Record<Gait, { pace: [number, number]; time: [number, number] }> = {
  press: { pace: [1, 1.14], time: [0.6, 1.3] },
  surge: { pace: [1.3, 1.6], time: [0.6, 1.2] },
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
export const TETHER = { near: 18, far: 30, spur: 1.1, drag: 0.6, abroad: 4.5 }
export const strayedBy = (far: number, abroad: number): number => Math.max(0, Math.min(1, Math.max((far - TETHER.near) / (TETHER.far - TETHER.near), abroad / TETHER.abroad)))
/** How many blows it takes before a mob has had enough of the player, and for how many seconds it then leaves them be. */
export const GRIT = [1, 2, 3] as const
export const SULK = 25

/** For how many seconds of a chase a roamer faster than most keeps that up, and what of it is left to it after that. */
export const BURST = { long: 1.8, then: 1 }

type PaceRule = (m: Traits, c: PaceContext) => number

/** Everything that bears on how fast a mob runs. Each rule is a factor, and they are multiplied together. */
export const PACE_RULES: Record<string, PaceRule> = {
  footing: (_, c) => c.footing,
  tired: (m, c) => (c.running > m.wind ? 0.8 : 1),
  burst: (m, c) => (c.strayed !== null && c.running > BURST.long && m.pace > BURST.then ? BURST.then / m.pace : 1),
  gait: (_, c) => c.gait,
  homeGround: (_, c) => (c.onHomeGround ? 1 : 0.94),
  strayed: (_, c) => (c.strayed === null ? 1 : TETHER.spur + (TETHER.drag - TETHER.spur) * c.strayed),
}

/** A mob's speed at a run just now, as a multiple of the player's walk. */
export const runningPace = (m: Traits, c: PaceContext): number =>
  Object.values(PACE_RULES).reduce((pace, rule) => pace * rule(m, c), m.pace)

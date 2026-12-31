import { type Area, Green, Hurdle, type Site, tileAt } from '../../area.ts'
import type { Sim } from '../../sim.ts'
import { grounded } from '../../sim/body.ts'
import { say } from '../../sim/places.ts'
import type { Actor } from '../../sim/types.ts'
import { stop } from '../../sim/walk.ts'
import { type Deep, freeLink, type Kind, type Link, openLink, put, type Room, shutLink, stand, within } from '../deep.ts'
import { lordly } from './boss.ts'
import { type Drawing, named, spot, wayOf } from './drawing.ts'

// The Rootwood Hall, which is still growing. Its king is an acorn, and will be ready in four hundred years. Four things grow in its
// beds, one of each, and one can carry one at a time: a bean that runs across a pit, a mushroom that throws one over a wider one or
// heaves up whatever lies on it, a bluebell that wakes a door, and a walnut. Planted, each grows at once; pulled up, it is in one's
// hand again; and whoever stands at a bed can call back what is missing from it, so that nothing is ever lost. All of the hall is
// about where to have which of them. The Regent, who minds the throne, has begun to eat it, and the nearer to him, the more is gone.

export type Seed = 'bean' | 'cap' | 'bell' | 'nut'
export const SEEDS: readonly Seed[] = ['bean', 'cap', 'bell', 'nut']
export const CALLED: Record<Seed, string> = { bean: 'runner bean', cap: 'mushroom', bell: 'bluebell', nut: 'walnut' }
/** Where a seed is that is in its bed, or in one's hand. Otherwise it is the number of a plot. */
export const BED = -2, HAND = -1
/** Soil to plant in. That of a pit is on both sides of it, and is one and the same: what grows on the one side comes up on the other as well. */
export interface Plot {
  id: number; kind: 'pit' | 'sleeper' | 'logs' | 'brambles' | 'dam'
  sites: Site[]
  /** The tiles across the pit, a row of three at a time from the first site to the second. */
  rows: number[][]
  link?: Link; door?: Site
  /** Which side it was planted from, how far what is in it has grown, from 0 to 1, and for how long it has been grown. */
  from: 0 | 1; grown: number; since: number
}
export interface Hall {
  at: Record<Seed, number>; plots: Plot[]; beds: Record<Seed, Site>
  /** The pits' tiles, and the last floor the player had under them that wasn't grown. */
  pits: Set<number>; safe: { x: number; y: number }
  did: number; on: boolean
  /** Whether the lord has been beaten: the whole hall has put roots across everything, and nothing sleeps. */
  calm: boolean
}
export const hallOf = (d: Deep) => d.trick as Hall

const DRAWING: Drawing = {
  rooms: {
    porch: { role: 'entry', at: [0, 0], size: [11, 7] },
    potting: { role: 'trick', at: [0, 1], size: [15, 13] },
    boots: { role: 'side', at: [-1, 1], size: [11, 9], foes: 1 },
    seedroom: { role: 'trick', at: [1, 1], size: [13, 11], key: 0, stand: [1, -4] },
    great: { role: 'hall', at: [0, 2], size: [15, 13], walks: true },
    conservatory: { role: 'trick', at: [-1, 2], size: [13, 11], foes: 1 },
    kitchen: { role: 'trick', at: [1, 2], size: [13, 11], key: 1, stand: [1, -4] },
    cradle: { role: 'side', at: [2, 2], size: [11, 9], foes: 1 },
    gallery: { role: 'hall', at: [0, 3], size: [15, 9], foes: 1, walks: true },
    cellar: { role: 'trick', at: [1, 3], size: [13, 11], chest: [5, -4] },
    orangery: { role: 'trick', at: [-1, 3], size: [15, 13], key: 2, stand: [1, -5] },
    council: { role: 'hall', at: [0, 4], size: [15, 11], foes: 1, walks: true },
    solar: { role: 'trick', at: [1, 4], size: [15, 13], chest: [4, 5] },
    dormitory: { role: 'side', at: [-1, 4], size: [11, 9], foes: 1, chest: [-3, -3] },
    workshop: { role: 'side', at: [-2, 2], size: [13, 9], foes: 1 },
    lodging: { role: 'lodger', at: [-2, 3], size: [13, 11] },
    trove: { role: 'trove', at: [-2, 4], size: [11, 7] },
    basin: { role: 'fountain', at: [0, 5], size: [11, 9] },
    throne: { role: 'boss', at: [0, 6], size: [15, 13] },
  },
  ways: [
    ['porch', 'potting'], ['potting', 'boots', undefined, 3], ['potting', 'seedroom', undefined, 3], ['potting', 'great', 'gate0'], ['boots', 'conservatory', 'bolt'],
    ['great', 'conservatory', undefined, 3], ['great', 'kitchen', 'trick', 3], ['kitchen', 'cradle', 'trick', 3], ['great', 'gallery', 'gate1'], ['conservatory', 'workshop', 'trick', 3], ['workshop', 'lodging', 'trick'], ['lodging', 'trove', 'trove'],
    ['gallery', 'cellar'], ['kitchen', 'cellar', 'bolt', 5], ['gallery', 'orangery', undefined, 3], ['gallery', 'council', 'trick'], ['council', 'dormitory', 'trick'], ['dormitory', 'orangery', 'bolt'], ['council', 'solar', undefined, 4], ['council', 'basin', 'gate2'], ['basin', 'throne'],
  ],
  secret: ['cradle', 1],
}

/** Where there is no floor, by rooms: from tile to tile, from their middles. */
const PITS: [room: string, u0: number, v0: number, u1: number, v1: number][] = [
  ['potting', -7, -4, 7, -1], ['seedroom', -6, -2, 6, 1], ['conservatory', -6, -3, 6, 0], ['kitchen', -6, -2, 6, 1], ['cellar', -1, -5, 3, 5],
  ['orangery', -7, -3, 7, 1], ['orangery', -1, 2, 2, 6], ['solar', -7, -1, 7, 2], ['solar', -3, -6, 1, 6],
]
/** Soil at the two edges of a pit. A bean gets across four tiles, and a mushroom throws one over five. */
const EDGES: [room: string, a: [number, number], b: [number, number]][] = [
  ['potting', [0, 0], [0, -5]], ['seedroom', [-2, 2], [-2, -3]], ['conservatory', [3, 1], [3, -4]], ['kitchen', [-3, 2], [-3, -3]], ['cellar', [-2, 0], [4, 0]],
  ['orangery', [3, 4], [-2, 4]], ['orangery', [-4, 2], [-4, -4]], ['solar', [-5, 3], [-5, -2]], ['solar', [-4, -4], [2, -4]], ['solar', [5, -2], [5, 3]],
]
export const LONG = 4
/** Soil beside a door, and what kind of door it is. */
const DOORS: [kind: Plot['kind'], from: string, to: string, u: number, v: number][] = [
  ['sleeper', 'great', 'kitchen', 6, 0], ['sleeper', 'gallery', 'council', 3, -3], ['logs', 'kitchen', 'cradle', 5, 5], ['logs', 'council', 'dormitory', -6, 2], ['brambles', 'conservatory', 'workshop', -5, 5], ['dam', 'workshop', 'lodging', 3, -3],
]
const BEDS: Record<Seed, [room: string, u: number, v: number]> = { bean: ['potting', -4, 1], cap: ['cellar', -5, -3], bell: ['conservatory', 0, -5], nut: ['cradle', 0, 0] }

/** What stands about, by rooms and tiles from their middles. */
const FURNITURE: Record<string, [string, number, number][]> = {
  porch: [['can', -5, 2], ['fern', 5, -3], ['firefly', -5, -1], ['boots', 5, 1], ['boots', 5, 2], ['fern', 5, 3]],
  potting: [['pots', -7, 5], ['pots', -5, 6], ['sacks', -3, 6], ['can', -2, 5], ['shelf', 5, 6], ['pots', 7, 6], ['firefly', 7, 1], ['firefly', -7, 1], ['sacks', 4, 6], ['fern', -6, -6], ['fern', 6, -6]],
  boots: [['boots', -5, -4], ['boots', -4, -4], ['boots', -3, -4], ['boots', 3, -4], ['boots', 4, -4], ['can', 5, -4], ['bench', -4, 0], ['bench', -4, 3], ['firefly', -5, 4], ['chips', 3, 4]],
  seedroom: [['drawers', -5, -5], ['drawers', 4, -5], ['drawers', 6, -5], ['sacks', 6, 5], ['sacks', 4, 5], ['drawers', -6, 5], ['drawers', -4, 5], ['firefly', 6, 2], ['firefly', -6, -4], ['scales', 1, 5]],
  great: [['bench', -4, 5], ['bench', 4, 5], ['bench', -4, -5], ['bench', 4, -5], ['firefly', -7, -6], ['firefly', 7, -6], ['firefly', -7, 6], ['firefly', 7, 6], ['heir', -6, -3], ['heir', 6, -3], ['chips', -6, 1]],
  conservatory: [['orchid', -6, -5], ['orchid', -4, -5], ['orchid', 5, -5], ['palm', 6, -4], ['chair', 5, 5], ['tea', 3, 4], ['palm', 6, 5], ['orchid', -3, 5], ['chips', -4, 4], ['halfchair', 2, 5], ['firefly', 6, 1]],
  kitchen: [['oven', 2, -5], ['oven', 4, -5], ['barrel', -6, -5], ['barrel', -5, -5], ['table', -1, 5], ['table', 0, 5], ['table', 1, 5], ['jam', -6, 5], ['jam', -5, 5], ['firefly', 3, 5], ['firefly', -6, -3]],
  cradle: [['crib', -3, -3], ['blocks', -4, 1], ['scales', 3, -3], ['rattle', 4, 2], ['firefly', -5, -4], ['blocks', 2, 4], ['chair', -4, -1], ['chips', -5, 4], ['firefly', 5, 4]],
  gallery: [['heir', -7, -4], ['heir', 7, -4], ['bench', -4, 3], ['bench', 4, 3], ['easel', -4, -3], ['firefly', 5, -4], ['firefly', -7, 4], ['fern', 7, 4]],
  cellar: [['barrel', -6, 5], ['barrel', -5, 5], ['barrel', -6, 4], ['shrooms', -3, -5], ['shrooms', -6, -5], ['shrooms', -3, 4], ['barrel', 6, -5], ['shrooms', 6, 2], ['jam', -6, 2], ['shrooms', 4, -5]],
  orangery: [['orange', 7, 6], ['orange', 5, 6], ['orange', -7, 6], ['orange', -5, 6], ['orange', -7, 3], ['orange', -7, -6], ['orange', -5, -6], ['orange', 5, -6], ['orange', 7, -6], ['ladder', 4, -5], ['basket', 6, -4], ['firefly', 4, 3], ['basket', -3, 6]],
  council: [['stool', -2, -2], ['stool', 0, -3], ['stool', 2, -2], ['stool', -3, 0], ['stool', 3, 0], ['stool', -2, 2], ['stool', 2, 2], ['round', 0, 0], ['firefly', -7, -5], ['firefly', 7, -5], ['heir', -4, -5], ['heir', 4, -5], ['orchid', -6, 5], ['papers', 5, 0]],
  solar: [['couch', -7, 6], ['orchid', -5, 6], ['orchid', -7, -6], ['palm', -4, -6], ['couch', 6, -6], ['palm', 7, -5], ['orchid', 3, -6], ['palm', 7, 6], ['orchid', 2, 6], ['firefly', -7, -3], ['firefly', 7, 3]],
  dormitory: [['bed', -1, -3], ['bed', 1, -3], ['bed', 3, -3], ['slippers', 0, -2], ['spare', -5, 0], ['spare', -5, 2], ['bed', 3, 3], ['slippers', 2, 2], ['firefly', 5, -4], ['bed', -3, 3]],
  workshop: [['sawhorse', -4, -1], ['logs', -6, -4], ['logs', -5, -4], ['halftable', -4, 3], ['halfchair', -2, 2], ['halfchair', -5, 1], ['chips', 5, -4], ['chips', -6, 4], ['chips', 1, 3], ['chips', -2, -3], ['halfheir', 5, 4], ['logs', 2, 4], ['chips', 4, 4]],
  lodging: [['logs', -6, -5], ['logs', -5, -5], ['logs', 6, -5], ['halfheir', -6, -2], ['halfheir', 6, -2], ['halftable', 5, 3], ['halfchair', -5, 2], ['halfchair', -4, 4], ['chips', 4, -4], ['chips', -4, -4], ['chips', 5, 0], ['chips', -6, 5], ['chips', 3, 5], ['chips', 6, 5], ['stump', -6, 0]],
  basin: [['orchid', -5, -4], ['orchid', 5, -4], ['bench', -4, 3], ['bench', 4, 3], ['fern', -5, 0], ['fern', 5, 0], ['firefly', -5, 4], ['firefly', 5, 4]],
}

/** Whether a seed does anything where it is planted. */
export const suits = (p: Plot, s: Seed): boolean => (p.kind === 'pit' ? (p.rows.length > LONG ? s === 'cap' : s === 'bean') : p.kind === 'sleeper' ? s === 'bell' : p.kind === 'dam' ? s === 'nut' : s === 'cap')
export const inHand = (t: Hall): Seed | null => SEEDS.find(s => t.at[s] === HAND) ?? null
export const planted = (t: Hall, p: Plot): Seed | null => SEEDS.find(s => t.at[s] === p.id) ?? null
/** Whether a pit can be crossed, once everything has grown: on foot, or by being thrown. */
export const crossed = (t: Hall, p: Plot): boolean => p.kind === 'pit' && planted(t, p) !== null && suits(p, planted(t, p)!)

const the = (s: Seed) => `the ${CALLED[s]}`
/** What is said when a seed comes up where it is of no use. */
const VAIN: Record<Seed, (p: Plot) => string> = {
  bean: p => (p.kind === 'pit' ? 'The bean runs, looks down and comes back. Four tiles is as far as it goes, and this pit is wider.' : 'The bean looks for a pit to run across. There is none, so it runs around in a circle.'),
  cap: p => (p.kind === 'pit' ? 'The mushroom thinks this pit is too small to bother with. It only throws people over wide ones.' : 'The mushroom pushes, but there is nothing here for it to lift.'),
  bell: p => (p.kind === 'pit' ? 'The bluebell rings down into the pit. Nobody down there is asleep.' : 'The bluebell rings nicely. Nobody here is asleep.'),
  nut: () => 'A fine little walnut tree. In two hundred years it will be of some use here.',
}
/** What is to be read in the soil of a plot with nothing in it. */
const SOIL: Record<Plot['kind'], string> = {
  pit: 'Good soil. A runner bean planted here would run across the pit.', sleeper: 'Good soil beside a door that is fast asleep. Something that rings would wake it.', logs: 'Good soil under a pile of logs. A mushroom would lift them.',
  brambles: 'Good soil under the brambles. A mushroom would push them out of the way.', dam: 'Good soil, with tooth marks around it. Whoever lives behind this dam can\u2019t leave a fresh tree alone.',
}

/** Whoever stands on what grows across a pit can't pull it up. */
const standsOn = (sim: Sim, p: Plot) => p.rows.some(row => row.includes(tileAt(sim.area, sim.player.x, sim.player.y)))
/** What is in a plot goes into the hand, and what was in the hand into the plot. */
export function tend(sim: Sim, t: Hall, p: Plot, side: 0 | 1) {
  const s = p.sites[side], has = planted(t, p), held = inHand(t)
  if (sim.time - t.did < 0.3) return
  t.did = sim.time
  if (!has && !held) { say(sim, s, p.kind === 'pit' && p.rows.length > LONG ? 'Good soil, but this pit is too wide for a bean. A mushroom planted here would throw you across.' : SOIL[p.kind]); return }
  if (has && standsOn(sim, p)) { say(sim, s, 'You are standing on it. Step off first.'); return }
  if (has) { t.at[has] = HAND; sim.happenAt('catch', s) }
  p.grown = p.since = 0
  if (!held) { say(sim, s, has === 'bean' ? 'The bean rolls itself up in your hand. It enjoyed that.' : `You have ${the(has!)} again. Plant it wherever there is soil.`); return }
  t.at[held] = p.id; p.from = side
  sim.happenAt(held === 'bell' ? 'bell2' : 'unbar', s)
  if (!suits(p, held)) { say(sim, s, VAIN[held](p)); return }
  say(sim, s, held === 'bean' ? 'And off it runs! You can pull it up from either side.' : held === 'cap' ? (p.kind === 'pit' ? 'Up it comes, and another on the far side. Step on it, and hold on to something.' : 'The mushroom pushes, and up it all goes. It stays up for as long as the mushroom does.') : held === 'bell' ? 'The bluebell rings, and rings, and rings\u2026' : 'A tree! Behind the dam, somebody has stopped chewing to listen.')
}
/** At a bed one takes what grows in it, puts it back, or calls it back from wherever it is. */
export function visitBed(sim: Sim, t: Hall, s: Seed) {
  const site = t.beds[s], held = inHand(t)
  if (sim.time - t.did < 0.3) return
  t.did = sim.time
  if (held === s) { t.at[s] = BED; sim.happenAt('thunk', site); say(sim, site, `You put ${the(s)} back to bed.`); return }
  // What one has goes nowhere by itself: it may be the only way back.
  if (held) { say(sim, site, `You already have ${the(held)}, and can carry only one. Plant it somewhere first.`); return }
  const p = t.plots[t.at[s]]
  if (p) { if (standsOn(sim, p)) return; p.grown = p.since = 0 }
  t.at[s] = HAND
  sim.happenAt('catch', site)
  say(sim, site, p ? `${the(s)[0].toUpperCase()}${the(s).slice(1)} hears you, and comes home. You have it.` : s === 'bean' ? 'A runner bean. It is trying to get out of your hand already.' : s === 'cap' ? 'A mushroom with a great deal of spring in it.' : s === 'bell' ? 'A bluebell. It rings when you breathe on it.' : 'A walnut. You can hear something far away start to chew.')
}

export const rootwood: Kind = {
  name: 'rootwood', land: Green, title: 'the keep of the King who is an acorn', rumor: 'You can carry one plant at a time. A bean runs across a pit, a mushroom throws you over a wide one or lifts what is heavy, and a bluebell wakes a door.',
  boss: lordly(Green, 'Quercus the Eventual, an acorn with a crown on, who will be the mightiest oak in the world as soon as there has been time.'),
  drawing: DRAWING,
  build(d, area, r) {
    const t: Hall = { at: { bean: BED, cap: BED, bell: BED, nut: BED }, plots: [], beds: {} as Hall['beds'], pits: new Set(), safe: { ...area.start }, did: -9, on: false, calm: false }
    d.trick = t
    for (const [room, u0, v0, u1, v1] of PITS) { const [x, y] = spot(d, room); for (let j = v0; j <= v1; j++) for (let i = u0; i <= u1; i++) { const k = tileAt(area, x + i, y + j); t.pits.add(k); d.rock[k] = 2; area.hurdle[k] = Hurdle.Pit } }
    const soil = (p: Plot, room: string, u: number, v: number, side: 0 | 1) => {
      const s = put(area, 'Soil', ...spot(d, room, u, v), { piece: 'plot', reach: 1.5, tall: 0.7 }, false)
      s.ex = s.x; s.ey = s.y
      s.prompt = () => { const has = planted(t, p), held = inHand(t); return has && held ? `Swap ${the(has)} for ${the(held)}` : has ? `Pull up ${the(has)}` : held ? `Plant ${the(held)}` : 'Look at the soil' }
      s.act = sim => tend(sim, t, p, side)
      p.sites.push(s)
    }
    for (const [room, a, b] of EDGES) {
      const p: Plot = { id: t.plots.length, kind: 'pit', sites: [], rows: [], from: 0, grown: 0, since: 0 }, du = Math.sign(b[0] - a[0]), dv = Math.sign(b[1] - a[1]), far = Math.abs(b[0] - a[0]) + Math.abs(b[1] - a[1])
      for (let i = 1; i < far; i++) p.rows.push([-1, 0, 1].map(s => tileAt(area, ...spot(d, room, a[0] + du * i + dv * s, a[1] + dv * i + du * s))))
      t.plots.push(p); soil(p, room, a[0], a[1], 0); soil(p, room, b[0], b[1], 1)
    }
    for (const [kind, from, to, u, v] of DOORS) {
      const link = wayOf(d, from, to), a = named(d, from), p: Plot = { id: t.plots.length, kind, sites: [], rows: [], link, from: 0, grown: 0, since: 0 }, off = 1.4
      t.plots.push(p); soil(p, from, u, v, 0)
      const [name, line] = kind === 'sleeper' ? ['Sleeping Door', 'It is snoring. Knocking doesn\u2019t help, and shouting makes it smile. Perhaps something could ring beside it.'] : kind === 'logs' ? ['Pile of Logs', 'Far too heavy to lift. Something that grew up under it could, though.'] : kind === 'brambles' ? ['Brambles', 'They are thick, and they have opinions. Something would have to push them aside from below.'] : ['Dam', 'A dam, built across a doorway. A sign says: \u201cTHE REGENT IS BUSY. Deliveries of fresh trees may be left in the soil outside.\u201d']
      p.door = put(area, name, link.x, link.y, { piece: 'rootdoor', reach: 2.1, tall: 2.2, ex: link.ns ? link.x : link.x + (a.x < link.x ? -off : off), ey: link.ns ? link.y + (a.y < link.y ? -off : off) : link.y, verb: 'Look at', prompt: `Look at the ${name.toLowerCase()}`, lines: [line] }, false)
    }
    for (const s of SEEDS) {
      const [room, u, v] = BEDS[s], site = (t.beds[s] = put(area, `Bed of ${s === 'bean' ? 'Beans' : s === 'cap' ? 'Mushrooms' : s === 'bell' ? 'Bluebells' : 'Walnuts'}`, ...spot(d, room, u, v), { piece: 'bed', reach: 1.7, tall: 1 }))
      site.prompt = () => (t.at[s] === HAND ? `Put ${the(s)} back` : t.at[s] === BED ? `Take ${the(s)}` : `Call ${the(s)} back`)
      site.act = sim => visitBed(sim, t, s)
    }
    // The King's uncle, who came up through the floor of the great hall and has never been asked to leave.
    { const [x, y] = spot(d, 'great'); for (let j = -1; j <= 1; j++) for (let i = -1; i <= 1; i++) area.blocked[tileAt(area, x + i, y + j)] = 1 }
    const notice = (name: string, room: string, u: number, v: number, ...lines: string[]) => put(area, name, ...spot(d, room, u, v), { piece: 'notice', reach: 1.5, tall: 1.5, verb: 'Read', lines })
    notice('Welcome Notice', 'porch', -3, -3, '\u201cYou may carry ONE plant at a time. Plant it in soil, and pull it up again when you need it elsewhere.\u201d', '\u201cHis Majesty is receiving visitors. Please look down.\u201d')
    notice('Note on Beans', 'potting', -2, 2, '\u201cThe runner bean runs across a pit of up to four tiles. Cross on it, then pull it up from the far side and take it with you.\u201d', '\u201cIf you have left it somewhere, call it back at its bed.\u201d')
    notice('Note on the Bluebell', 'conservatory', -2, 2, '\u201cThe bluebell across the pit wakes doors. A door that has been woken stays awake, and will tell you how it slept.\u201d', '\u201cPlease do not wake the door to the kitchen. It has only just gone off. In 1204.\u201d')
    notice('Note on the Mushroom', 'cellar', -4, 2, '\u201cIt lifts what is heavy, and throws people over wide pits. Another one always comes up on the far side, for the way back.\u201d', '\u201cHis Majesty\u2019s aunt stepped on one in spring. We expect her any day.\u201d')
    notice('Height Chart', 'gallery', -2, -4, '\u201cHis Majesty\u2019s height, by years: One inch. One inch. One inch. One inch and a crown.\u201d', '\u201cThe door to the council chamber was put to bed with a story. It was a long one.\u201d')
    notice('Note on the Walnut', 'cradle', 2, -4, '\u201cHis Majesty\u2019s cousin. Do NOT plant it where the Regent can get at it. He eats trees, and never looks what is in the way.\u201d', '\u201cThe Regent is west of the conservatory, behind the brambles. We put the brambles there.\u201d')
    notice('Minutes', 'council', 6, 3, '\u201cItem 1: whether to have a king now. Put off for four hundred years.\u201d', '\u201cItem 2: the table is lower than it was. The Regent says that he has seen nothing, and that it was delicious.\u201d')
    notice('Note on the Solar', 'solar', -6, 3, '\u201cThree pits, two plants, two hands. Remember that a bean can be pulled up from either side.\u201d', '\u201cThe gardener did it with the mushroom in the middle.\u201d')
    notice('Regent\u2019s Order', 'workshop', 4, 0, '\u201cALL FURNITURE is to be handed in for inspection. Signed, Gnaw, Regent.\u201d', '\u201cFresh trees may be planted by the dam. They will be dealt with at once.\u201d')
    for (const [room, all] of Object.entries(FURNITURE)) { const o: Room = named(d, room); for (const [what, u, v] of all) stand(d, area, o, what, Math.floor(o.x) + u, Math.floor(o.y) + v, r, what !== 'chips' && what !== 'slippers') }
  },
  step(d, sim, dt) {
    const t = hallOf(d), p = sim.player, { area } = sim
    if (!t.calm && sim.beaten.has(d.end)) { t.calm = true; for (const o of t.plots) if (o.link && !o.link.open) openLink(sim, o.link, 'crumble') }
    // Whoever clicks on what has grown at a pit means to go across, and not to pull it up: that is for the key, and for the other button beside it.
    const goes = sim.path.length ? t.plots.find(o => o.kind === 'pit' && o.sites.includes(sim.errand as Site)) : undefined
    if (goes && crossed(t, goes)) sim.errand = null
    let onto: { x: number; y: number } | null = null, thrown = null as Site | null, on = false
    for (const o of t.plots) {
      const s = planted(t, o), does = !!s && suits(o, s), was = o.grown
      if (s) { o.grown = Math.min(1, o.grown + dt / (s === 'bean' ? 1.1 : 0.6)); if (o.grown >= 1) o.since += dt }
      if (o.kind === 'pit') {
        const n = o.rows.length, ran = does && s === 'bean' ? o.grown * (n + 0.4) : 0
        o.rows.forEach((row, i) => { const holds = t.calm || ran > (o.from ? n - 1 - i : i) + 0.6; for (const k of row) area.hurdle[k] = holds ? Hurdle.None : Hurdle.Pit })
        if (does && s === 'bean' && Math.floor(was * (n + 0.4) + 0.4) !== Math.floor(ran + 0.4)) sim.happenAt('tick', o.sites[o.from])
        if (does && s === 'cap' && !t.calm) for (const e of [0, 1] as const) {
          const a = o.sites[e], b = o.sites[1 - e], far = Math.hypot(b.x - a.x, b.y - a.y)
          if (Math.hypot(p.x - a.x, p.y - a.y) > 0.55) continue
          on = true
          if (o.grown >= 1) { onto = { x: b.x + ((b.x - a.x) / far) * 0.95, y: b.y + ((b.y - a.y) / far) * 0.95 }; thrown = a }
        }
        continue
      }
      const link = o.link!
      if (t.calm) continue
      if (o.kind === 'logs' || o.kind === 'brambles') {
        if (does && o.grown >= 1 && !link.open) { openLink(sim, link); sim.happenAt('unbar', { x: link.x, y: link.y, region: Green }) }
        // It never comes down on anybody.
        else if (!does && link.open && ![p, ...sim.actors].some(a => within(link, a.x, a.y, 0.4))) { shutLink(area, link); sim.happenAt('stampdown', { x: link.x, y: link.y, region: Green }) }
      } else if (does && !link.open && o.grown >= 1) {
        const beat = (n: number) => o.since >= n && o.since - dt < n
        if (o.kind === 'sleeper') { for (let i = 0; i < 4; i++) if (beat(0.1 + i * 0.22)) sim.happenAt(`bell${i + 1}` as 'bell1', o.sites[0]); if (beat(1.1)) sim.happenAt('yawn', { x: link.x, y: link.y, region: Green }); if (o.since >= 1.6) { open(sim, o); say(sim, o.sites[0], 'The door is awake. It says that it was only resting its eyes, and that you may go through.') } }
        else { for (let i = 0; i < 5; i++) if (beat(0.2 + i * 0.28)) sim.happenAt('chatter', o.sites[0]); if (o.since >= 1.8) { open(sim, o); t.at.nut = BED; o.grown = o.since = 0; say(sim, o.sites[0], 'He has eaten the tree, and most of his own dam with it. The way north is open.') } }
      }
    }
    // A mushroom throws whoever steps on it, but not somebody who stood there while it grew.
    if (onto && thrown && !t.on && !sim.blown && p.mood !== 'fallen' && p.z < 0.3) { stop(sim); sim.blown = { x: p.x, y: p.y, t: 0, to: onto }; sim.happenAt('flutter', thrown) }
    t.on = on
    tread(sim, t)
  },
  entered(d, sim) { hallOf(d).safe = { x: sim.player.x, y: sim.player.y } },
  save: d => { const t = hallOf(d); return { at: { ...t.at }, from: t.plots.map(p => p.from), open: t.plots.map(p => !!p.link?.open), calm: t.calm } },
  load(d, area, saved) {
    const t = hallOf(d), s = saved as { at: Hall['at']; from: (0 | 1)[]; open: boolean[]; calm: boolean }
    Object.assign(t.at, s.at); t.calm = s.calm
    settle(t, area)
    t.plots.forEach((p, i) => { p.from = s.from[i] ?? 0; if (p.link && s.open[i]) { freeLink(area, p.link); if (p.kind === 'sleeper' || p.kind === 'dam') area.sites = area.sites.filter(x => x !== p.door) } })
  },
}

/** Everything as it is once it has grown: for a hall that is taken up again, and for whoever wants to know what could be. */
export function settle(t: Hall, area: Area) {
  for (const p of t.plots) { const s = planted(t, p); p.grown = s ? 1 : 0; p.since = s ? 9 : 0; for (const row of p.rows) for (const k of row) area.hurdle[k] = t.calm || (s === 'bean' && suits(p, s)) ? Hurdle.None : Hurdle.Pit }
}
function open(sim: Sim, p: Plot) { openLink(sim, p.link!, p.kind === 'dam' ? 'crumble' : undefined); sim.area.sites = sim.area.sites.filter(s => s !== p.door) }

/** The last floor that somebody stood on that hadn't grown there: it is there that a pit puts them back. */
const firm = new WeakMap<Actor, { x: number; y: number }>()
function tread(sim: Sim, t: Hall) {
  const p = sim.player, { area } = sim
  if (!sim.blown && p.mood !== 'fallen') { if (t.pits.has(tileAt(area, p.x, p.y))) { p.safeX = t.safe.x; p.safeY = t.safe.y } else if (grounded(sim, p)) t.safe = { x: p.x, y: p.y } }
  for (const a of sim.actors) {
    if (!t.pits.has(tileAt(area, a.x, a.y))) { if (a.mood !== 'fallen') firm.set(a, { x: a.x, y: a.y }); continue }
    const f = firm.get(a) ?? { x: a.hx, y: a.hy }
    a.safeX = f.x; a.safeY = f.y
  }
}

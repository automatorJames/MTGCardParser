import { type Area, Black, Hurdle, type Site, SOLID } from '../../area.ts'
import type { Sim } from '../../sim.ts'
import { say } from '../../sim/places.ts'
import { type Deep, every, freeLink, type Kind, type Link, openLink, put, roomAt, within } from '../deep.ts'
import { lordly } from './boss.ts'
import { type Drawing, named, wayOf } from './drawing.ts'

// The Bone Keep, where everybody is in the best of health, and nobody is to say otherwise. Two kinds of flame burn in it. Near a cold
// one bones remember what they were, and hold together: as a bridge, for as long as the flame is near. A warm one lets go the doors
// of teeth, which have been clenched since the heating failed. One carries either on a torch from a brazier that burns to a bowl that
// doesn't, before it burns down, falls down a hole or is blown out; or one walks along with somebody who has a candle of their own.

export type Flame = 'cold' | 'warm'
/** Something with a flame in it or for one. A brazier always burns, and with the same; a bowl burns with what it was last lit with. */
export interface Fire { site: Site; brazier: boolean; flame: Flame | null; /** The door of teeth beside it, which it opens. */ jaw: Link | null; used: number }
/** Where it blows across a room now and then, from the north wall. */
export interface Draft { x0: number; y0: number; x1: number; y1: number; late: number }
/** A footman, who goes to and fro over a hole with a cold candle under glass, for whoever wishes to cross. */
export interface Footman { x0: number; x1: number; y: number; /** How far along he is, which way he is bound, and how long he has stood. */ x: number; way: 1 | -1; stood: number; room: number }
export interface Court {
  fires: Fire[]; drafts: Draft[]; footmen: Footman[]
  /** The tiles that are bones, and whether each holds just now. */
  bones: Map<number, boolean>
  /** What the player carries, for how many seconds yet, and where. */
  torch: { flame: Flame; left: number; x: number; y: number } | null
  /** Seconds that it has been blowing by turns. */
  clock: number
  /** The last ground under the player that isn't bones. */
  bank: { x: number; y: number } | null
  /** The King has gone to bed: whatever is bones holds, and nothing blows. */
  risen: boolean
  /** What the player has been told once, and how long nobody could have done them anything, by which a duel is noticed. */
  told: Set<string>
  shield: number
  /** When a torch last went out, for a wisp of smoke. */
  out: { x: number; y: number; at: number }
}
export const courtOf = (d: Deep) => d.trick as Court

const DRAWING: Drawing = {
  rooms: {
    gate: { role: 'entry', at: [0, 0], size: [11, 7] },
    vestibule: { role: 'trick', at: [0, 1], size: [13, 9] },
    banquet: { role: 'hall', at: [0, 2], size: [15, 13], foes: 1, walks: true },
    crossing: { role: 'trick', at: [-1, 2], size: [13, 11] },
    ward: { role: 'side', at: [-2, 2], size: [11, 9], key: 0 },
    cards: { role: 'side', at: [-1, 1], size: [13, 9], foes: 1, chest: [5, 2] },
    drafts: { role: 'trick', at: [1, 2], size: [15, 11] },
    kitchen: { role: 'side', at: [2, 2], size: [11, 11], key: 1, foes: 1 },
    wardrobe: { role: 'side', at: [1, 1], size: [15, 9], foes: 1, chest: [6, 0] },
    court: { role: 'hall', at: [0, 3], size: [15, 11], foes: 2, walks: true },
    portraits: { role: 'trick', at: [1, 3], size: [15, 11] },
    surgery: { role: 'lodger', at: [2, 3], size: [13, 11] },
    trove: { role: 'trove', at: [2, 4], size: [11, 7] },
    bedroom: { role: 'trick', at: [-1, 3], size: [15, 11] },
    closet: { role: 'side', at: [-2, 3], size: [9, 7], chest: [-2, 0] },
    chapel: { role: 'hall', at: [0, 4], size: [15, 13], foes: 1, walks: true },
    ossuary: { role: 'trick', at: [-1, 4], size: [15, 13] },
    vault: { role: 'side', at: [-2, 4], size: [11, 9], key: 2 },
    study: { role: 'side', at: [1, 4], size: [15, 9], foes: 1, chest: [6, 0] },
    basin: { role: 'fountain', at: [0, 5], size: [11, 9] },
    throne: { role: 'boss', at: [0, 6], size: [15, 13] },
  },
  ways: [
    ['gate', 'vestibule'], ['vestibule', 'banquet', 'trick'],
    ['banquet', 'crossing'], ['crossing', 'ward'], ['crossing', 'cards', undefined, -5], ['vestibule', 'cards', 'bolt'],
    ['banquet', 'drafts'], ['drafts', 'kitchen', 'trick'], ['drafts', 'wardrobe', undefined, -6], ['vestibule', 'wardrobe', 'bolt'],
    ['banquet', 'court', 'gate0'], ['court', 'portraits'], ['portraits', 'surgery', 'trick'], ['surgery', 'trove', 'trove'],
    ['court', 'bedroom'], ['bedroom', 'closet', 'trick'],
    ['court', 'chapel', 'gate1'], ['chapel', 'ossuary'], ['ossuary', 'vault', 'trick'], ['bedroom', 'ossuary', 'bolt', -6], ['chapel', 'study'], ['portraits', 'study', 'bolt', -6],
    ['chapel', 'basin', 'gate2'], ['basin', 'throne'],
  ],
  secret: ['kitchen', 1],
}
/** The doors of teeth, each by the room its bowl is in. */
const JAWS: [string, string][] = [['vestibule', 'banquet'], ['drafts', 'kitchen'], ['portraits', 'surgery'], ['bedroom', 'closet'], ['ossuary', 'vault']]

/**
 * The rooms, seen from above, a letter to a tile. ~ is a hole, = is bones over one; W and C are braziers with a warm and a cold flame, o is
 * a bowl by itself and O one beside a door of teeth. The other letters are only to be looked at (DRESS).
 */
const PLANS: Record<string, string[]> = {
  gate: ['u.......f.u', '...........', '...........', '...........', '...........', '...........', 'l.........l'],
  vestibule: ['u...O.......u', '.............', '.............', '.............', '.............', '.............', '..W..........', '.............', 'h.h.......h.f'],
  banquet: ['u..W........u..', '..s..s...s..s..', '..tttt...tttt..', '...............', '...............', '...............', '...............', '...............', '...............', '..s..s...s..s..', '..tttt...tttt..', '...............', 'l.............l'],
  crossing: ['p..~~~~~~~..p', '...~~~~~~~...', '...~~~~~~~...', 'C..~~~~~~~..C', '...=======...', '...=======...', '...=======...', '...~~~~~~~...', '...~~~~~~~...', '...~~~~~~~...', '...~~~~~~~..p'],
  ward: ['b.x...i.b.l', '...........', 'b..........', '...........', 'b..........', '...........', 'b..........', '...........', '..b.f.f.b.l'],
  cards: ['....k.k.k.k.l', '.............', '.............', '.............', '.............', '.............', '.............', '.............', 'l.k.k.k.k...f'],
  drafts: ['p....p.~~p....p', '.......~~......', '.......~~......', '.......~~.....O', '.......~~......', '.......~~......', '.......~~......', '.......~~......', '.......~~......', '.......~~......', '.....p.~~p....p'],
  kitchen: ['e.e...j....', '...........', 'q..........', '...........', '...........', '...........', '...........', '...........', '..ttt......', '...........', 'q.q...eq...'],
  wardrobe: ['...gg~~~~~~~..C', '.....~~~~~~~...', '.....~~~~~~~...', '.....=======...', '.....=======...', '.....=======...', '.....~~~~~~~...', '.....~~~~~~~...', 'g.Cg.~~~~~~~g.g'],
  court: ['v..W.......C..v', '...............', '.v...........v.', '...............', '...............', '...............', '...............', '...............', '.v...........v.', '...............', 'v..h.......h..v'],
  portraits: ['...~~~~~~~~~..u', '...~~~~~~~~~...', '...~~~~~~~~~...', '...~~~~~~~~~..O', '...=========...', '...=========...', '...=========...', '...~~~~~~~~~...', '...~~~~~~~~~...', '...~~~~~~~~~...', 'h.h~~~~~~~~~h.h'],
  surgery: ['x.y.z...z.y.x', '.............', '.............', '............y', '.............', '.............', '.............', '............y', '.............', '.............', 'i..i.....i..i'],
  bedroom: ['...f~~~~~~~l..l', '....~~~~~~~....', '....~~~~~~~....', 'O..o~~~~~~~o...', '....=======....', '....=======....', '....=======....', '....~~~~~~~....', '....~~~~~~~....', 'C...~~~~~~~...d', 'l..f~~~~~~~f...'],
  closet: ['v.vlv.v.v', '.........', '.........', '.........', '.........', '.........', 'v.v.v.v.l'],
  chapel: ['l.W.w.....w.C.l', '...............', '...............', '..aaa.....aaa..', '...............', '...............', '...............', '...............', '...............', '..aaa.....aaa..', '...............', '..aaa.....aaa..', 'f.............f'],
  ossuary: ['...~~~~~~~~r..r', '...~~~~~~~~....', '...~~~~~~~~....', '...~~~~~~~~....', 'O..~~~~~~~~....', '...========....', '...========....', '...========....', '...~~~~~~~~....', '...~~~~~~~~....', '...~~~~~~~~....', '...~~~~~~~~....', '...~~~~~~~~r..r'],
  vault: ['c.l....l..c', '...........', 'c..........', '...........', 'c..........', '...........', 'c..........', '...........', 'l.c.f.f.c.l'],
  study: ['...n~~.ln~~.n.l', '....~~...~~....', '....~~...~~....', '....~~...~~....', '....~~...~~....', '....~~...~~....', '....~~...~~....', '....~~...~~....', '...n~~.n.~~.n.n'],
  basin: ['l.........l', '...........', '...........', '...........', '...........', '...........', '...........', '...........', 'f.........f'],
}
const DRESS: Record<string, string> = { a: 'pew', b: 'bed', c: 'coffin', d: 'fourposter', e: 'stove', f: 'flowers', g: 'robes', h: 'chair', i: 'screen', j: 'cauldron', k: 'cards', l: 'candles', n: 'letters', p: 'palm', q: 'barrel', r: 'bones', s: 'guest', t: 'table', u: 'armor', v: 'courtier', w: 'crutches', x: 'chart', y: 'jars', z: 'cabinet' }
/** Where it blows: the room, from which column to which, and how much later than the others. */
const DRAFTS: [string, number, number, number][] = [['drafts', 3, 4, 0], ['drafts', 11, 12, 1.8], ['wardrobe', 8, 9, 0], ['ossuary', 6, 7, 0.9]]
/** Who walks where: the room, from which column to which, and in which row. */
const FOOTMEN: [string, number, number, number][] = [['portraits', 3, 11, 5], ['ossuary', 3, 10, 6]]

/** How long a torch burns, and how near bones must be to one, to a flame that stands, and to a footman's candle. */
export const LASTS = 18
const HAND = 2.7, STANDS = 3.6, CANDLE = 2.6
/** It blows for so many seconds out of so many. */
const EVERY = 3.6, BLOWS = 1.3
/** How fast a footman goes, how long he stands first, or stays for somebody who is still on the bones, and how long it has to be quiet before he will walk through a draft. */
const PACE = 2.4, STANDING = 0.7, LINGERS = 2.2, QUIET = 1.9

/** How far a draft is in its round: below BLOWS it blows. */
const round = (t: Court, o: Draft) => (t.clock + o.late) % EVERY
/** How hard it blows there now, from 0 to 1. */
export const blowing = (t: Court, o: Draft): number => { const at = round(t, o); return t.risen || at > BLOWS ? 0 : Math.min(1, at * 5, (BLOWS - at) * 5) }
export const inDraft = (o: Draft, x: number, y: number) => within(o, x, y)

/** Every bone as the flames have it now: ground to walk on, or a hole. Says which let go. */
export function settle(d: Deep, area: Area): number[] {
  const t = courtOf(d), gone: number[] = [], cold: [number, number, number][] = []
  for (const f of t.fires) if (f.flame === 'cold') cold.push([f.site.x, f.site.y, STANDS])
  for (const f of t.footmen) cold.push([f.x, f.y, CANDLE])
  if (t.torch?.flame === 'cold') cold.push([t.torch.x, t.torch.y, HAND])
  for (const [k, was] of t.bones) {
    const x = (k % area.w) + 0.5, y = Math.floor(k / area.w) + 0.5, holds = t.risen || cold.some(([u, v, r]) => (u - x) ** 2 + (v - y) ** 2 < r * r)
    if (holds === was) continue
    t.bones.set(k, holds)
    area.hurdle[k] = holds ? Hurdle.None : Hurdle.Pit
    if (!holds) gone.push(k)
  }
  return gone
}

/** The nearest ground that isn't bones. */
function ashore(d: Deep, area: Area, x: number, y: number): { x: number; y: number } {
  const { bones } = courtOf(d), i = Math.floor(x), j = Math.floor(y)
  let best = Infinity, at = { ...area.start }
  for (let v = -8; v <= 8; v++) for (let u = -8; u <= 8; u++) {
    const a = i + u + 0.5, b = j + v + 0.5, k = (j + v) * area.w + i + u, far = Math.hypot(a - x, b - y)
    if (far < best && d.rock[k] === 0 && !area.blocked[k] && !area.hurdle[k] && !bones.has(k)) { best = far; at = { x: a, y: b } }
  }
  return at
}

function quench(d: Deep, sim: Sim, why: string | null) {
  const t = courtOf(d), p = sim.player
  if (!t.torch) return
  t.torch = null
  t.out = { x: p.x, y: p.y, at: sim.time }
  sim.happenAt('puff', p)
  if (why && !t.told.has(why)) { t.told.add(why); sim.notice = why }
}

const WORDS: Record<Flame, string> = { cold: 'Your torch burns cold, for 18 seconds. Bones near it hold together.', warm: 'Your torch burns warm, for 18 seconds. In the bowl beside a door of teeth it opens the door.' }

/** Takes a flame from what burns, or gives one to what doesn't, or not with that one. */
export function use(d: Deep, sim: Sim, f: Fire) {
  const t = courtOf(d), { torch } = t, tell = (words: string) => { if (!t.told.has(words)) { t.told.add(words); say(sim, f.site, words) } }
  if (sim.time - f.used < 0.4) return
  f.used = sim.time
  if (t.risen) { say(sim, f.site, 'The King has gone to lie down. Until he is up again every bridge holds, and every door is open.'); return }
  if (takes(f, t)) {
    t.torch = { flame: f.flame!, left: LASTS, x: sim.player.x, y: sim.player.y }
    sim.happenAt('kindle', f.site)
    if (!t.told.has(f.flame!)) { t.told.add(f.flame!); sim.notice = WORDS[f.flame!] }
    return
  }
  if (!torch) { say(sim, f.site, 'This bowl is out. Light a torch at a brazier, and bring the flame here before it burns down.'); return }
  f.flame = torch.flame
  sim.happenAt('kindle', f.site)
  if (!f.jaw) { tell(f.flame === 'cold' ? 'The bones near this bowl hold together now, for as long as it burns cold.' : 'It burns warm. That is nice, but bones only hold together near a cold flame.'); return }
  if (f.flame === 'cold') { say(sim, f.site, 'The teeth only chatter. It takes a warm flame to open this door.'); sim.happenAt('chatter', { x: f.jaw.x, y: f.jaw.y, region: Black }); return }
  openLink(sim, f.jaw, 'yawn')
  say(sim, f.site, '\u201cAaah.\u201d The jaw lets go, and the door is open for good.')
}
/** Whether one would take a flame from it, and not give it one. */
const takes = (f: Fire, t: Court) => f.flame !== null && (f.brazier || !t.torch || t.torch.flame === f.flame || !!f.jaw?.open)

/** A footman comes over for whoever waits on the other side, sets off once somebody is beside him, and comes back for them if they aren't. He knows about drafts. */
function goes(d: Deep, sim: Sim, f: Footman, dt: number) {
  const t = courtOf(d), p = sim.player, end = f.way > 0 ? f.x1 : f.x0, firm = within(d.rooms[f.room], p.x, p.y, 2) && !t.bones.has(Math.floor(p.y) * sim.area.w + Math.floor(p.x)) && p.z === 0
  if (t.risen) return
  if (f.x === end) {
    const beside = Math.hypot(p.x - f.x, p.y - f.y) < 2.1, over = firm && Math.abs(p.x - f.x) > Math.abs(f.x1 - f.x0) / 2
    f.stood = beside || over ? f.stood + dt : 0
    if (f.stood > (firm ? STANDING : LINGERS)) { f.way = f.way > 0 ? -1 : 1; f.stood = 0 }
    return
  }
  if (firm && (p.x - f.x) * f.way < -3) { f.way = f.way > 0 ? -1 : 1; return }
  const next = f.x + f.way * PACE * dt, wind = t.drafts.find(o => within(o, next + f.way * 0.7, f.y) && !within(o, f.x + f.way * 0.4, f.y))
  if (wind && (round(t, wind) < BLOWS || EVERY - round(t, wind) < QUIET)) return
  f.x = f.way > 0 ? Math.min(end, next) : Math.max(end, next)
}

export const bones: Kind = {
  name: 'bones', land: Black, title: 'the keep of a king in perfect health', rumor: 'Bones hold together near a cold flame, and doors of teeth open for a warm one. Carry them by torch, and mind the drafts.',
  boss: lordly(Black, 'King Ossric the Hale, who has never looked better. He has been dead for three hundred years, and nobody dares to tell him.'),
  drawing: DRAWING,
  build(d, area, r) {
    const t: Court = { fires: [], drafts: [], footmen: [], bones: new Map(), torch: null, clock: 0, bank: null, risen: false, told: new Set(), shield: 0, out: { x: 0, y: 0, at: -9 } }
    d.trick = t
    for (const [room, rows] of Object.entries(PLANS)) {
      const o = named(d, room), jaw = JAWS.find(([a]) => a === room)
      rows.forEach((row, j) => [...row].forEach((c, i) => {
        const x = o.x0 + i, y = o.y0 + j, k = y * area.w + x
        if (c === '~' || c === '=') area.hurdle[k] = Hurdle.Pit
        if (c === '=') t.bones.set(k, false)
        if ('WCoO'.includes(c)) {
          const brazier = c === 'W' || c === 'C', flame = c === 'W' ? 'warm' as const : c === 'C' ? 'cold' as const : null
          const f: Fire = { site: put(area, brazier ? (flame === 'warm' ? 'Warm Brazier' : 'Cold Brazier') : 'Bowl', x + 0.5, y + 0.5, { piece: brazier ? 'brazier' : 'bowl', reach: 1.6, tall: 1.7 }), brazier, flame, jaw: c === 'O' ? wayOf(d, ...jaw!) : null, used: -9 }
          f.site.prompt = () => (t.risen ? undefined : takes(f, t) ? (t.torch?.flame === f.flame ? 'Light your torch afresh' : `Light a torch with the ${f.flame} flame`) : t.torch ? `Light the bowl with the ${t.torch.flame} flame` : 'Look at the bowl')
          f.site.act = sim => use(d, sim, f)
          t.fires.push(f)
        }
        if (DRESS[c]) { d.stands.push({ what: DRESS[c], x: x + 0.5, y: y + 0.5, v: r() }); area.blocked[k] = SOLID }
      }))
    }
    for (const [room, a, b, late] of DRAFTS) { const o = named(d, room); t.drafts.push({ x0: o.x0 + a, x1: o.x0 + b, y0: o.y0, y1: o.y1, late }) }
    for (const [room, a, b, row] of FOOTMEN) { const o = named(d, room); t.footmen.push({ x0: o.x0 + a + 0.5, x1: o.x0 + b + 0.5, y: o.y0 + row + 0.5, x: o.x0 + b + 0.5, way: 1, stood: 0, room: o.id }) }
    const notice = (name: string, room: string, i: number, j: number, lines: string[]) => { const o = named(d, room); put(area, name, o.x0 + i + 0.5, o.y0 + j + 0.5, { piece: 'notice', reach: 1.5, tall: 1.5, verb: 'Read', lines }) }
    notice('Bulletin', 'gate', 2, 0, ['\u201cA torch burns for 18 seconds. A fall, a draft or a duel puts it out. There are braziers in most rooms.\u201d', '\u201cThe King is in PERFECT HEALTH. Visitors will not mention his ribs, nor count them.\u201d'])
    notice('Door Notice', 'vestibule', 8, 0, ['\u201cOur doors have clenched their teeth since the heating failed. Light the bowl beside one with a WARM flame.\u201d', '\u201cOnce it has said \u2018aah\u2019 it stays open. Kindly do not look at its tonsils.\u201d'])
    notice('Mind the Bones', 'crossing', 11, 0, ['\u201cThis bridge is made of bones. They only hold together near a COLD flame, so carry one across.\u201d', '\u201cNobody knows whose they are. We have asked the King, and he says that he has all of his.\u201d'])
    notice('Portrait Label', 'portraits', 1, 9, ['\u201cPlease walk WITH the footman. The bones hold together near his candle, and only there.\u201d', '\u201cThe door on the far side is the doctor\u2019s. No patient has ever come back to complain.\u201d'])
    settle(d, area)
  },
  step(d, sim, dt) {
    const t = courtOf(d), p = sim.player, { area } = sim
    t.clock += dt
    if (!t.risen && sim.beaten.has(d.end)) { ends(d, area, l => openLink(sim, l)); t.torch = null }
    // After a duel nobody can touch one for a while, and by then the torch is out.
    if (sim.shield > t.shield + 1) quench(d, sim, 'Your torch went out during the duel. Light another at a brazier.')
    t.shield = sim.shield
    for (const f of t.footmen) goes(d, sim, f, dt)
    const { torch } = t
    if (torch) {
      Object.assign(torch, { x: p.x, y: p.y })
      if (p.mood === 'fallen') quench(d, sim, null)
      else if ((torch.left -= dt) <= 0) quench(d, sim, 'Your torch has burned down. Light another at a brazier.')
      else if (t.drafts.some(o => blowing(t, o) > 0.5 && inDraft(o, p.x, p.y))) quench(d, sim, 'A draft blew your torch out! It blows and stops by turns, so wait until it has just stopped.')
      else if (torch.left < 5 && every(sim, dt, 1)) sim.happenAt('tick', p)
    }
    const near = roomAt(d, p.x, p.y)
    for (const o of t.drafts) if (!t.risen && near && within(near, o.x0 + 0.5, o.y0 + 0.5) && round(t, o) < dt) sim.happenAt('gust', { x: (o.x0 + o.x1 + 1) / 2, y: p.y, region: Black })
    const gone = settle(d, area)
    if (gone.length) {
      const lost = new Set(gone)
      for (const a of sim.actors) if (lost.has(Math.floor(a.y) * area.w + Math.floor(a.x))) { const to = ashore(d, area, a.x, a.y); Object.assign(a, { x: to.x, y: to.y, z: 0, vx: 0, vy: 0, hx: to.x, hy: to.y, tx: to.x, ty: to.y, safeX: to.x, safeY: to.y, route: [] }) }
    }
    const k = Math.floor(p.y) * area.w + Math.floor(p.x)
    if (p.z === 0 && p.mood !== 'fallen' && !sim.blown && !area.hurdle[k] && !area.blocked[k] && !t.bones.has(k)) t.bank = { x: p.x, y: p.y }
    // Whoever falls climbs out on firm ground, for the bones may not be there any more.
    if (p.mood === 'fallen') { const to = t.bank ?? ashore(d, area, p.x, p.y); p.safeX = to.x; p.safeY = to.y }
  },
  entered(d, sim) { const t = courtOf(d); t.shield = sim.shield; if (sim.beaten.has(d.end) && !t.risen) ends(d, sim.area, l => freeLink(sim.area, l)) },
  struck(d, sim, touched) { for (const f of courtOf(d).fires) if (touched(f.site.x, f.site.y)) use(d, sim, f) },
  save: d => { const { fires, footmen, torch, clock, told, bank } = courtOf(d); return { fires: fires.map(f => f.flame), footmen: footmen.map(f => [f.x, f.way, f.stood]), torch, clock, told: [...told], bank } },
  load(d, area, saved) {
    const t = courtOf(d), s = saved as { fires: (Flame | null)[]; footmen: [number, 1 | -1, number][]; torch: Court['torch']; clock: number; told: string[]; bank: Court['bank'] }
    t.fires.forEach((f, i) => { if (!f.brazier) f.flame = s.fires[i] ?? null; if (f.jaw && f.flame === 'warm') freeLink(area, f.jaw) })
    t.footmen.forEach((f, i) => { const o = s.footmen[i]; if (o) [f.x, f.way, f.stood] = o })
    Object.assign(t, { torch: s.torch, clock: s.clock, told: new Set(s.told), bank: s.bank })
    settle(d, area)
  },
}
/** With the King in bed nobody has to pretend any longer. */
function ends(d: Deep, area: Area, open: (l: Link) => void) { const t = courtOf(d); t.risen = true; for (const f of t.fires) if (f.jaw) { f.flame = 'warm'; open(f.jaw) } settle(d, area) }

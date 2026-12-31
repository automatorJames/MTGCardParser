import { type Area, Blue, Hurdle, type Site, SOLID } from '../../area.ts'
import type { Sim } from '../../sim.ts'
import { say } from '../../sim/places.ts'
import { setFree, stop } from '../../sim/walk.ts'
import { type Deep, every, freeLink, type Kind, type Link, openLink, put, within } from '../deep.ts'
import { lordly } from './boss.ts'
import { type Drawing, named, wayOf } from './drawing.ts'

// The Tidal Spire, where eight arms sit in parliament and the sea comes and goes by their leave. There is one water in the whole
// keep, and it stands at a low, a middle or a high mark. Everything that floats is painted with one of the three: with the water at
// that mark it is level with the floor and is a bridge, with less it lies down in the wet, and with more it stands up as a wall.
// Wheels bring the water to a mark and leave it there; a pump or a plug does so for a few seconds.

export type Mark = 0 | 1 | 2
export const MARKS = ['low', 'middle', 'high'] as const
/** Something afloat: its tiles from one corner to the other, and the way it fills, if it does. */
export interface Float { x0: number; y0: number; x1: number; y1: number; mark: Mark; link: Link | null }
/** What moves the water, and to which mark. The one at a desk whose wheel is out can't, until a committee has seen to it. */
export interface Wheel { site: Site; how: 'wheel' | 'pump' | 'plug'; mark: Mark; desk: boolean; turned: number }
/** An arm that may be raised, for the ayes. */
export interface Aye { site: Site; up: boolean; since: number }
export interface Tide {
  mark: Mark
  /** Where the water is on its way there. */
  level: number
  /** Where it goes back to of itself, and in how many seconds, once somebody has pumped. */
  back: Mark | null
  left: number
  /** Whether the middle wheels at the desks work. */
  green: boolean
  floats: Float[]; wheels: Wheel[]; ayes: Aye[]
  /** The door that is put to the vote. */
  vote: Link
  /** With their Speaker beaten the House has risen: everything afloat stays level with the floor. */
  risen: boolean
  /** Whether it has come to rest since anybody looked. */
  rests: boolean
  /** The last ground the player stood on that doesn't float. */
  bank: { x: number; y: number } | null
}
export const tideOf = (d: Deep) => d.trick as Tide

const DRAWING: Drawing = {
  rooms: {
    gate: { role: 'entry', at: [0, 0], size: [11, 7] },
    waiting: { role: 'trick', at: [0, 1], size: [13, 11] },
    well: { role: 'trick', at: [0, 2], size: [15, 13], chest: [0, 0] },
    records: { role: 'trick', at: [-1, 2], size: [11, 11], foes: 1 },
    drying: { role: 'side', at: [-2, 2], size: [11, 9], key: 0 },
    cloaks: { role: 'side', at: [-1, 1], size: [11, 9], foes: 1 },
    ninth: { role: 'lodger', at: [-2, 1], size: [13, 11] },
    trove: { role: 'trove', at: [-2, 0], size: [11, 7] },
    jury: { role: 'trick', at: [1.2, 2], size: [15, 11], chest: [0, -5] },
    gallery: { role: 'side', at: [2.2, 2], size: [11, 11], key: 1, foes: 1 },
    robing: { role: 'side', at: [1.2, 1], size: [11, 9], foes: 1 },
    court: { role: 'hall', at: [0, 3], size: [15, 11], foes: 2, walks: true },
    clerks: { role: 'hall', at: [1, 3], size: [11, 9], foes: 1, walks: true },
    whip: { role: 'side', at: [-1, 3], size: [11, 9], key: 2 },
    chamber: { role: 'hall', at: [0, 4], size: [15, 13], foes: 1, walks: true },
    pumps: { role: 'trick', at: [-1.2, 4], size: [15, 11], chest: [-6, 3] },
    committee: { role: 'trick', at: [1.2, 4], size: [15, 11] },
    tea: { role: 'side', at: [2.3, 4], size: [13, 9] },
    basin: { role: 'fountain', at: [0, 5], size: [11, 9] },
    throne: { role: 'boss', at: [0, 6], size: [15, 13] },
  },
  ways: [
    ['gate', 'waiting'], ['waiting', 'well'],
    ['well', 'records', 'trick'], ['records', 'drying', 'trick'], ['records', 'cloaks', 'trick', -4], ['waiting', 'cloaks', 'bolt', -3],
    ['cloaks', 'ninth', 'trick', 2], ['ninth', 'trove', 'trove'],
    ['well', 'jury', 'trick'], ['jury', 'gallery'], ['jury', 'robing'], ['waiting', 'robing', 'bolt', -3],
    ['well', 'court', 'gate0'], ['court', 'clerks'], ['court', 'whip', 'trick'],
    ['court', 'chamber', 'gate1'], ['chamber', 'pumps', 'trick'], ['chamber', 'committee', 'trick'], ['committee', 'tea', 'trick'], ['clerks', 'committee', 'bolt'],
    ['chamber', 'basin', 'gate2'], ['basin', 'throne'],
  ],
  secret: ['robing', 1],
}

/** The ways that are filled by something afloat, and the mark it is painted with. */
const FERRIES: [string, string, Mark][] = [['well', 'records', 2], ['records', 'drying', 0], ['records', 'cloaks', 2], ['cloaks', 'ninth', 1], ['well', 'jury', 0], ['chamber', 'pumps', 0], ['chamber', 'committee', 2], ['committee', 'tea', 1]]

/**
 * The rooms, seen from above, a letter to a tile. ~ is water, and L, M and H are afloat on it at the low, middle and high mark;
 * 1, 2 and 3 are the wheels for those, p a pump, q a plug, and a an arm to be raised. The other letters are only to be looked at (DRESS).
 */
const PLANS: Record<string, string[]> = {
  gate: ['u.........c', '...........', '...........', '...........', '...........', '...........', 'c.........u'],
  waiting: ['bb.t.....b.bu', '.............', '.............', '.............', '~~~~~HHH~~~~~', '~~~~~HHH~~~~~', '~~~~~HHH~~~~~', '~~~~~HHH~~~~~', '...3.........', '.............', 'c..b.....b..u'],
  well: ['.1.2.3.......l.', '...............', '...~~~~~~~~~...', '...~~~~~~~~~...', '...~~~~~~~~~...', '...~~~~~~~~~...', '...MMMM.~~~~...', '...~~~~~~~~~...', '...~~~~~~~~~...', '...~~~~~~~~~...', '...~~~~~~~~~...', '...............', 'l..b.......b..l'],
  records: ['m.m~~~~m.fm', '...~~~~....', '3..~~~~..1.', '...~~~~....', '...LLLL....', '...LLLL....', '...LLLL....', '...~~~~....', '...~~~~..m.', '...~~~~.m..', '...~~~~fm.f'],
  drying: ['g.g.g.g.g.g', '...........', '...........', '...........', '...........', '...........', '.~~~...~~~.', '.~~~...~~~.', 'r..g...g..r'],
  cloaks: ['...gugg.g..', '...........', '...........', '.....~~~~~~', '.....~~~~~~', '...........', '...........', '...........', '.g.gg.gg.gu'],
  ninth: ['j.n.......n.j', '.............', 'i...........i', '.............', 'i...........i', '.............', 'i............', '.............', 'i............', '.............', 'j...i...i...j'],
  jury: ['~~~~~~...~~~~~~', '~~~~~~~M~~~~~~~', '~~~~~~~M~~~~~~~', 'h.~~~~~M~~~~~.h', '..~~~~~M~~~~~..', '..~~LL...HH~~..', '..~~LL...HH~~..', 'h.~~~~1.3~~~~.h', '~~~~~~~~~~~~~~~', '~~~~~~~~~~~~~~~', '~~~~~~...~~~~~~'],
  gallery: ['b.......b.b', '...........', '...........', '...........', '...........', '...........', '...........', '...........', '~~~.bbb.~~~', '~~~.....~~~', '~~~.bbb.~~~'],
  robing: ['.......y.y.', '...........', '...........', '...........', 'g..........', '.~~~.......', '.~~~.......', '...........', 'w.w.w......'],
  court: ['~~~.d.....d.~~~', '~~~.........~~~', '~~~.........~~~', '!..............', '...............', '...............', '...............', '...............', '~~~.bb...bb.~~~', '~~~.........~~~', '~~~.bb...bb.~~~'],
  clerks: ['m.d....~~.m', '.......~~..', '.......~~.a', '.......~~..', '.......~~..', '.......~~..', '.......~~..', '.......~~..', 'd.d.d.m~~.f'],
  whip: ['~~x....x.~~', '~~.......~~', '~~.......~~', '~~.........', '~~.........', '~~.........', '~~.......~~', '~~.......~~', '~~x..d..x~~'],
  chamber: ['.1.2.3.......k.', '...............', '.~~~~s...s~~~~.', '.~~~~.....~~~~.', '.~~~~s...s~~~~.', '...............', '...............', '...............', '.~~~~s...s~~~~.', '.~~~~.....~~~~.', '.~~~~s...s~~~~.', '...............', 'b.............b'],
  pumps: ['ee.~~~~..~~~~r.', '...LL~~..~~~~p.', '...LL~~..~~~~..', '...~~~~..~~~~..', 'a..~~~~..~~~~..', '...~~~~..~~~~..', '...~~~~..~~~~..', '...~~~~..~~~~..', '...~~~~..~~HH..', '...~~~~p.~~HH..', 'r..~~~~..~~~~r.'],
  committee: ['..~~~~..~~~~d.m', '..~~~~2.~~~~...', '..~~~~..MM~~...', '..~~~~..MM~~...', '..HH~~..~~~~...', '..HH~~..~~~~...', '..~~~~~~~~~~...', '~~~~~~~~~~~~.1.', '~~~~~~~~~~~~...', '~......LLL~~...', '~......LLL~~d..'],
  tea: ['c..~~~~~~...c', '.q.~~~~~~....', '...~~~~~~....', '...LL~~LL....', '...LL~~LL..a.', '...LL~~LL....', '...~~~~~~....', '...~~~~~~q...', 'o..~~~~~~.o.c'],
  basin: ['l.........l', '...........', '...........', '...........', '...........', '...........', '...........', '...........', 'c.........c'],
}
const DRESS: Record<string, string> = { b: 'bench', c: 'coral', d: 'desk', e: 'boiler', f: 'cabinet', g: 'gown', h: 'chair', i: 'sock', j: 'anemone', k: 'clock', l: 'lamp', m: 'minutes', n: 'nines', o: 'teapot', r: 'buoy', s: 'member', u: 'umbrellas', w: 'wig', x: 'ballots', y: 'glass' }
/** Where each arm is, for whoever reads the motion. */
const WHERE = ['in the clerks\u2019 room, to the east', 'in the pump room, west of the chamber', 'in the tea room, behind the committee']

/** How much of the way from one mark to the next the water goes in a second, how long a pump or a plug lasts, and how near it must be for a float to bear. */
const RATE = 1.2, LASTS = 6.5, NEAR = 0.06

export const soundFor = (t: Tide, mark: Mark): boolean => t.risen || (t.mark === mark && Math.abs(t.level - mark) < NEAR)
/** Every float as the water has it now: ground to walk on, a hole, or a wall. */
export function settle(d: Deep, area: Area) {
  const t = tideOf(d)
  for (const f of t.floats) {
    const sound = soundFor(t, f.mark), high = !sound && (t.mark === f.mark ? t.level > f.mark : t.mark > f.mark)
    for (let y = f.y0; y <= f.y1; y++) for (let x = f.x0; x <= f.x1; x++) { const k = y * area.w + x; area.blocked[k] = high ? SOLID : 0; area.hurdle[k] = sound || high ? Hurdle.None : Hurdle.Pit }
    if (f.link) f.link.open = sound
  }
}
export const floatAt = (t: Tide, x: number, y: number): Float | undefined => t.floats.find(f => within(f, x, y))

/** The nearest ground that doesn't float. */
function ashore(d: Deep, area: Area, x: number, y: number): { x: number; y: number } {
  const t = tideOf(d), i = Math.floor(x), j = Math.floor(y)
  let best = Infinity, at = { ...area.start }
  for (let v = -9; v <= 9; v++) for (let u = -9; u <= 9; u++) {
    const a = i + u + 0.5, b = j + v + 0.5, k = (j + v) * area.w + i + u, far = Math.hypot(a - x, b - y)
    if (far < best && d.rock[k] === 0 && !area.blocked[k] && !area.hurdle[k] && !floatAt(t, a, b)) { best = far; at = { x: a, y: b } }
  }
  return at
}

/** The water sets off for another mark, and whoever is standing on what goes with it is put ashore. */
function moves(d: Deep, sim: Sim, mark: Mark) {
  const t = tideOf(d), p = sim.player
  if (mark !== t.mark) sim.happenAt(mark > t.mark ? 'flood' : 'drain', p)
  t.mark = mark
  t.rests = false
  settle(d, sim.area)
  for (const a of sim.actors) if (floatAt(t, a.x, a.y)) { const to = ashore(d, sim.area, a.x, a.y); Object.assign(a, { x: to.x, y: to.y, z: 0, vx: 0, vy: 0, hx: to.x, hy: to.y, tx: to.x, ty: to.y, safeX: to.x, safeY: to.y, route: [] }) }
  const f = floatAt(t, p.x, p.y)
  if (f && !soundFor(t, f.mark) && mark > f.mark) { stop(sim); sim.blown = { x: p.x, y: p.y, t: 0, to: ashore(d, sim.area, p.x, p.y) }; sim.happen('splash', p, 4) }
  // Whoever has a shoulder over the edge of something that comes up is only moved aside.
  else if (!f) setFree(sim)
}

export function turn(d: Deep, sim: Sim, w: Wheel) {
  const t = tideOf(d)
  if (sim.time - w.turned < 0.5) return
  if (t.risen) { say(sim, w.site, 'The House has risen. The water stays where it is, and you can walk on every float.'); return }
  if (w.desk && w.mark === 1 && !t.green) { say(sim, w.site, 'This wheel is with a committee, and turns nothing. The one in the committee\u2019s own room should.'); return }
  if (w.how === 'wheel' && t.mark === w.mark && t.back === null) { say(sim, w.site, `The water is at the ${MARKS[w.mark]} mark already.`); return }
  w.turned = sim.time
  sim.happenAt('clack', w.site)
  if (w.how === 'wheel') t.back = null
  else { t.back ??= t.mark; t.left = LASTS }
  if (w.mark === 1 && !t.green) { t.green = true; sim.notice = 'The committee has decided! The middle wheels in the well and in the chamber work now, too.' }
  moves(d, sim, w.mark)
}

function raise(d: Deep, sim: Sim, a: Aye) {
  const t = tideOf(d)
  if (a.up) return
  a.up = true
  a.since = sim.time
  const n = t.ayes.filter(o => o.up).length
  sim.happenAt('stamped', a.site)
  say(sim, a.site, n < 3 ? `\u201cAye!\u201d That is ${n} of the 3 ayes it takes to open the Whip\u2019s door.` : '\u201cAye!\u201d That is all 3. The ayes have it, and the Whip\u2019s door in the court is open.')
  if (n === 3) { openLink(sim, t.vote); sim.happenAt('peal', { x: t.vote.x, y: t.vote.y, region: Blue }) }
}

const PROMPT = { wheel: (t: Tide, w: Wheel) => `${w.mark > t.mark ? 'Raise' : 'Lower'} the water to the ${MARKS[w.mark]} mark`, pump: () => 'Pump: high water for a few seconds', plug: () => 'Pull the plug: low water for a few seconds' }

export const spire: Kind = {
  name: 'spire', land: Blue, title: 'the keep of a parliament of eight arms', rumor: 'Wheels raise and lower the water in the whole keep. A float is a bridge while the water stands at the mark that is painted on it.',
  boss: lordly(Blue, 'Madam Quorum, who has eight arms, and each of them has a vote. They have agreed on one thing so far, and it is you.'),
  drawing: DRAWING,
  build(d, area, r) {
    const t: Tide = { mark: 0, level: 0, back: null, left: 0, green: false, floats: [], wheels: [], ayes: [], vote: wayOf(d, 'court', 'whip'), risen: false, rests: true, bank: null }
    d.trick = t
    for (const [a, b, mark] of FERRIES) { const link = wayOf(d, a, b); t.floats.push({ x0: link.x0, y0: link.y0, x1: link.x1, y1: link.y1, mark, link }) }
    const notice = (name: string, x: number, y: number, lines: string[]) => put(area, name, x, y, { piece: 'notice', reach: 1.5, tall: 1.5, verb: 'Read', lines })
    for (const [room, rows] of Object.entries(PLANS)) {
      const o = named(d, room), at = (i: number, j: number) => rows[j]?.[i]
      rows.forEach((row, j) => [...row].forEach((c, i) => {
        const x = o.x0 + i, y = o.y0 + j, k = y * area.w + x
        if (c === '~') area.hurdle[k] = Hurdle.Pit
        const mark = 'LMH'.indexOf(c)
        // A float is as large as there are letters of it together, and is taken from its northwestern corner.
        if (mark >= 0 && at(i - 1, j) !== c && at(i, j - 1) !== c) { let u = i, v = j; while (at(u + 1, j) === c) u++; while (at(i, v + 1) === c) v++; t.floats.push({ x0: x, y0: y, x1: o.x0 + u, y1: o.y0 + v, mark: mark as Mark, link: null }) }
        if ('123pq'.includes(c)) {
          const how = c === 'p' ? 'pump' as const : c === 'q' ? 'plug' as const : 'wheel' as const, to = (how === 'pump' ? 2 : how === 'plug' ? 0 : +c - 1) as Mark
          const w: Wheel = { site: put(area, how === 'pump' ? 'Hand Pump' : how === 'plug' ? 'Plug' : `${['Low', 'Middle', 'High'][to]} Wheel`, x + 0.5, y + 0.5, { piece: how, reach: 1.6, tall: 2.1 }), how, mark: to, desk: room === 'well' || room === 'chamber', turned: -9 }
          w.site.prompt = () => (t.risen || (w.desk && to === 1 && !t.green) || (how === 'wheel' && t.mark === to && t.back === null) ? `Look at the ${w.site.name.toLowerCase()}` : PROMPT[how](t, w))
          w.site.act = sim => turn(d, sim, w)
          t.wheels.push(w)
        }
        if (c === 'a') {
          const a: Aye = { site: put(area, 'Arm', x + 0.5, y + 0.5, { piece: 'aye', reach: 1.6, tall: 2 }), up: false, since: -9 }
          a.site.prompt = () => (a.up ? undefined : 'Raise the arm, for the ayes')
          a.site.act = (sim, s) => (a.up ? say(sim, s, 'This arm has voted already. It would do so again if one let it.') : raise(d, sim, a))
          t.ayes.push(a)
        }
        if (c === 't') put(area, 'Ticket Machine', x + 0.5, y + 0.5, { piece: 'tickets', reach: 1.5, tall: 1.6, lines: ['Your number is 8,204. A sign above it says: \u201cNow serving: 5.\u201d', 'It gives you another number. You are now also 8,205.'] })
        if (c === '!') {
          const s = put(area, 'Motion', x + 0.5, y + 0.5, { piece: 'motion', reach: 1.7, tall: 1.7, prompt: 'Read the motion' })
          s.act = (sim, me) => { const n = t.ayes.findIndex(a => !a.up); say(sim, me, n < 0 ? 'Carried: the door of the Whip\u2019s office is open. A turnkey is in there.' : `\u201cThat the Whip\u2019s door be opened.\u201d It takes 3 arms raised for it, and ${t.ayes.filter(a => a.up).length} are. One that isn\u2019t is ${WHERE[n]}.`) }
        }
        if (DRESS[c]) { d.stands.push({ what: DRESS[c], x: x + 0.5, y: y + 0.5, v: r() }); area.blocked[k] = SOLID }
      }))
    }
    // The arms in the order in which one is told of them.
    const order = ['clerks', 'pumps', 'tea'].map(n => named(d, n)); t.ayes.sort((a, b) => order.findIndex(o => within(o, a.site.x, a.site.y)) - order.findIndex(o => within(o, b.site.x, b.site.y)))
    const gate = named(d, 'gate'), cloaks = named(d, 'cloaks'), chamber = named(d, 'chamber')
    notice('Standing Orders', gate.x0 + 2.5, gate.y0 + 0.5, ['\u201c1. A float is painted with a mark. While the water stands at that mark, one may walk on the float.\u201d', '\u201c2. A wheel is painted with the mark it brings the water to. That goes for the whole keep, so expect complaints.\u201d'])
    notice('Hooks', cloaks.x0 + 7.5, cloaks.y0 + 0.5, ['\u201cHooks 1 to 8 are for the Speaker\u2019s arms. There is NO hook 9. Whoever keeps hanging a sleeve on it, stop.\u201d', '\u201cNor does anybody live west of here. If the water ever stands at the middle mark, please do not go and look.\u201d'])
    notice('Minutes', chamber.x0 + 11.5, chamber.y0 + 0.5, ['\u201cPresent: eight arms. Arm Three asked who had voted a ninth time. Nobody had. The chair moved on, quickly.\u201d', '\u201cThe middle wheels are still with the committee, which meets to the east. It has been out since spring.\u201d'])
    settle(d, area)
  },
  step(d, sim, dt) {
    const t = tideOf(d), p = sim.player
    // With the Speaker beaten nobody is left to say how high the water is to be.
    if (!t.risen && sim.beaten.has(d.end)) { t.risen = true; t.rests = false; t.back = null; t.mark = 2; settle(d, sim.area); openLink(sim, t.vote) }
    if (t.back !== null) {
      if (every(sim, dt, 1)) sim.happenAt('tick', p)
      if ((t.left -= dt) <= 0) { const to = t.back; t.back = null; moves(d, sim, to) }
    }
    if (!t.rests) {
      t.level += Math.max(-dt * RATE, Math.min(dt * RATE, t.mark - t.level))
      if (Math.abs(t.level - t.mark) < NEAR) { t.rests = true; t.level = t.mark; settle(d, sim.area) }
    }
    const k = Math.floor(p.y) * sim.area.w + Math.floor(p.x)
    if (p.z === 0 && p.mood !== 'fallen' && !sim.blown && !sim.area.hurdle[k] && !sim.area.blocked[k] && !floatAt(t, p.x, p.y)) t.bank = { x: p.x, y: p.y }
    // Whoever goes in climbs out where they jumped from, or if that has floated off, on the last firm ground.
    if (p.mood === 'fallen') { const s = Math.floor(p.safeY) * sim.area.w + Math.floor(p.safeX); if (sim.area.hurdle[s] || sim.area.blocked[s]) { const to = t.bank ?? ashore(d, sim.area, p.x, p.y); p.safeX = to.x; p.safeY = to.y } }
  },
  entered(d, sim) { const t = tideOf(d); if (sim.beaten.has(d.end) && !t.risen) { t.risen = true; t.rests = true; t.mark = t.level = 2; t.back = null; freeLink(sim.area, t.vote); settle(d, sim.area) } },
  struck(d, sim, touched) { const t = tideOf(d); for (const w of t.wheels) if (touched(w.site.x, w.site.y)) turn(d, sim, w); for (const a of t.ayes) if (!a.up && touched(a.site.x, a.site.y)) raise(d, sim, a) },
  save: d => { const { mark, level, back, left, green, ayes } = tideOf(d); return { mark, level, back, left, green, ayes: ayes.map(a => a.up) } },
  load(d, area, saved) {
    const t = tideOf(d), { ayes, ...rest } = saved as Pick<Tide, 'mark' | 'level' | 'back' | 'left' | 'green'> & { ayes: boolean[] }
    Object.assign(t, rest)
    t.ayes.forEach((a, i) => { a.up = !!ayes[i] })
    t.rests = t.level === t.mark
    if (t.ayes.every(a => a.up)) freeLink(area, t.vote)
    settle(d, area)
  },
}

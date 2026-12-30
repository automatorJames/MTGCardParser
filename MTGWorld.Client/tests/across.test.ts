import assert from 'node:assert/strict'
import { test } from 'node:test'
import type { ObjectView, SeatView } from '../../MTGDuel.Client/src/duel/types.ts'
import { Across, DOZE, MOST, type Pose, QUIET, THINKS } from '../src/foe/act.ts'
import { bearing, cost, glimpse, news } from '../src/foe/mood.ts'
import { LONGEST, MOMENTS, OWN, temperOf, WORDS } from '../src/foe/words.ts'
import { COUSIN } from '../src/world/first/cast.ts'
import { ROSTER } from '../src/world/mobs.ts'
import { AMBUSHERS, COURIERS, GUARDS } from '../src/world/waylayers.ts'
import { PLEAS } from '../src/foe/rematch.ts'
import { rng } from '../src/world/rng.ts'

type Table = { you?: number; them?: number; mine?: [number, number, number][]; theirs?: [number, number, number][]; hidden?: string[]; turn?: number; active?: number; priority?: number; stack?: { id: number; by: number; mana?: string }; won?: boolean | null; attacking?: number[] }
/** A table as the server would show it: creatures as id, power and toughness; hidden is what the creature holds, which the page is never told. */
function table(o: Table): SeatView {
  const card = (id: number, controller: number, zone: ObjectView['zone'], more: Partial<ObjectView>): ObjectView => ({ id, controller, owner: controller, zone, hidden: false, ...more })
  const creatures = (all: Table['mine'], c: number) => (all ?? []).map(([id, power, toughness]) => card(id, c, 'Battlefield', { types: ['Creature'], power, toughness, attacking: o.attacking?.includes(id) }))
  const player = (id: number, life: number) => ({ id, seat: id - 1, name: '', life, hand: id === 2 ? (o.hidden ?? []).map((_, i) => 500 + i) : [], graveyard: [], exile: [], libraryKnown: [] })
  return {
    gameNumber: 1, viewer: 1, turn: o.turn ?? 1, activePlayer: o.active ?? 1, priorityPlayer: o.priority ?? 1, step: 'Main1', players: [player(1, o.you ?? 8), player(2, o.them ?? 10)],
    objects: [...creatures(o.mine, 1), ...creatures(o.theirs, 2), ...(o.hidden ?? []).map((name, i) => card(500 + i, 2, 'Hand', { name, types: ['Creature'], power: 9 })), ...(o.stack ? [card(o.stack.id, o.stack.by, 'Stack', { manaCost: o.stack.mana })] : [])],
    stack: o.stack ? [{ id: 900 + o.stack.id, controller: o.stack.by, kind: 'Spell', source: o.stack.id, sourceName: null, cardName: null, text: '', targets: [], x: 0 }] : [],
    over: o.won !== undefined, winner: o.won === undefined || o.won === null ? null : o.won ? 2 : 1,
  } as unknown as SeatView
}
const see = (o: Table) => glimpse(table(o))
/** Someone across the table, with nothing left to chance but what is asked for. */
const sit = (look = 'shivanDragon', chance = () => 0.1) => new Across({ look, life: 10, yours: 8 }, chance)
const props = (a: Across, from: number, to: number, each?: (p: Pose) => void) => { const all = new Set<string>(); for (let t = from; t < to; t += 0.05) { const p = a.pose(t); each?.(p); if (p.prop) all.add(p.prop) } return all }

test('its face knows only what lies on the table: whatever it holds, it looks the same', () => {
  const some = see({ hidden: ['Shivan Dragon', 'Fireball'], theirs: [[1, 2, 2]] })
  assert.deepEqual(some, see({ hidden: [], theirs: [[1, 2, 2]] }))
  assert.deepEqual(news(some, see({ hidden: ['Counterspell'], theirs: [[1, 2, 2]] }), 10), [])
})

test('what happened is told from two looks at the table', () => {
  const what = (a: Table, b: Table) => news(see(a), see(b), 10).map(n => n.what)
  assert.deepEqual(what({}, { them: 6 }), ['hurt'])
  assert.deepEqual(what({ theirs: [[1, 5, 5]] }, { you: 3 }), ['struck', 'lost'])
  assert.deepEqual(what({ mine: [[1, 5, 5]] }, {}), ['felled'])
  assert.deepEqual(what({}, { stack: { id: 5, by: 1, mana: '{4}{G}{G}' } }), ['watch'])
  assert.equal(news(see({}), see({ stack: { id: 5, by: 1, mana: '{4}{G}{G}' } }), 10)[0].much, 1)
  assert.deepEqual(what({ mine: [[1, 4, 4]] }, { mine: [[1, 4, 4]], attacking: [1] }), ['danger'])
  assert.deepEqual(what({ them: 2 }, { them: 0, won: false }), ['beaten'])
  assert.deepEqual([see({ priority: 2 }).awaited, glimpse(table({ priority: 2 }), true).awaited], [true, false])
  assert.deepEqual([cost('{2}{G}{G}'), cost('{X}{R}'), cost(undefined)], [4, 1, 0])
})

test('it slumps when nearly beaten, frets when it is going badly and is proud when it is going well', () => {
  assert.equal(bearing(see({}), 10, 8), 'easy')
  assert.equal(bearing(see({ them: 5 }), 10, 8), 'worried')
  assert.equal(bearing(see({ mine: [[1, 8, 8]] }), 10, 8), 'worried')
  assert.equal(bearing(see({ them: 2 }), 10, 8), 'beaten')
  assert.equal(bearing(see({ you: 2 }), 10, 8), 'proud')
  const a = sit('grizzlyBears')
  a.look(see({}), 0)
  assert.equal(a.pose(1).sink, 0)
  a.look(see({ them: 2 }), 2)
  assert.ok(a.pose(6).sink >= 2 && a.pose(6).prop === 'cloud')
})

test('struck hard it is thrown back and pale for a moment, and then it is itself again', () => {
  const a = sit('grizzlyBears')
  a.look(see({}), 0)
  a.look(see({ them: 6 }), 1)
  const first = a.pose(1.02)
  assert.ok(first.pale && first.dx < 0)
  const later = a.pose(3.2)
  assert.ok(!later.pale && later.dx === 0)
})

test('it thinks where the game waits for it, nods off where it waits long for the player, and wakes with a start', () => {
  const a = sit('grizzlyBears')
  a.look(see({ priority: 2 }), 0)
  assert.equal(a.pose(THINKS + 0.2).prop, 'dots')
  a.look(see({}), 3)
  assert.ok(!props(a, 3, 3 + DOZE - 1).has('sleep'))
  assert.equal(a.pose(3 + DOZE + 1).prop, 'sleep')
  a.look(see({ turn: 2 }), 3 + DOZE + 5)
  assert.ok(a.pose(3 + DOZE + 5.1).up > 0)
  assert.ok(!props(a, 3 + DOZE + 5, 3 + DOZE + 20).has('sleep'))
})

test('beaten it waves and walks off to the left; having won it dances', () => {
  const a = sit('grizzlyBears')
  a.look(see({}), 0)
  a.look(see({ them: 0, won: false }), 5)
  assert.ok(props(a, 5, 9.5).has('flag'))
  const going = a.pose(11)
  assert.ok(going.left && going.dx < -20 && !going.gone)
  assert.ok(a.pose(13).gone && a.pose(60).gone)
  const b = sit('grizzlyBears')
  b.look(see({}), 0)
  b.look(see({ you: 0, won: true }), 5)
  assert.ok(props(b, 5, 8).has('crown') && !b.pose(30).gone)
})

test('words are few and far between, and never while they would not be read', () => {
  const r = rng(3), a = new Across({ look: 'goblinKing', life: 30, yours: 30 }, r), said: { text: string; at: number }[] = []
  let them = 30, you = 30, last = ''
  a.look(see({ them, you }), 0)
  for (let t = 0; t < 600; t += 0.1) {
    if (Math.round(t * 10) % 70 === 0) { if (r() < 0.5) them = them < 12 ? 30 : them - 10; else you = you < 12 ? 30 : you - 10; a.look(see({ them, you, turn: 1 + Math.floor(t / 7) }), t) }
    a.pose(t)
    const text = a.told?.text ?? ''
    if (text && text !== last) said.push({ text, at: t })
    last = text
  }
  assert.ok(said.length >= 2 && said.length <= MOST + 1, `${said.length}`)
  for (let i = 2; i < said.length; i++) assert.ok(said[i].at - said[i - 1].at >= QUIET - 1)
  const mute = new Across({ look: 'quibble', mute: true }, () => 0.1)
  mute.look(see({}), 0)
  for (let t = 0; t < 5; t += 0.1) { mute.pose(t); assert.equal(mute.told, null) }
})

test('everyone has a temper and every line is short', () => {
  const looks = new Set([...ROSTER, ...GUARDS, ...AMBUSHERS, ...COURIERS, COUSIN].map(k => k.look as string))
  // Those the rest would do for are named as well, so a new creature is given a thought.
  for (const k of ROSTER) assert.ok(temperOf(k.look) !== 'gruff' || ['Minotaur', 'Giant', 'Orgg', 'Yeti', 'Shaman', 'Balthor', 'Kamahl', 'Horde', 'Maraxus', 'Anger'].some(n => k.name.includes(n)), `${k.name} has no temper of its own (foe/words.ts)`)
  for (const look of Object.keys(OWN)) assert.ok(looks.has(look), look)
  for (const w of [...GUARDS, ...AMBUSHERS, ...COURIERS]) for (const m of MOMENTS) assert.ok(OWN[w.look]?.[m]?.length, `${w.name} has nothing to say of its own: ${m}`)
  assert.deepEqual(Object.keys(PLEAS), COURIERS.map(c => c.look))
  for (const all of [...Object.values(WORDS), ...Object.values(OWN)]) for (const m of MOMENTS) for (const l of all[m] ?? []) assert.ok(l.length > 0 && l.length <= LONGEST, l)
  for (const all of Object.values(WORDS)) for (const m of MOMENTS) assert.ok(all[m].length >= 2)
})

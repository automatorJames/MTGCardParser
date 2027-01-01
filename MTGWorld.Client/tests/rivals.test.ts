import assert from 'node:assert/strict'
import { readdirSync, readFileSync } from 'node:fs'
import { test } from 'node:test'
import { BEASTS, type BeastLook, frameOf, heightOf, paintBeast } from '../src/art/bestiary.ts'
import { Colorless, Flats, Heath, Works } from '../src/world/area.ts'
import { PERSON, type Rival, RIVALS, rollMob, ROSTER, SET_NAMES } from '../src/world/mobs.ts'
import { rng } from '../src/world/rng.ts'
import { AMBUSHERS, COURIERS, GUARDS } from '../src/world/waylayers.ts'
import { DT, field, gap, until } from './field.ts'

const all = ROSTER
const met = (region: number, strength: number, times = 3000) => { const r = rng(region * 10 + strength), n = new Map<string, number>(); for (let i = 0; i < times; i++) { const m = rollMob('roam', region, strength, r); n.set(m.name, (n.get(m.name) ?? 0) + 1) } return n }

test('five creatures at least to a color and to none, and to each set, each with a look, a deck and a strength of its own', () => {
  RIVALS.forEach((land, region) => assert.ok(region >= Heath && region <= Works ? !land.length : land.length >= 5, `${land.length} in ${region}`))
  const sets = Map.groupBy(all, k => k.set)
  // Sets still to be drawn have nobody yet.
  assert.deepEqual([...sets.keys()].slice(0, 7), ['Alpha', 'Arabian Nights', 'Antiquities', 'Legends', 'The Dark', 'Fallen Empires', 'Ice Age'])
  for (const [set, own] of sets) assert.equal(own.length, set === 'Alpha' ? 30 : 5, set)
  assert.equal(new Set(all.map(k => k.name)).size, all.length)
  assert.deepEqual([...new Set(all.map(k => k.look))].sort(), Object.keys(BEASTS).sort())
  // The server has their decks, by the same names.
  const folder = new URL('../../MTGWorld.Server/Rivals/', import.meta.url), read = (f: string) => readFileSync(new URL(f, folder), 'utf8'), listed = new Set([...read('Rivals.cs').matchAll(/(\w+)Rivals\.All/g)].map(m => `static class ${m[1]}Rivals\n`))
  // Those of sets that are being made are there as well, but not in the list.
  const decks = readdirSync(folder).map(read).map(s => s.replaceAll('\r', '')).filter(s => [...listed].some(c => s.includes(c))).join('\n')
  assert.deepEqual([...decks.matchAll(/^ +new\("([^"]+)"/gm)].map(m => m[1]).sort(), all.map(k => k.name).sort())
  for (const land of RIVALS) if (land.length) assert.ok(land.some(k => k.strength === 1 || k.strength === 2) && land.some(k => k.strength >= 4))
})

test('all of a land are met there, and those of the latest set in every land, the weak ones mostly near home and the strong ones far off', () => {
  for (const region of [0, 1, 2, 3, 4, Colorless]) {
    const own = new Set([...RIVALS[region], ...all.filter(k => k.set === SET_NAMES.at(-1))].map(k => k.name)), times = Math.max(20000, own.size * 300), near = met(region, 1, times), far = met(region, 5, times)
    assert.deepEqual([...near.keys()].filter(n => !own.has(n)), [])
    assert.equal(near.size, own.size)
    assert.equal(far.size, own.size)
    const mean = (n: Map<string, number>) => [...n].reduce((s, [name, k]) => s + k * all.find(x => x.name === name)!.strength, 0) / times
    assert.ok(mean(near) < 3.5 && mean(far) > mean(near) + 0.7, `${RIVALS[region][0].name}: ${mean(near)} and ${mean(far)}`)
  }
  for (const region of [Heath, Flats, Works]) assert.equal(met(region, 3, all.length * 600).size, all.length)
})

test('whoever fights has a deck, and a courier has none', () => {
  // Those by the way have decks of their own, by the same names as on the server, where they are looked up.
  const waylaid = readFileSync(new URL('../../MTGWorld.Server/Waylayers.cs', import.meta.url), 'utf8'), own = [...GUARDS, ...AMBUSHERS, ...COURIERS].map(w => w.name)
  assert.deepEqual([...waylaid.matchAll(/^ +new\("([^"]+)"/gm)].map(m => m[1]), own)
  const r = rng(4), names = new Set([...all.map(k => k.name), ...own])
  for (let region = 0; region < 9; region++) for (let s = 1; s < 6; s++) for (const b of ['roam', 'guard', 'ambush'] as const) assert.ok(names.has(rollMob(b, region, s, r).deck!), `${b} in ${region}`)
  assert.equal(rollMob('flee', 0, 1, r).deck, null)
})

test('a meeting asks what it is played for, once, and a courier caught does not', () => {
  const sim = field(), a = sim.spawn('roam', sim.player.x + 0.5, sim.player.y, 1)
  a.mood = 'chase'
  until(sim, () => !!sim.encounter, 2)
  until(sim, () => !sim.encounter, 1)
  assert.deepEqual(sim.wants.splice(0), [{ kind: 'ante', foe: a.name, deck: a.traits!.deck, strength: a.traits!.strength, life: a.traits!.life }])
  const again = field(), c = again.spawn('flee', again.player.x + 0.5, again.player.y, 1)
  c.mood = 'trip'
  until(again, () => !!again.encounter, 2)
  assert.deepEqual(again.wants.map(w => w.kind), ['found'])
})

test('every one of them has pictures of itself, from three sides in four steps, whole and unlike the others', () => {
  const seen = new Set<string>()
  for (const look of [...Object.keys(BEASTS), ...[...GUARDS, ...AMBUSHERS, ...COURIERS].map(w => w.look)] as BeastLook[]) for (const view of ['front', 'side', 'back'] as const) {
    const steps = new Set<string>()
    for (let step = 0; step < 4; step++) {
      const p = paintBeast(look, view, step)
      let on = 0, low = 0
      for (let i = 3; i < p.data.length; i += 4) if (p.data[i]) { on++; low = Math.floor(i / 4 / p.w) }
      assert.ok(on > 200, `${look} ${view} ${step}`)
      // Its feet are at the bottom of the picture, or it would hang in the air.
      assert.ok(low >= p.h - 5, `${look} ${view} ${step} ends at ${low} of ${p.h}`)
      steps.add(Buffer.from(p.data).toString('base64'))
    }
    assert.ok(steps.size >= 2, `${look} ${view} does not move`)
    for (const s of steps) { assert.ok(!seen.has(s), `${look} ${view} looks like another`); seen.add(s) }
  }
  assert.deepEqual(frameOf('knight'), { w: 56, h: 64, k: 0.5 })
})

test('what a blow has to touch is what is seen of a mob', () => {
  for (const k of [...all, ...GUARDS, ...AMBUSHERS, ...COURIERS]) {
    const { w, k: scale } = frameOf(k.look), widest = (w / 32) * scale
    assert.ok(k.girth[0] <= widest && k.girth[1] <= widest && k.girth[2] <= heightOf(k.look), k.name)
    assert.ok(k.girth.every((n, i) => n >= PERSON[i] * 0.94), k.name)
    for (const [view, half] of [['front', k.girth[0]], ['side', k.girth[1]]] as const) {
      const p = paintBeast(k.look as BeastLook, view, 0), at = Math.floor(half * 16 / scale)
      let near = 0
      // There is something of it at the edges, on one side at least.
      for (const x of [p.w / 2 - at, p.w / 2 + at - 1]) for (let y = 0; y < p.h; y++) if (p.data[(y * p.w + Math.floor(x)) * 4 + 3]) near++
      assert.ok(near > 3, `${k.name} from the ${view}: ${near}`)
    }
  }
})

/** One of a kind, wide awake, at a place from the player. */
function one(name: string, dx: number) {
  const sim = field(), k = all.find(x => x.name === name) as Rival
  let a = sim.spawn('roam', sim.player.x + dx, sim.player.y, k.strength, k.home[0])
  for (let i = 0; i < 400 && a.name !== name; i++) { sim.actors.splice(sim.actors.indexOf(a), 1); a = sim.spawn('roam', sim.player.x + dx, sim.player.y, k.strength, k.home[0]) }
  assert.equal(a.name, name)
  return { sim, a }
}

test('a statue stands still until it sees someone, and then comes', () => {
  const { sim, a } = one('Jade Statue', 14), at = [a.x, a.y]
  until(sim, () => false, 8)
  assert.deepEqual([a.x, a.y], at)
  sim.player.x = a.x - 3
  assert.ok(until(sim, () => a.mood === 'chase', 3) < 3)
  const from = gap(sim, a)
  until(sim, () => false, 0.5)
  assert.ok(gap(sim, a) < from - 0.5)
})

test('a juggernaut swings wide where a lion turns at once', () => {
  const swerve = (name: string) => {
    const { sim, a } = one(name, 4)
    a.mood = 'chase'; a.vx = -6; a.traits!.pace = 1.1
    // The player is suddenly on its other side.
    until(sim, () => false, 0.2)
    sim.player.x = a.x + 6
    let past = a.x
    const from = a.x
    for (let t = 0; t < 1.5; t += DT) { sim.step(DT, { x: 1, y: 0 }); past = Math.min(past, a.x) }
    return from - past
  }
  const wide = swerve('Juggernaut'), tight = swerve('Savannah Lions')
  assert.ok(wide > tight * 2 && wide > 0.7, `${wide} against ${tight}`)
})

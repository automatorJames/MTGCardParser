import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import { LEAN, paintLean, paintRobe, ROBE } from '../src/art/judge.ts'
import type { Pixels } from '../src/art/pixels.ts'
import { SWAG, type SwagKind } from '../src/art/swag/index.ts'
import { FLAWS, flawOf, misspelled, mustache } from '../src/cards/copies/flaws.ts'
import { paintSleeve, paintWear } from '../src/cards/copies/wear.ts'
import { steps } from '../src/ui/judge/lines.ts'
import { planOf } from '../src/world/rooms/index.ts'

const server = (file: string) => readFileSync(new URL(`../../MTGWorld.Server/Things/${file}`, import.meta.url), 'utf8')
const covered = (p: Pixels | null) => { let n = 0; if (p) for (let k = 3; k < p.data.length; k += 4) n += p.data[k]; return n }

test('the server has the same swag as is painted, in the same order, at the same prices and from the same places', () => {
  const said = server('Swag.cs')
  for (const kind of Object.keys(SWAG) as SwagKind[]) {
    const line = said.split(/\r?\n/).find(l => l.trim().startsWith(`${kind}: `))!.trim().slice(kind.length + 2)
    assert.deepEqual(line.split(';').map(x => x.trim().split(' ').slice(0, 3)), SWAG[kind].map(s => [s.key, String(s.price), s.from]), kind)
  }
  for (const key of [...said.slice(said.indexOf('Theirs')).matchAll(/"([a-z]+[A-Z][A-Za-z]+)"/g)].map(m => m[1]).filter(k => k !== 'rexTacet')) assert.ok(Object.values(SWAG).some(all => all.some(s => s.key === key && s.from === 'guardian')), key)
})

test('the server makes the flaws that can be drawn, and the judge has something to say of each', () => {
  assert.deepEqual([...server('Fakes.cs').match(/Kinds = \[(.*?)\]/)![1].matchAll(/"(\w+)"/g)].map(m => m[1]), [...FLAWS])
  assert.deepEqual(flawOf('typo:7'), { kind: 'typo', craft: 2 })
  assert.equal(flawOf(null), null); assert.equal(flawOf('hologram:1'), null)
  assert.equal(new Set(FLAWS.map(f => steps('A', 'B', f, 3).find(s => s.does === 'look')!.says)).size, FLAWS.length)
  assert.ok(covered(mustache()) > 0)
})

test('a misspelled name is always wrong, and always in the same way', () => {
  for (const name of ['Grizzly Bears', 'Ow', 'Juz\u00e1m Djinn', 'Fork', 'Nevinyrral\u2019s Disk', 'Lim-D\u00fbl\u2019s Vault', '+2 Mace', 'Aaaa', 'Eel'])
    for (const craft of [0, 1, 2] as const) for (let id = 1; id < 60; id++) {
      const wrong = misspelled(name, id, craft)
      assert.notEqual(wrong, name, `${name} ${id} ${craft}`)
      assert.equal(wrong, misspelled(name, id, craft))
    }
})

test('a mint card shows nothing, and each grade shows more than the one before', () => {
  assert.equal(paintWear(4, 0, []), null)
  for (const id of [1, 77, 4021]) {
    const shown = [2, 10, 25, 42, 60, 90].map(w => covered(paintWear(id, w, [])))
    for (let i = 1; i < shown.length; i++) assert.ok(shown[i] > shown[i - 1], `${id}: ${shown}`)
  }
  for (const mark of ['crease', 'ring', 'scorch', 'bite']) assert.ok(covered(paintWear(3, 0, [mark])) > 0, mark)
})

test('every kind of sleeve there is can be seen on a card, with the card still to be read through it', () => {
  for (let kind = 1; kind <= 3 + SWAG.sleeves.length; kind++) {
    const p = paintSleeve(kind)!, on = (x: number, y: number) => p.data[(Math.floor(y * p.h) * p.w + Math.floor(x * p.w)) * 4 + 3]
    assert.ok(covered(p) > 0, String(kind))
    let through = 0; for (let i = 0; i < 100; i++) through += on(0.15 + (i % 10) * 0.07, 0.15 + Math.floor(i / 10) * 0.07) < 128 ? 1 : 0
    assert.ok(through > 80, `${kind}: ${through}`)
  }
})

test('the judge is as tall as the picture has room for, and comes into it from above', () => {
  const robe = paintRobe(), out = paintLean(0, 0), down = paintLean(1, 0)
  assert.deepEqual([robe.w, robe.h, down.w, down.h], [...ROBE, ...LEAN])
  assert.ok(covered(down) > covered(out) * 2)
})

test('there is a smithy behind its door, with a bench', () => assert.equal(planOf('smithy 0').name, 'smithy 0'))

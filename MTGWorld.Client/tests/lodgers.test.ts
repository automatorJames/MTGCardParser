import assert from 'node:assert/strict'
import { test } from 'node:test'
import { BEATEN } from '../src/art/beasts/lodgers.ts'
import { beastOf, type BeastView, heightOf, paintBeast } from '../src/art/bestiary.ts'
import { faceOf } from '../src/foe/sitters.ts'
import { lodgerOf } from '../src/world/guardians/index.ts'
import { LODGERS } from '../src/world/guardians/lodgers.ts'

const VIEWS: BeastView[] = ['front', 'side', 'back']

test('every lodger has a picture from three sides in four steps and beaten, and none of them is cut off', () => {
  for (const { look } of LODGERS) {
    assert.ok(beastOf(look), look)
    for (const view of VIEWS) {
      const seen = new Set<string>()
      for (const step of [0, 1, 2, 3, BEATEN]) {
        const p = paintBeast(look, view, step), at = (x: number, y: number) => p.data[(y * p.w + x) * 4 + 3]
        assert.ok(p.data.every(v => Number.isFinite(v)))
        let edge = 0, all = 0
        for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (at(x, y)) { all++; if (!x || !y || x === p.w - 1) edge++ }
        assert.ok(all > 1500, `${look} ${view} ${step} is hardly there: ${all}`)
        // The outline may touch the edge of the canvas. Whatever was cut off there would leave a long straight line.
        assert.ok(edge < 10, `${look} ${view} ${step} is cut off: ${edge}`)
        if (step !== BEATEN) seen.add(Buffer.from(p.data).toString('base64'))
      }
      assert.equal(seen.size, 4, `${look} ${view}`)
    }
  }
})

test('a lodger is about as large as a lord, but for the Temper, which is small', () => {
  for (const { look } of LODGERS) { const t = heightOf(look); assert.ok(look === 'temper' ? t < 4 : t > 4.5 && t < 7, `${look} ${t}`) }
})

test('whoever sits down with a lodger sees them across the table', () => {
  for (const g of LODGERS) assert.deepEqual([faceOf(g.name).look, faceOf(g.name).mute], [g.look, true])
  assert.equal(new Set([0, 1, 2, 3, 4, 8].map(l => lodgerOf(l).look)).size, 6)
})

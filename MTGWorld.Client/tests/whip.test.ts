import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Whip } from '../src/whip.ts'

/** Moves a cursor evenly through places at times, looked at 144 times a second, and says how the try ended. */
function crack(...way: [t: number, ahead: number, aside: number][]): string {
  const w = new Whip(10)
  for (let t = 0; t < 0.8; t += 1 / 144) {
    const i = way.findIndex(p => p[0] > t), b = way[i < 0 ? way.length - 1 : i], a = way[Math.max(0, (i < 0 ? way.length : i) - 1)]
    const f = b[0] > a[0] ? Math.min(1, (t - a[0]) / (b[0] - a[0])) : 1
    const s = w.sample(a[1] + (b[1] - a[1]) * f, a[2] + (b[2] - a[2]) * f, 10 + t)
    if (s === 'done' || s === 'failed') return s
  }
  return w.state
}

test('a whip right across and back in time strikes behind', () => {
  assert.equal(crack([0, 4, 0], [0.18, -2, 0], [0.36, 4, 0]), 'done')
  assert.equal(crack([0, 2, 0], [0.2, -1.2, 0.4], [0.4, 2, -0.5]), 'done')
})

test('anything less is a plain blow', () => {
  const less: Record<string, Parameters<typeof crack>> = {
    'no movement': [[0, 4, 0], [0.8, 4, 0]],
    'a twitch back that stays in front': [[0, 4, 0], [0.1, 1, 0], [0.2, 4, 0]],
    'as far as the player and no further': [[0, 4, 0], [0.15, -0.6, 0], [0.3, 4, 0]],
    'across but not back': [[0, 4, 0], [0.15, -3, 0], [0.8, -3, 0]],
    'to the side and not behind': [[0, 4, 0], [0.15, -1.2, 2.5], [0.3, 4, 0]],
    'too slow going': [[0, 4, 0], [0.4, -2, 0], [0.6, 4, 0]],
    'too slow coming': [[0, 4, 0], [0.18, -2, 0], [0.7, 4, 0]],
    'back in front only to one side': [[0, 4, 0], [0.15, -2, 0], [0.3, 0.9, 3], [0.8, 0.9, 3]],
  }
  for (const [name, way] of Object.entries(less)) assert.equal(crack(...way), 'failed', name)
})

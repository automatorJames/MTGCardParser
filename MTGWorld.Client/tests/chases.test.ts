import assert from 'node:assert/strict'
import { test } from 'node:test'
import { makeOverworld } from '../src/world/overworld.ts'
import { chases, type Chase, HANDS } from './evader.ts'

test('whoever wants to get away mostly does: about four in five by running well alone, nearly all who strike as well, and rather more than half of the careless', () => {
  const all: Record<string, Chase[]> = { good: [], careless: [], runner: [] }
  // World by world, as the last one made is kept.
  for (const world of [[1, 0], [3, 6]] as const) for (const name of ['good', 'careless', 'runner'] as const) all[name].push(...chases(HANDS[name], [world], 45, makeOverworld))
  const away = (l: Chase[]) => l.filter(c => !c.caught).length / l.length, said = (l: Chase[]) => `${Math.round(away(l) * 100)} in 100 of ${l.length}`
  assert.ok(away(all.runner) > 0.72 && away(all.runner) < 0.9, `running: ${said(all.runner)}`)
  assert.ok(away(all.good) > 0.88, `running and striking: ${said(all.good)}`)
  assert.ok(away(all.careless) > 0.4 && away(all.careless) < 0.68 && away(all.careless) < away(all.runner) - 0.08, `careless: ${said(all.careless)}`)
  // Nor is it for being slow that they lose: the fast ones are got away from too, and they come close.
  const fast = all.runner.filter(c => c.a.traits!.pace >= 1), close = all.runner.filter(c => c.near < 1.8)
  assert.ok(away(fast) > 0.62, `from the fast: ${said(fast)}`)
  assert.ok(close.length / all.runner.length > 0.4, `${close.length} of ${all.runner.length} came close`)
})

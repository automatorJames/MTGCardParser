import assert from 'node:assert/strict'
import { type Area, tileAt } from '../src/world/area.ts'
import { makeOverworld } from '../src/world/overworld.ts'

export function reach(a: Area, x: number, y: number): Uint8Array {
  const seen = new Uint8Array(a.w * a.h), todo = [tileAt(a, x, y)]
  seen[todo[0]] = 1
  while (todo.length) {
    const k = todo.pop()!, i = k % a.w
    for (const n of [i > 0 ? k - 1 : -1, i < a.w - 1 ? k + 1 : -1, k - a.w, k + a.w])
      if (n >= 0 && n < seen.length && !seen[n] && !a.blocked[n]) { seen[n] = 1; todo.push(n) }
  }
  return seen
}

/** Every place in these worlds can be walked to, and each colour has its keep and a town. */
export function checkWorlds(first: number, last: number) {
  for (let seed = first; seed <= last; seed++) {
    const a = makeOverworld(seed)
    const from = a.sites[0], seen = reach(a, from.ex, from.ey)
    for (const s of a.sites) assert.ok(seen[tileAt(a, s.ex, s.ey)], `seed ${seed}: ${s.name} can't be reached`)
    for (let c = 0; c < 5; c++) {
      assert.equal(a.sites.filter(s => s.kind === 'keep' && s.region === c).length, 1, `seed ${seed}: keeps of ${c}`)
      assert.ok(a.sites.some(s => s.kind === 'town' && s.region === c), `seed ${seed}: no town of ${c}`)
    }
  }
}

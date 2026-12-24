import assert from 'node:assert/strict'
import { type Area, Colorless, COLORS, isNeutral, REGIONS, tileAt } from '../src/world/area.ts'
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
    for (const c of [0, 1, 2, 3, 4, Colorless]) {
      assert.equal(a.sites.filter(s => s.kind === 'keep' && s.region === c).length, 1, `seed ${seed}: keeps of ${c}`)
      assert.ok(a.sites.some(s => s.kind === 'town' && s.region === c), `seed ${seed}: no town of ${c}`)
    }
    assert.equal(a.region[tileAt(a, a.w / 2, a.h / 2)], Colorless, `seed ${seed}: the middle has a color`)
    checkLands(a, seed)
  }
}

/** Every color has one great stretch of land, there is some of each kind of no-man's land, and no two colors touch. */
function checkLands(a: Area, seed: number) {
  const seen = new Uint8Array(a.w * a.h), most = REGIONS.map(() => 0)
  for (let k = 0; k < seen.length; k++) {
    if (seen[k]) continue
    const mine = a.region[k], todo = [k]
    let dry = 0
    seen[k] = 1
    while (todo.length) {
      const n = todo.pop()!, x = n % a.w
      if (a.level[n]) dry++
      for (const o of [x ? n - 1 : -1, x < a.w - 1 ? n + 1 : -1, n - a.w, n + a.w]) {
        if (o < 0 || o >= seen.length) continue
        if (a.region[o] === mine) { if (!seen[o]) { seen[o] = 1; todo.push(o) } }
        else assert.ok(isNeutral(mine) || isNeutral(a.region[o]), `seed ${seed}: ${REGIONS[mine]} touch ${REGIONS[a.region[o]]} at ${n % a.w}, ${(n / a.w) | 0}`)
      }
    }
    most[mine] = Math.max(most[mine], dry)
  }
  most.forEach((n, c) => assert.ok(n > (c < COLORS ? 5000 : c === Colorless ? 3500 : 400), `seed ${seed}: only ${n} tiles of ${REGIONS[c]} in one piece`))
}

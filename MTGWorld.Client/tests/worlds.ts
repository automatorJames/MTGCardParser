import assert from 'node:assert/strict'
import { type Area, Barrier, Colorless, COLORS, GROWTH, Hurdle, isNeutral, LANDS, openPass, REGIONS, SOLID, tileAt } from '../src/world/area.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { rng } from '../src/world/rng.ts'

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

/** Wherever one could get to by any means whatever, short of going through what is solid: over trees, through water, and by corners too. */
function scramble(a: Area, x: number, y: number): Uint8Array {
  const seen = new Uint8Array(a.w * a.h), todo = [tileAt(a, x, y)]
  seen[todo[0]] = 1
  while (todo.length) {
    const k = todo.pop()!, i = k % a.w, j = (k / a.w) | 0
    for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) {
      if (i + u < 0 || j + v < 0 || i + u >= a.w || j + v >= a.h) continue
      const n = k + v * a.w + u
      if (!seen[n] && a.blocked[n] !== SOLID) { seen[n] = 1; todo.push(n) }
    }
  }
  return seen
}

/** Every world is whole: six cells, shut off from one another until gates are opened, with all in each that there should be. */
export function checkWorlds(first: number, last: number) {
  for (let seed = first; seed <= last; seed++) {
    const a = makeOverworld(seed), r = rng(seed), said = `seed ${seed}: `
    const cellOf = (s: { x: number; y: number }) => a.cell![tileAt(a, s.x, s.y)]
    const keeps = a.sites.filter(s => s.kind === 'keep'), passes = a.sites.filter(s => s.pass)
    assert.deepEqual(keeps.map(s => s.region).sort(), [...LANDS].sort(), said + 'keeps')
    assert.equal(a.region[tileAt(a, a.w / 2, a.h / 2)], Colorless, said + 'the middle has a color')
    assert.equal(passes.length, 8, said + 'passes')
    assert.deepEqual(passes.map(s => s.which), [0, 1, 2, 3, 4, 5, 6, 7])
    assert.equal(passes.filter(s => s.pass!.joins.includes(Colorless)).length, 3)
    for (const s of a.sites) assert.equal(a.sites[s.id], s)

    // While the gates are shut, nothing leads out of any cell, and everything in it can be walked to.
    for (const keep of keeps) {
      const dry = reach(a, keep.ex, keep.ey), any = scramble(a, keep.ex, keep.ey), land = keep.region
      for (let k = 0; k < any.length; k++) if (any[k] && a.cell![k] !== land) assert.fail(`${said}${REGIONS[land]} lead to ${REGIONS[a.cell![k]]} at ${k % a.w}, ${(k / a.w) | 0}`)
      const here = a.sites.filter(s => cellOf(s) === land && !s.pass)
      for (const s of here) if (s.kind !== 'sign') assert.ok(dry[tileAt(a, s.ex, s.ey)], `${said}${s.name} can't be reached`)
      for (const [kind, least] of [['town', 2], ['dungeon', 1], ['shrine', 1], ['castle', 3], ['landmark', 3]] as const) assert.ok(here.filter(s => s.kind === kind).length >= least, `${said}too few of ${kind} in ${REGIONS[land]}`)
      assert.ok(here.some(s => s.kind === 'town' && s.region === land && Math.hypot(s.x - keep.x, s.y - keep.y) < 36), `${said}no town near the keep of ${REGIONS[land]}`)
      assert.deepEqual(here.filter(s => s.kind === 'landmark').map(s => s.which), [0, 1, 2].map(i => LANDS.indexOf(land as 0) * 3 + i))
      for (const s of passes) { const at = s.pass!.joins.indexOf(land); if (at >= 0) { const p = s.pass!.posts[at]; assert.ok(dry[tileAt(a, p.x, p.y)], `${said}no way to ${s.name}`) } }
    }

    // Opened in whatever order, each gate leads on, until everything can be reached.
    const start = keeps[Math.floor(r() * 5)], shut = [...passes]
    while (shut.length) {
      const seen = reach(a, start.ex, start.ey), ready = shut.filter(s => s.pass!.posts.some(p => seen[tileAt(a, p.x, p.y)]))
      assert.ok(ready.length, `${said}no gate left to open`)
      const s = ready[Math.floor(r() * ready.length)]
      openPass(a, s.id)
      shut.splice(shut.indexOf(s), 1)
      const now = reach(a, start.ex, start.ey)
      for (const land of s.pass!.joins) { const k = keeps.find(o => o.region === land)!; assert.ok(now[tileAt(a, k.ex, k.ey)], `${said}${s.name} doesn't lead to ${k.name}`) }
    }
    const seen = reach(a, start.ex, start.ey)
    for (const s of a.sites) if (s.kind !== 'sign') assert.ok(seen[tileAt(a, s.ex, s.ey)], `${said}${s.name} can't be reached at last`)
    // No two places are called the same, or nobody could say which is meant.
    for (const kind of ['town', 'dungeon', 'shrine', 'castle']) { const names = a.sites.filter(s => s.kind === kind).map(s => s.name), twice = names.filter((n, i) => names.indexOf(n) !== i); assert.deepEqual(twice, [], `${said}two called ${twice[0]}`) }
    checkGates(a, seed)
    checkLands(a, seed)
    checkOwners(seed)
  }
}

/** Each way through is clear and as wide as it says, with walls on either side. */
function checkGates(a: Area, seed: number) {
  for (const s of a.sites) {
    if (!s.pass) continue
    const i = Math.floor(s.x), j = Math.floor(s.y), { half, joins } = s.pass, said = `seed ${seed}: ${s.name} `
    assert.ok(half * 2 + 1 >= 3 && half * 2 + 1 <= 5)
    for (let v = -4; v <= 4; v++) for (let u = -half; u <= half; u++) { const k = (j + v) * a.w + i + u; assert.ok(!a.blocked[k] && !a.hurdle[k] && a.level[k] === 1, said + 'is in the way of itself') }
    for (let v = -1; v <= 1; v++) for (const u of [-half - 1, half + 1]) assert.equal(a.barrier![(j + v) * a.w + i + u], Barrier.Gate)
    assert.deepEqual(s.pass.posts.map(p => a.cell![tileAt(a, p.x, p.y)]), [...joins], said + 'joins others than it says')
  }
}

/** The look of things may follow who owns them, but never what can be walked on. */
function checkOwners(seed: number) {
  const a = makeOverworld(seed), owners = Object.fromEntries(a.territories!.map((t, i) => [t.id, (t.native + 1 + (i % 4)) % 5])), b = makeOverworld(seed, owners)
  for (const key of ['level', 'ground', 'blocked', 'hurdle', 'cell', 'barrier', 'territory'] as const) assert.ok(Buffer.from(a[key]!).equals(Buffer.from(b[key]!)), `seed ${seed}: ${key} changed with the owners`)
  assert.deepEqual(a.sites, b.sites)
  assert.equal(a.props.length, b.props.length)
  assert.ok(a.props.every((p, i) => p.x === b.props[i].x && p.y === b.props[i].y))
  for (const t of b.territories!) assert.equal(t.owner, t.heart ? t.land : owners[t.id])
  for (let k = 0; k < b.region.length; k++) { const t = b.territories![b.territory![k] - 1]; if (t && t.owner !== t.native) assert.equal(b.region[k], t.owner) }
  assert.ok(b.props.some((p, i) => p.type !== a.props[i].type))
}

/** Every land has a great heart and three patches in the colors of its allies; there is some of each kind of no-man's land, and no two colors touch but within one land. */
function checkLands(a: Area, seed: number) {
  const said = `seed ${seed}: `, wild = REGIONS.map(() => 0)
  for (let k = 0; k < a.w * a.h; k++) {
    const mine = a.region[k], x = k % a.w
    if (isNeutral(mine)) { if (a.level[k]) wild[mine]++; continue }
    for (const o of [x < a.w - 1 ? k + 1 : k, k + a.w]) if (o < a.region.length && !isNeutral(a.region[o]) && a.cell![o] !== a.cell![k]) assert.fail(`${said}${REGIONS[mine]} touch ${REGIONS[a.region[o]]} at ${x}, ${(k / a.w) | 0}`)
  }
  for (const c of [5, 6, 7]) assert.ok(wild[c] > 400, `${said}only ${wild[c]} tiles of ${REGIONS[c]}`)
  const list = a.territories!
  assert.equal(list.length, 24)
  assert.equal(new Set(list.map(t => t.name)).size, 24)
  for (const t of list) {
    assert.equal(list[t.id - 1], t)
    assert.ok(t.heart ? t.size > (t.land < COLORS ? 10000 : 6000) : t.size > 700 && t.size < 4200, `${said}${t.name} has ${t.size} tiles`)
    assert.equal(a.sites[t.seat].kind, t.heart ? 'keep' : 'castle')
    assert.equal(a.sites[t.seat].territory, t.id)
    assert.ok(t.neighbors.length && t.neighbors.every(n => list[n - 1].neighbors.includes(t.id)))
    if (!t.heart && t.land < COLORS) assert.ok(Math.abs(t.land - t.native) === 1 || Math.abs(t.land - t.native) === 4, `${said}${t.name} is no ally`)
    if (!t.heart) assert.ok(t.neighbors.includes(LANDS.indexOf(t.land as 0) + 1), `${said}${t.name} doesn't border on its land`)
  }
  // Nothing that grows or has to be jumped stands where something solid does.
  for (const p of a.props) { const k = tileAt(a, p.x, p.y); assert.ok(!a.barrier![k] && (a.blocked[k] === 0 || a.blocked[k] === GROWTH) && (!a.hurdle[k] || a.hurdle[k] === Hurdle.Low), said + p.type) }
}

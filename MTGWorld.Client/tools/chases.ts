import { chases, type Chase, HANDS } from '../tests/evader.ts'
import { makeOverworld } from '../src/world/overworld.ts'

// How often a player who would rather not be caught gets away, by whom, where and how: node --experimental-strip-types tools/chases.ts [how many to a world]

const many = Number(process.argv[2] ?? 60), WORLDS = [[1, 0], [2, 2], [3, 6], [4, 14], [5, 22], [6, 29]] as const
const table = (title: string, all: Chase[], by: (c: Chase) => string) => {
  const sorts = new Map<string, Chase[]>()
  for (const c of all) sorts.set(by(c), [...(sorts.get(by(c)) ?? []), c])
  console.log(`  ${title}: ` + [...sorts].sort((a, b) => a[0].localeCompare(b[0], 'en', { numeric: true })).map(([k, l]) => `${k} ${Math.round((100 * l.filter(c => !c.caught).length) / l.length)}% (${l.length})`).join(', '))
}
const mean = (l: number[]) => (l.reduce((a, b) => a + b, 0) / (l.length || 1)).toFixed(2)
const flat = process.argv[4] === 'flat', make = (seed: number) => { const w = makeOverworld(seed); if (flat) { w.blocked.fill(0); w.hurdle.fill(0); w.level.fill(1); w.ground.fill(0) } return w }
for (const [name, hand] of Object.entries(HANDS)) {
  if (process.argv[3] && process.argv[3] !== 'all' && process.argv[3] !== name) continue
  const t0 = performance.now(), all = [...chases(hand, WORLDS, many, make)]
  console.log(`${name}: got away ${((100 * all.filter(c => !c.caught).length) / all.length).toFixed(1)}% of ${all.length}; begun at ${mean(all.map(c => c.begun))}, ${mean(all.map(c => c.took))} s, ${mean(all.map(c => c.hits))} blows, came within ${mean(all.filter(c => !c.caught).map(c => c.near).filter(isFinite))} of those who got away; within 1.6 of ${Math.round((100 * all.filter(c => c.near < 1.6).length) / all.length)}%; ${((performance.now() - t0) / 1000).toFixed(1)} s to work out`)
  table('strength', all, c => `${c.a.traits!.strength}`)
  table('pace', all, c => { const p = c.a.traits!.pace; return p < 0.8 ? 'a <0.8' : p < 1 ? 'b <1' : p < 1.08 ? 'c <1.08' : 'd fast' })
  table('land', all, c => `${c.land}`)
  table('sort', all, c => (c.a.traits!.jumps ? 'leaps' : c.a.traits!.still ? 'still' : c.a.traits!.grip < 9 ? 'heavy' : 'plain'))
  table('poise', all, c => { const p = c.a.traits!.poise; return p < 0.35 ? 'a low' : p < 0.7 ? 'b mid' : p < 1 ? 'c high' : 'd firm' })
  table('end', all, c => c.why)
}

import { checkWorlds } from '../tests/worlds.ts'

// Says which of a run of seeds make a world that is whole (tests/worlds.ts): node --experimental-strip-types tools/seeds.ts 1 100

const [first, last] = process.argv.slice(2).map(Number), good: number[] = []
for (let seed = first; seed <= last; seed++) try { checkWorlds(seed, seed); good.push(seed) } catch (e) { console.error(String((e as Error).message).split('\n')[0]) }
console.log(good.join(', '))

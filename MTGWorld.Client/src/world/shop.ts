import type { Area, Site } from './area.ts'
import { hash2 } from './rng.ts'

// Card shops: which town has how good a one. What stands and who hangs about in it is in shops/, and what it has to sell is the
// server's business (MTGWorld.Server/Market.cs), which knows the shop by its town and its grade.

/** 0 is the shop on the corner that any town has, 1 a better one further off, and 2 one of the few worth a journey. */
export type Grade = 0 | 1 | 2

/**
 * The grade of every town's shop, by the town, for a player who starts at one. The best are the hardest to reach: in
 * each home region but the player's own, the town furthest from where they begin. Past a third of the way across the
 * map, and anywhere in the land with no color, shops are better than at home.
 */
export function shopGrades(world: Area, home: { x: number; y: number; region: number }): Map<number, Grade> {
  const towns = world.sites.filter(s => s.kind === 'town'), far = (s: Site) => Math.hypot(s.x - home.x, s.y - home.y)
  const grades = new Map<number, Grade>(towns.map(s => [s.id, s.region === 8 || far(s) > world.w * 0.36 ? 1 : 0]))
  for (const region of [0, 1, 2, 3, 4, 8]) {
    if (region === home.region) continue
    const last = towns.filter(s => s.region === region).sort((a, b) => far(b) - far(a))[0]
    if (last) grades.set(last.id, 2)
  }
  return grades
}

/** How grand a town's card shop is: 0 has two rooms, 1 three, 2 three on two stories, and 3 four on two stories. */
export type Splendor = 0 | 1 | 2 | 3
const splendid = new WeakMap<Area, Map<number, Splendor>>()

/**
 * How grand the shop of a town is, outside and in. It goes by the world alone and not by who plays in it, as the same people live there for everyone.
 * Whichever is one of the best for anybody (grade 2, wherever they begin) is of the grandest, and so is one in each no man's land. Where a player begins there are three rooms.
 */
export function splendorOf(world: Area, town: Pick<Site, 'id'>): Splendor {
  let all = splendid.get(world)
  if (!all) {
    all = new Map()
    const towns = world.sites.filter(s => s.kind === 'town')
    for (const t of towns) { const chance = hash2(t.id, 41, world.seed); all.set(t.id, chance < 0.4 ? 0 : chance < 0.75 ? 1 : 2) }
    for (const region of [5, 6, 7]) { const one = towns.filter(t => t.region === region).sort((a, b) => hash2(a.id, 43, world.seed) - hash2(b.id, 43, world.seed))[0]; if (one) all.set(one.id, 3) }
    const homes = [0, 1, 2, 3, 4].flatMap(color => {
      const keep = world.sites.find(s => s.kind === 'keep' && s.region === color), far = (s: Site) => Math.hypot(s.x - keep!.x, s.y - keep!.y)
      return keep ? towns.filter(t => t.region === color).sort((a, b) => far(a) - far(b)).slice(0, 1) : []
    })
    for (const home of homes) for (const [id, grade] of shopGrades(world, home)) if (grade === 2) all.set(id, 3)
    for (const home of homes) all.set(home.id, 1)
    splendid.set(world, all)
  }
  return all.get(town.id) ?? 0
}

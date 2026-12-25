import type { Area, Site } from './area.ts'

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

import type { Area } from '../area.ts'
import type { Sim } from '../sim.ts'
import { put, spot } from './index.ts'

// What stands about in every town, in the first of its places that has room.

const HATTER: [number, number][] = [[26.5, 16.5], [26.5, 13.5], [12.5, 16.5], [27.5, 17.5], [24.5, 22.5]]

export function townToys(sim: Sim, town: Area) {
  const by = sim.town!, hatter = spot(town, HATTER, 1)
  if (hatter) put(town, { piece: 'hatter', name: 'The Hatter', tall: 2.9, reach: 2.1, prompt: 'Try a hat on', act: s => { s.wants.push({ kind: 'open', screen: 'hatter', with: { town: by.id, name: by.name } }) } }, ...hatter, 1)
}

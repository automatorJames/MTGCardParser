import { type Area, tileAt } from '../area.ts'
import type { Sim } from '../sim.ts'
import { put, spot } from './index.ts'
import { lookAt } from '../sim/places.ts'

// What stands about in every town, in the first of its places that has room.

const HATTER: [number, number][] = [[26.5, 16.5], [26.5, 13.5], [12.5, 16.5], [27.5, 17.5], [24.5, 22.5]]

const PAPER: [number, number][] = [[14.5, 13.5], [13.5, 13.5], [14.5, 16.5], [12.5, 13.5], [21.5, 19.5]]

export function townToys(sim: Sim, town: Area) {
  const by = sim.town!, hatter = spot(town, HATTER, 1), paper = spot(town, PAPER)
  if (hatter) put(town, { piece: 'hatter', name: 'The Hatter', tall: 2.9, reach: 2.1, prompt: 'Try a hat on', act: s => { s.wants.push({ kind: 'open', screen: 'hatter', with: { town: by.id, name: by.name } }) } }, ...hatter, 1)
  if (paper) put(town, { piece: 'newsstand', name: 'The Daily Mulligan', tall: 2.4, reach: 2.1, prompt: 'Read the paper', act: s => { s.happenAt('paper', s.near ?? s.player); s.wants.push({ kind: 'open', screen: 'mulligan' }) } }, ...paper)
  // Whoever was standing there steps aside.
  for (const a of sim.actors) {
    if (!town.blocked[tileAt(town, a.x, a.y)]) continue
    let best = Infinity, at = { x: a.x, y: a.y }
    for (let y = Math.floor(a.y) - 4; y <= a.y + 4; y++) for (let x = Math.floor(a.x) - 4; x <= a.x + 4; x++) { const d = Math.hypot(x + 0.5 - a.x, y + 0.5 - a.y); if (d < best && !town.blocked[tileAt(town, x, y)]) { best = d; at = { x: x + 0.5, y: y + 0.5 } } }
    a.x = a.hx = a.tx = a.bx = a.safeX = at.x
    a.y = a.hy = a.ty = a.by = a.safeY = at.y
  }
  // One town of each land has a gallery, where others have a chapel.
  const chapel = town.sites.find(s => s.kind === 'door' && s.id === 5), first = sim.world.sites.find(s => s.kind === 'town' && s.region === by.region)
  if (chapel && first === by) chapel.name = 'The Gallery'
  // The well that is there already, which turns out to answer.
  const well = town.sites.find(s => s.kind === 'thing' && s.x === 17.5 && s.y === 13.5)
  if (well) { well.prompt = 'Ask the well'; well.act = (s, it) => { lookAt(s, it); s.wants.push({ kind: 'open', screen: 'well' }) } }
}

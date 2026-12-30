import { type Area, tileAt } from '../area.ts'
import type { Sim } from '../sim.ts'
import { hasGallery } from '../talk/who.ts'
import { put, spot } from './index.ts'
import { lookAt } from '../sim/places.ts'
import { spotsNear } from '../town.ts'

// What stands about in every town, in the first of its places that has room.

/** Where the outfitter stands, and the paper: by the square, somewhat apart, and not before a door. */
const beside = (town: Area, way: number, wide: number): [number, number] | null => {
  const { x, y } = town.square!
  return spot(town, spotsNear(town, x + way * 5, y + 1, 10, (u, v) => Math.hypot(u - x, v - y) > 3.6 + wide && !town.sites.some(s => s.kind === 'thing' && Math.hypot(s.x - u, s.y - v) < 1.7 + wide) && !town.sites.some(s => (s.kind === 'door' || s.kind === 'shopfront') && Math.abs(s.ex - u) < 1.6 + wide && v > s.y - 1 && v < s.ey + 2)), wide)
}

export function townToys(sim: Sim, town: Area) {
  const by = sim.town!, side = (by.id * 7) % 3 ? 1 : -1, cart = beside(town, side, 1)
  if (cart) put(town, { piece: 'outfitter', name: 'The Outfitter', tall: 2.9, reach: 2.1, prompt: 'Look at the equipment', act: s => { s.wants.push({ kind: 'open', screen: 'outfitter', with: { town: by.id, name: by.name } }) } }, ...cart, 1)
  const paper = beside(town, -side, 0)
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
  const chapel = town.sites.find(s => s.kind === 'door' && s.id === 5), gallery = hasGallery(sim.world, by)
  if (chapel && gallery) chapel.name = 'The Gallery'
  // The well that is there already, which turns out to answer.
  const well = town.sites.find(s => s.id === 50)
  if (well) { well.prompt = 'Ask the well'; well.act = (s, it) => { lookAt(s, it); s.wants.push({ kind: 'open', screen: 'well' }) } }
}

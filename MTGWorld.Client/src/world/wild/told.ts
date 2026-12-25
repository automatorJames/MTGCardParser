import { Ground, tileAt } from '../area.ts'
import type { Sim } from '../sim.ts'
import type { Point } from '../path.ts'
import type { System } from '../systems/system.ts'

// What the game's server says of the surprises on the road (parts.wild, MTGWorld.Server/Wild). It decides what there is; where in the world it is, is decided here.

/** A card of the player's that somebody else has. */
export interface AwayCard { id: number; name: string; set: string; foil: boolean; flaw: string | null; wear: number; grade: string; worth: number }
/** One that got away: foe is what it was called, in the middle of a sentence. */
export interface Away { id: number; creature: string; foe: string; strength: number; shiny: boolean; cards: AwayCard[] }
export interface Scrap { id: number; card: string }
export interface Dare { id: number; creature: string; foe: string; strength: number; card: string; copy: number; theirs: string; round: number }
export interface Cat { key: string; name: string; coat: number; place: string; times: number; met: string }
export interface Wild { shiny: number | null; away: Away[]; scraps: Scrap[]; dare: Dare | null; cats: Cat[]; stones: number[]; nextCat: number }
export const NOTHING: Wild = { shiny: null, away: [], scraps: [], dare: null, cats: [], stones: [], nextCat: 0 }

/** A system that goes by it. */
export interface Hears extends System { told: Wild }
/** Tells all of them. */
export function tell(sim: Sim, wild: Wild) { for (const s of sim.systems) if ('told' in s) (s as Hears).told = wild }

/** Open ground so far from a spot, in the same part of the world, dry, off the roads and clear of every place; or null where there is none to be had. */
export function spotNear(sim: Sim, from: Point, least: number, most: number): Point | null {
  const a = sim.world, cell = a.cell?.[tileAt(a, from.x, from.y)]
  for (let tries = 0; tries < 900; tries++) {
    // Further and further out, if it comes to that.
    const way = sim.random() * Math.PI * 2, far = least + sim.random() * (most - least) * (1 + Math.floor(tries / 300)), x = Math.floor(from.x + Math.cos(way) * far), y = Math.floor(from.y + Math.sin(way) * far), k = y * a.w + x
    if (x < 3 || y < 3 || x >= a.w - 3 || y >= a.h - 3 || a.blocked[k] || a.hurdle[k] || !a.level[k] || a.ground[k] !== Ground.Natural || !sim.reached[k] || (a.cell && a.cell[k] !== cell)) continue
    if (a.sites.some(s => Math.hypot(s.x - x, s.y - y) < 5)) continue
    return { x: x + 0.5, y: y + 0.5 }
  }
  return null
}

const WAYS = ['east', 'southeast', 'south', 'southwest', 'west', 'northwest', 'north', 'northeast']
/** Which way one thing lies from another, in a word. */
export const wayTo = (from: Point, to: Point): string => WAYS[(Math.round(Math.atan2(to.y - from.y, to.x - from.x) / (Math.PI / 4)) + 8) % 8]

/** Several cards in one sentence, each named once and with how many there are of it. */
export function namesOf(cards: { name: string }[]): string {
  const count = new Map<string, number>()
  for (const { name } of cards) count.set(name, (count.get(name) ?? 0) + 1)
  const all = [...count].map(([name, n]) => (n > 1 ? `${n} ${name}` : name))
  return all.length > 1 ? `${all.slice(0, -1).join(', ')} and ${all[all.length - 1]}` : all[0] ?? ''
}

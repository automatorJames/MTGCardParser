import { type Area, type Site, SOLID } from '../area.ts'
import type { Sim } from '../sim.ts'
import type { Actor } from '../sim/types.ts'

/** What there is behind a door or down a hole: a cottage, a card shop, a dungeon. How it is drawn is in render/insides, by the same name. */
export interface Plan {
  name: string
  /** Makes the inside of it as it is when no one has been there. It is kept from then on. */
  make(sim: Sim, door: Site): Area
  /** Who is in there. They are called together each time anyone comes in, or if the plan is lasting, once, and then stay as they were left. */
  people?(sim: Sim, inside: Area, door: Site): Actor[]
  lasting?: boolean
  /** What there is to remember of it in a saved game, as json, and how that is put back. */
  save?(inside: Area, people: Actor[]): unknown
  load?(sim: Sim, inside: Area, people: Actor[], saved: unknown): void
}

export interface Furniture {
  /** What it is, by which its looks are found (art/pieces). */
  piece: string
  /** Its middle, and the tiles it stands on: from one corner to the other, both included. */
  at: [number, number]
  on: [number, number, number, number]
  /** How far it is turned about its middle, as seen from above, against the clock. */
  turn?: number
  /** What the player can do with it: where they stand for that, how near its middle they must be, how high its name hangs, and what happens, if it isn't to read the next of its lines. */
  use?: { name: string; verb?: string; from: [number, number]; reach: number; tall: number; lines: string[]; act?: Site['act']; prompt?: Site['prompt'] }
}

/** A lamp in a room: where it hangs, x east, y south and up from the floor; its color, how strong it is and how far it reaches. */
export interface Lamp { x: number; y: number; up: number; color?: number; strong?: number; far?: number }

/** A room with four walls, told by what stands in it. */
export interface Furnished extends Plan {
  furniture: readonly Furniture[]
  size: [number, number]
  lamps: readonly Lamp[]
}

/** Makes a plan of a list of furniture. finish sees to whatever is particular about one room of the kind; title is what it is called, if not what stands on its door. */
export function furnished(o: { name: string; furniture: readonly Furniture[]; size?: [number, number]; lamps?: readonly Lamp[]; title?(sim: Sim, door: Site): string; finish?(sim: Sim, room: Area, door: Site): void } & Pick<Plan, 'people' | 'lasting' | 'save' | 'load'>): Furnished {
  const { size = [ROOM_W, ROOM_H], lamps = [], title, finish, ...plan } = o
  return { ...plan, size, lamps, make: (sim, door) => { const room = enclose(door, title?.(sim, door) ?? door.name, plan.furniture, size); finish?.(sim, room, door); return room } }
}

export const ROOM_W = 11, ROOM_H = 9

/** Four walls with furniture in them, open at the front, and one way out, in the middle of it. */
export function enclose(door: Site, name: string, furniture: readonly Furniture[], [w, h]: [number, number] = [ROOM_W, ROOM_H]): Area {
  const blocked = new Uint8Array(w * h), mid = Math.floor(w / 2)
  const shut = (x0: number, y0: number, x1: number, y1: number) => { for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) blocked[y * w + x] = SOLID }
  shut(0, 0, w - 1, 0); shut(0, 0, 0, h - 1); shut(w - 1, 0, w - 1, h - 1)
  // The front is open to the viewer, but there is only one way out.
  shut(0, h - 1, mid - 1, h - 1); shut(mid + 1, h - 1, w - 1, h - 1)
  const sites: Site[] = []
  furniture.forEach(({ piece, at: [x, y], on, use }, id) => {
    shut(...on)
    if (use) sites.push({ id, kind: 'thing', name: use.name, region: door.region, x, y, ex: use.from[0], ey: use.from[1], v: 0.5, lines: use.lines, piece, reach: use.reach, tall: use.tall, verb: use.verb, act: use.act, prompt: use.prompt })
  })
  sites.push({ id: 99, kind: 'exit', name: 'Outside', region: door.region, x: mid + 0.5, y: h - 0.5, ex: mid + 0.5, ey: h - 0.8, v: 0 })
  return {
    kind: 'room', name, seed: 1, w, h, region: new Uint8Array(w * h).fill(door.region), level: new Uint8Array(w * h).fill(1),
    ground: new Uint8Array(w * h), blocked, hurdle: new Uint8Array(w * h), props: [], houses: [], sites, start: { x: mid + 0.5, y: h - 1.9 },
  }
}

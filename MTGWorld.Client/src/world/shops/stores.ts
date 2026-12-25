import { type Area, SOLID } from '../area.ts'
import { townsfolk } from '../people.ts'
import { type Furnished, furnished } from '../rooms/plan.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import type { Actor } from '../sim/types.ts'
import { storeOf } from '../talk/who.ts'
import { type Keeper, KEEPERS } from './keepers.ts'
import { type Layout, LAYOUTS } from './layouts.ts'

// The game stores: each land's is a building of its own kind, laid out in two ways, and no two towns of a land have one of the same colors.

/** Whether a land's stores have a trade of their own past buying and selling (MTGWorld.Server/Shops): in no man's land they go by the book. */
export const ownWays = (region: number): boolean => region < 5 || region === 8

export { storeOf }

/** Who keeps the store of the town the player is in. */
export function keeperOf(sim: Sim): { name: string; look: string; lines: string[] } {
  const { nth, way } = storeOf(sim.world, sim.town!), k: Keeper = KEEPERS[sim.town!.region][way], first = k.first[(nth >> 1) % k.first.length]
  // The machines are named the other way about.
  return { name: k.family.startsWith('the ') || k.family === 'Attendant' ? `${first}${k.family === 'Attendant' ? '' : ` ${k.family}`}` : `${first} ${k.family}`, look: k.look, lines: k.lines }
}

/** Who is in: whoever keeps it, whoever helps, and those at the tables or looking about. The same people each time. */
function patrons({ keeper, hand, seats, about }: Layout) {
  return (sim: Sim, room: Area): Actor[] => {
    // They come from all over, so that none is out in the street as well.
    const { id, region } = sim.town!, r = rng(7000 + id * 13), people = townsfolk(r, (region + 1 + (id % 8)) % 9, 14).filter(o => o.size > 0.85)
    const counter = room.sites.find(s => s.act && s.piece !== undefined && s.id === 0)!, who = keeperOf(sim)
    const stand = (at: { x: number; y: number; facing?: number }, a: Actor) => { if (at.facing !== undefined) a.facing = a.stays = at.facing; return a }
    const kept = stand(keeper, Object.assign(actor(sim, who.look, region, who.name, null, keeper.x, keeper.y), { serves: counter }))
    const block = hand && room.sites.find(s => s.id === 1)
    const helped = hand && stand(hand, Object.assign(actor(sim, 'auctioneer', region, 'the Auctioneer', null, hand.x, hand.y), { serves: block }))
    if (helped) helped.name = `${people.pop()?.name.split(' ')[0] ?? 'Gull'} the Auctioneer`
    return [kept, ...(helped ? [helped] : []), ...[...seats, ...about].flatMap(at => {
      const one = people.shift()
      if (!one) return []
      return [stand(at, Object.assign(actor(sim, 'villager', region, one.name, null, at.x, at.y), { variant: one.variant, size: one.size }))]
    })]
  }
}

export const planName = (region: number, way: number): string => `store ${region}/${way}`

/** All of them as plans. */
export const makeStores = (): Furnished[] => Object.entries(LAYOUTS).flatMap(([region, ways]) => ways.map((l, way) => furnished({
  name: planName(+region, way), size: l.size, furniture: l.furniture, lamps: l.lamps, people: patrons(l),
  title: sim => storeOf(sim.world, sim.town!).name,
  finish(sim, room) {
    room.seed = storeOf(sim.world, sim.town!).tone
    for (const [x0, y0, x1, y1] of l.shut) for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) room.blocked[y * room.w + x] = SOLID
  },
})))

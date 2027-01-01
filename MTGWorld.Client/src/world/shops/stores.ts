import { type Area, type Site } from '../area.ts'
import { townsfolk } from '../people.ts'
import { seatThem } from '../rooms/regulars.ts'
import type { Plan } from '../rooms/plan.ts'
import { hash2, rng } from '../rng.ts'
import { type Splendor, splendorOf } from '../shop.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import { type Actor, turnTo } from '../sim/types.ts'
import { drive } from '../sim/body.ts'
import { type Soul, soulsIn, storeOf } from '../talk/who.ts'
import { build, enter, type Kid, roomAt, type Shop, type Town } from './house.ts'
import { KEEPERS } from './keepers.ts'
import { LANDS } from './lands/index.ts'
import { scenes } from './scenes.ts'

// The card shops: every land's are buildings of its own kind, told in a file of its own (shops/lands), of two to four rooms by how grand the
// town's is (splendorOf); and no two in the world have the same things in them. Here one is made for its town, and peopled.

/** Whether a land's stores have a trade of their own past buying and selling (MTGWorld.Server/Shops): in no man's land they go by the book. */
export const ownWays = (region: number): boolean => region < 5 || region === 8

export { storeOf }

const built = new WeakMap<Area, Map<number, Shop>>()
/** How the shop of a town is built and what stands in it. It goes by the world alone. */
export function shopOf(world: Area, town: Site): Shop {
  let all = built.get(world)
  if (!all) {
    all = new Map()
    const seen = new Set<string>(), store = scenes()
    for (const t of world.sites.filter(s => s.kind === 'town').sort((a, b) => a.id - b.id)) {
      const it = townOf(world, t)
      for (let again = 0; ; again++) {
        const shop = build(LANDS[t.region](it), it, store, again), set = [...shop.scenes].sort().join()
        if (seen.has(set) && again < 40) continue
        seen.add(set)
        all.set(t.id, shop)
        break
      }
    }
    built.set(world, all)
  }
  return all.get(town.id)!
}
/** What its land knows of a town. as is for looking at a shop grander or plainer than the town's is. */
export function townOf(world: Area, { id, region }: Site, as?: Splendor): Town {
  const { nth, way, tone } = storeOf(world, { id, region } as Site), luck = (salt: number) => hash2(id * 7 + 3, salt, 1201)
  return { id, region, nth, way, tone, splendor: as ?? splendorOf(world, { id }), luck, among: (salt, list) => list[Math.floor(luck(salt) * list.length)] }
}

/** Who keeps the store of the town the player is in. */
export function keeperOf(sim: Sim): { name: string; look: string; lines: string[] } {
  const { name, look } = soulsIn(sim.world, sim.town!.id, 'store')[0], { way } = storeOf(sim.world, sim.town!)
  return { name, look, lines: KEEPERS[sim.town!.region]?.[way].lines ?? [] }
}

/** Who is in: whoever keeps it, whoever helps, and those at the tables or looking about; the marshal, and those who play for ante; and the youngsters at their games. The same people each time. */
function people(sim: Sim, room: Area): Actor[] {
  const shop = room.shop!, { id, region } = sim.town!, [keeps, ...rest] = soulsIn(sim.world, id, 'store'), helps = shop.hand && rest[0]?.trade === 'Auctioneer' ? rest.shift() : undefined, [marshal, ...players] = soulsIn(sim.world, id, 'hall')
  const come = (s: Soul, at: { x: number; y: number; facing?: number }, serves?: Site): Actor => {
    const a = Object.assign(actor(sim, s.look as Actor['look'], region, s.name, null, at.x, at.y), { variant: s.variant, size: s.size, soul: s.id, serves })
    if (at.facing !== undefined) a.facing = a.stays = at.facing
    return a
  }
  const thing = (n: number) => room.sites.find(s => s.id === n && s.piece === shop.furniture[n].piece), places = placesOf(shop, rest.length)
  const regulars = players.slice(0, shop.chairs.length).map((s, i) => come(s, shop.chairs[i]))
  seatThem(room, regulars)
  return [come(keeps, shop.keeper, thing(0)), ...(helps ? [come(helps, shop.hand!, thing(1))] : []), ...rest.slice(0, places.length).map((s, i) => come(s, places[i])), come(marshal, shop.marshal), ...regulars, ...youngsters(sim, shop)]
}

/** Where those are who have only come to play or to look about: some in every room, and never one alone at a table while there is anywhere else. */
function placesOf(shop: Shop, many: number): { x: number; y: number; facing?: number }[] {
  const rooms = shop.rooms.map(r => {
    const here = (o: { x: number; y: number }) => roomAt(shop, o.x, o.y) === r, seats = shop.seats.filter(here), all: { x: number; y: number; facing?: number }[][] = shop.about.filter(here).map(o => [o])
    for (let i = 0; i < seats.length; i += 2) all.splice(i, 0, seats.slice(i, i + 2))
    return all
  }), places: { x: number; y: number; facing?: number }[] = []
  while (places.length < many && rooms.some(r => r.length)) for (const r of rooms) {
    const n = r.findIndex(o => places.length + o.length <= many)
    if (n >= 0) places.push(...r.splice(n, 1)[0]); else if (places.length < many) places.push(...r.splice(0, 1).flat().slice(0, many - places.length))
  }
  return places
}

/** The youngsters, who are nobody's souls: they are here every day, and never duel for ante. */
function youngsters(sim: Sim, shop: Shop): Actor[] {
  const { id, region } = sim.town!, r = rng(4400 + id * 23), names = new Set(soulsIn(sim.world, id).map(s => s.first)), all: ReturnType<typeof townsfolk> = []
  for (let i = 0; i < 40 && all.length < shop.kids.length; i++) for (const o of townsfolk(r, (region + i) % 9, 14, 'teen')) if (!names.has(o.name)) { names.add(o.name); all.push(o) }
  return shop.kids.flatMap((k, i) => {
    const one = all[i]
    if (!one) return []
    const a = Object.assign(actor(sim, 'villager', region, one.name, null, k.x, k.y), { variant: one.variant, size: one.size, lines: k.says, kid: i })
    a.facing = a.stays = k.facing
    if (k.runs) a.mind = running(k)
    return [a]
  })
}

/** Round and round a table, with a rest now and then, and a stop for whoever talks to them. */
function running(k: Kid): Actor['mind'] {
  const wide = 1.35, deep = 1.15, cx = k.x, cy = k.y - deep
  let left = 0, runs = false
  return (sim, me, dt) => {
    const p = sim.player, near = Math.hypot(p.x - me.x, p.y - me.y)
    left -= dt
    if (left < 0) { runs = !runs; left = runs ? 2 + sim.random() * 4 : 1.5 + sim.random() * 3 }
    if (sim.speech?.of === me || !runs || near < 0.8 || sim.errand === me) {
      drive(sim, me, 0, 0, dt, 9)
      if (near < 2.5) me.facing += turnTo(me.facing, Math.atan2(p.y - me.y, p.x - me.x)) * (1 - Math.exp(-7 * dt))
      return
    }
    const a = Math.atan2((me.y - cy) / deep, (me.x - cx) / wide) + 0.45, u = cx + Math.cos(a) * wide - me.x, v = cy + Math.sin(a) * deep - me.y, far = Math.hypot(u, v) || 1
    drive(sim, me, (u / far) * 2.6, (v / far) * 2.6, dt, 9)
  }
}

export const planName = (region: number): string => `store ${region}`

/** All of them as plans, one to a land. */
export const makeStores = (): Plan[] => LANDS.map((_, region) => ({ name: planName(region), make: (sim, door) => enter(shopOf(sim.world, sim.town!), door, storeOf(sim.world, sim.town!).name), people }))

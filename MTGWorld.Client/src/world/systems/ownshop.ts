import type { Area } from '../area.ts'
import { ROSTER, sizeOf } from '../mobs.ts'
import type { Caller, OwnShop } from '../ownshop/types.ts'
import { greeting } from '../ownshop/words.ts'
import { findPath, type Point } from '../path.ts'
import { townsfolk } from '../people.ts'
import { rng } from '../rng.ts'
import { BEFORE, BEHIND, caseAt, DOOR, OWN } from '../rooms/ownshop.ts'
import type { Sim } from '../sim.ts'
import { drive } from '../sim/body.ts'
import { actor } from '../sim/people.ts'
import { say } from '../sim/places.ts'
import type { Actor } from '../sim/types.ts'
import type { System } from './system.ts'

// The shop of the player's own, as far as the world has to do with it. Everything about cards, coins and who comes is the
// server's, which is asked for the next customer while the player stands behind the counter; here they come in at the door,
// look along a shelf, walk up, and go out again.

/** Seconds between two times of asking, and how long somebody waits at the counter: a little less than the server has them wait. */
const ASKS = 5, RUSHES = 2, WAITS = 80, PACE = 2.1
/** The number of the empty shop among a town's sites (world/town.ts). */
export const SHOPFRONT = 8

export interface OwnShops extends System {
  shop: OwnShop | null
  /** Whether the server has said anything of it at all. */
  known: boolean
  /** Takes over what the server says. */
  agree(sim: Sim, shop: OwnShop | null): void
  /** Whether the shop of the town the player is in is theirs. */
  isOurs(sim: Sim): boolean
  /** Whoever stands at the counter to be served, or null. */
  waiting(sim: Sim): Caller | null
}
export const ownShopOf = (sim: Sim): OwnShops => sim.system<OwnShops>('ownshop')

export function ownshop(): OwnShops {
  let asks = 2, visitor: { who: Actor; caller: Caller; at: 'shelf' | 'counter' | 'there' | 'out'; way: Point[]; look: number; stood: number } | null = null
  const inside = (sim: Sim) => sim.area.plan === OWN
  const behind = (sim: Sim) => { const { x, y } = sim.player; return inside(sim) && x > BEHIND.x0 && x < BEHIND.x1 && y > BEHIND.y0 && y < BEHIND.y1 }
  const same = (a: Caller, b: Caller | null) => !!b && a.seed === b.seed && a.wants === b.wants && a.name === b.name
  const name = (area: Area) => { const s = area.sites.find(o => o.id === SHOPFRONT && o.kind === 'shopfront'); return s ?? null }

  function make(sim: Sim, c: Caller): Actor {
    const beast = c.creature ? ROSTER.find(k => k.name === c.creature) : undefined, region = sim.area.region[0]
    const one = townsfolk(rng(c.seed), c.seed % 5, sim.town?.name ?? 'here', 'the next town', 1)[0]
    const a = beast ? Object.assign(actor(sim, beast.look, beast.home[0] ?? region, beast.name, null, DOOR.x, DOOR.y), { size: Math.min(1.25, sizeOf((beast.life[0] + beast.life[1]) / 2)) })
      : Object.assign(actor(sim, 'villager', c.seed % 5, one.name, null, DOOR.x, DOOR.y), { variant: one.variant, size: one.size })
    return Object.assign(a, { facing: -Math.PI / 2, lines: [greeting(c)], serves: sim.area.sites.find(s => s.piece === 'own counter'), mind })
  }
  /** Walks them along; true once they are there. */
  function walk(sim: Sim, a: Actor, dt: number): boolean {
    const v = visitor!, to = v.way[0]
    if (!to) { drive(sim, a, 0, 0, dt, 10); return true }
    const dx = to.x - a.x, dy = to.y - a.y, d = Math.hypot(dx, dy)
    if (d < 0.12) { v.way.shift(); return !v.way.length }
    drive(sim, a, (dx / d) * PACE, (dy / d) * PACE, dt, 10)
    return false
  }
  const send = (sim: Sim, to: { x: number; y: number }) => { const v = visitor!; v.way = findPath(sim.area, v.who.x, v.who.y, to.x, to.y); if (!v.way.length) v.way = [{ x: to.x, y: to.y }] }
  const rushed = () => (own.shop?.rush?.minutes ?? 0) > 0
  function goOut(sim: Sim) {
    if (!visitor || visitor.at === 'out') return
    visitor.at = 'out'; visitor.who.serves = undefined; visitor.who.lines = []; send(sim, DOOR)
    if (!rushed()) return
    // In a rush the next one is at the door while this one is still on the way to it.
    const { who, way } = visitor
    who.mind = (sim, a, dt) => {
      const to = way[0]
      if (!to) { sim.actors.splice(sim.actors.indexOf(a), 1); return }
      const dx = to.x - a.x, dy = to.y - a.y, d = Math.hypot(dx, dy)
      if (d < 0.12) way.shift()
      else drive(sim, a, (dx / d) * PACE, (dy / d) * PACE, dt, 10)
    }
    visitor = null
    asks = 1
  }

  function mind(sim: Sim, a: Actor, dt: number) {
    const v = visitor
    if (!v || v.who !== a) { sim.actors.splice(sim.actors.indexOf(a), 1); return }
    const turn = (to: number) => { a.facing += Math.atan2(Math.sin(to - a.facing), Math.cos(to - a.facing)) * (1 - Math.exp(-9 * dt)) }
    if (v.at === 'there') {
      drive(sim, a, 0, 0, dt, 10)
      turn(Math.atan2(sim.player.y - a.y, sim.player.x - a.x))
      if ((v.stood += dt) > WAITS && sim.speech?.of !== a) { if (own.shop) own.shop = { ...own.shop, caller: null }; goOut(sim) }
      return
    }
    if (!walk(sim, a, dt)) return
    if (v.at === 'out') { sim.actors.splice(sim.actors.indexOf(a), 1); visitor = null; asks = Math.max(asks, 3); sim.happenAt('shopbell', { ...DOOR, region: a.region }); return }
    if (v.at === 'shelf') { turn(-Math.PI / 2); if ((v.look -= dt) > 0) return; v.at = 'counter'; send(sim, BEFORE); return }
    v.at = 'there'
    a.x = BEFORE.x; a.y = BEFORE.y
    say(sim, a, greeting(v.caller))
  }

  const own: OwnShops = {
    name: 'ownshop', shop: null, known: false,
    agree(sim, shop) {
      own.shop = shop; own.known = true
      const town = sim.trail.findLast(t => t.by.kind === 'town')?.by ?? null
      if (sim.area.kind === 'town') { const s = name(sim.area); if (s) s.name = shop && town?.id === shop.town ? shop.name : 'Shop for Sale' }
      if (!inside(sim)) return
      if (shop) sim.area.name = shop.name
      const c = shop?.caller ?? null
      if (visitor && visitor.at !== 'out') { if (same(visitor.caller, c)) { visitor.caller = c!; visitor.who.lines = [greeting(c!)] } else goOut(sim) }
      if (c && !visitor) {
        const who = make(sim, c), n = c.wants === 'buy' ? Math.floor(Math.max(0, shop!.shelf.findIndex(w => w.copy === c.copy)) / 12) : c.seed % Math.max(1, shop!.cases)
        visitor = { who, caller: c, at: 'shelf', way: [], look: 0.8 + (c.seed % 10) / 8, stood: 0 }
        sim.actors.push(who)
        send(sim, c.wants === 'sell' ? BEFORE : caseAt(n))
        if (c.wants === 'sell') visitor.at = 'counter'
        sim.happenAt('shopbell', { ...DOOR, region: who.region })
      }
    },
    isOurs: sim => !!own.shop && sim.town?.id === own.shop.town,
    waiting: sim => (inside(sim) && visitor?.at === 'there' ? visitor.caller : null),
    entered(sim, area) {
      visitor = null; asks = 2
      if (area.kind === 'town') { const s = name(area), town = sim.town; if (s) s.name = own.shop && town?.id === own.shop.town ? own.shop.name : 'Shop for Sale' }
      if (inside(sim)) sim.wants.push({ kind: 'ask', ask: 'ownshop-enter' })
    },
    step(sim, dt) {
      if (!own.shop || visitor || !behind(sim) || (asks -= dt) > 0) return
      asks = rushed() ? RUSHES : ASKS
      sim.wants.push({ kind: 'ask', ask: 'ownshop-next' })
    },
    marks(sim) {
      const s = own.shop && sim.world.sites.find(o => o.kind === 'town' && o.id === own.shop!.town)
      return s ? [{ x: s.x + 1.6, y: s.y - 1.6, color: '#ffd98a', label: own.shop!.name }] : []
    },
  }
  return own
}

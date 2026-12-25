import type { Area, Site } from '../area.ts'
import type { Bounty, Fetch, Hunt } from '../bounties/written.ts'
import { cornerOf, type Spot, whereLies } from '../bounties/where.ts'
import { LOOT, ROSTER, sizeOf } from '../mobs.ts'
import type { Sim } from '../sim.ts'
import { kill, remove } from '../sim/blow.ts'
import { spawn } from '../sim/people.ts'
import { lookAt, say } from '../sim/places.ts'
import type { Actor } from '../sim/types.ts'
import type { System } from './system.ts'

/** What a bounty pays, down to the very card. */
export interface Prize { coins: number; card?: string | null; set?: string | null; foil: boolean; pack?: string | null; packName?: string | null; /** For cards sought: so many hundredths of what they are worth are paid on top. */ share?: number }
/** A bounty the player has taken, as the game's server tells of it. Ready is all but paid; fits are the copies that would do for a collection, those least missed first. */
export interface Held { id: number; key: string; town: number; townName: string; land: number; ready: boolean; bounty: Bounty; prize: Prize; fits?: number[] | null }

/** A thing that is lost, as it lies in an area. */
export interface Lying { held: Held; area: Area; site: Site; spot: Spot }
/** Where to look for one, from where the player is: how many tiles off and which way, in the overworld; or that it is here, or nearby. */
export interface Lead { far: number; way: number; here: boolean }

export interface Bounties extends System {
  /** What the player holds, whenever that changes. In a game without cards it is never called, and there are no bounties. */
  hold(sim: Sim, held: readonly Held[]): void
  readonly held: readonly Held[]
  /** The lost things that lie in the area the player is in. */
  readonly lying: readonly Lying[]
  spotOf(id: number): Spot | undefined
  leadTo(sim: Sim, id: number): Lead | null
}

/** How wide the circle is on the map about something lost in the open. */
export const CIRCLE = 8
export const huntedAs = (id: number) => `bounty/${id}`
/** The held bounty an actor belongs to, if any. */
export const bountyOf = (a: Actor): number | null => (a.post?.startsWith('bounty/') ? Number(a.post.slice(7)) : null)

/** How long after one got away it turns up again, and how near the player it may do so. */
const AGAIN = 20, UNSEEN = 13
/** Within how many tiles there is no more telling which way. */
export const CLOSE = 7

export function bounties(): Bounties {
  let held: readonly Held[] = [], known = false, version = -1, lying: Lying[] = [], look = 0
  const spots = new Map<number, Spot>(), due = new Map<number, number>(), asked = new Set<number>()
  const find = (id: number | null) => held.find(h => h.id === id)
  /** Whether it goes about on its own legs. */
  const walks = (h: Held) => h.bounty.kind === 'hunt' || (h.bounty.kind === 'fetch' && h.bounty.where === 'courier')

  function took(sim: Sim, h: Held, from: Site | Actor) {
    if (asked.has(h.id)) return
    asked.add(h.id)
    say(sim, from, (h.bounty as Fetch).found)
    sim.happenAt('fetched', from)
    sim.wants.push({ kind: 'ask', ask: 'bounty-found', with: { id: h.id, failed: () => asked.delete(h.id) } })
  }

  /** Puts down whatever lies in the area the player is in, and gives the notice board its use. */
  function lay(sim: Sim) {
    for (const l of lying) { const i = l.area.sites.indexOf(l.site); if (i >= 0) l.area.sites.splice(i, 1) }
    lying = []
    const { area } = sim
    for (const h of held) {
      const spot = spots.get(h.id), b = h.bounty
      if (h.ready || b.kind !== 'fetch' || walks(h) || !spot || spot.inside !== sim.where) continue
      const { x, y } = spot.inside ? cornerOf(area, h.key) : spot
      const site: Site = { id: 9000 + h.id, kind: 'thing', name: b.name, region: area.region[Math.floor(y) * area.w + Math.floor(x)], x, y, ex: x, ey: y + 0.6, v: 0, tall: 1.25, prompt: `Pick up ${b.name.replace(/^The /, 'the ')}`, act: (s, at) => took(s, h, at) }
      area.sites.push(site)
      lying.push({ held: h, area, site, spot })
    }
    if (area.kind !== 'town') return
    const board = area.sites.find(s => s.kind === 'thing' && s.name === 'Notice Board'), town = sim.town
    if (!board || !town) return
    board.prompt = 'Read the notice board'
    // Without the game's server there is only what has always hung there.
    board.act = (s, at) => { if (known) s.wants.push({ kind: 'open', screen: 'bounties', with: { town: town.id, name: town.name, land: town.region } }); else lookAt(s, at) }
  }

  function send(sim: Sim, h: Held) {
    const { x, y } = spots.get(h.id)!, b = h.bounty
    if (b.kind === 'hunt') {
      const k = ROSTER.find(r => r.name === b.creature)
      if (!k) return
      // Those with a mark that is worn or a color of their own are another look; the giant and the tiny are only drawn so.
      const size = sizeOf(k.life[1]), look = b.mark === 'giant' || b.mark === 'tiny' ? k.look : `${k.look}+${b.mark}`
      const a = spawn(sim, 'roam', x, y, b.strength, undefined, {
        look, name: b.name, strength: b.strength, life: k.life[1], size: b.mark === 'giant' ? size * 1.45 : b.mark === 'tiny' ? size * 0.55 : size, pace: (k.pace[0] + k.pace[1]) / 2,
        poise: k.poise, jumps: !!k.jumps, set: k.set, deck: huntedAs(h.id), girth: k.girth, still: !!k.still,
      })
      a.post = huntedAs(h.id)
    } else spawn(sim, 'flee', x, y, 2, undefined, { name: 'Courier in a Hurry', loot: 3, pace: LOOT[3].pace }).post = huntedAs(h.id)
  }

  return {
    name: 'bounties',
    get held() { return held },
    get lying() { return lying },
    spotOf: id => spots.get(id),

    hold(sim, now) {
      held = now
      known = true
      for (const id of [...spots.keys()]) if (!find(id)) { spots.delete(id); asked.delete(id); due.delete(id) }
      for (const h of held) if (h.bounty.kind !== 'collect' && !spots.has(h.id)) spots.set(h.id, whereLies(sim, { key: h.key, town: h.town, kind: h.bounty.kind, where: (h.bounty as Fetch).where }))
      for (const a of [...sim.mobs]) { const id = bountyOf(a); if (id !== null && a !== sim.encounter?.foe && (find(id)?.ready ?? true)) remove(sim, a) }
      lay(sim)
      version = sim.version
    },

    step(sim) {
      if (!known) { if (version !== sim.version) { version = sim.version; lay(sim) } return }
      if (version !== sim.version) { version = sim.version; lay(sim) }
      if (!held.length || sim.banished || sim.time < look) return
      look = sim.time + 0.5
      const { player: p } = sim, out = sim.area === sim.world
      for (const h of held) {
        const s = spots.get(h.id)
        if (!s || h.ready || asked.has(h.id) || !walks(h) || sim.mobs.some(a => a.post === huntedAs(h.id)) || sim.time < (due.get(h.id) ?? 0)) continue
        if (!out || Math.hypot(s.x - p.x, s.y - p.y) > UNSEEN) send(sim, h)
      }
    },

    happened(sim, h) { if (h.kind === 'escape') { const id = bountyOf(h.actor); if (id !== null) due.set(id, sim.time + AGAIN) } },

    met(sim, foe, how) {
      const h = find(bountyOf(foe))
      if (!h || how !== 'loot') return
      // It hands over what it had, and there is nothing else to be got from it.
      kill(sim, foe)
      took(sim, h, foe)
      return true
    },

    parted(sim, foe, _how, won) {
      const h = find(bountyOf(foe))
      if (h && won) { say(sim, foe, (h.bounty as Hunt).beaten); asked.add(h.id) }
    },

    leadTo(sim, id) {
      const s = spots.get(id), h = find(id)
      if (!s || !h || h.ready) return null
      const { player: p } = sim, l = lying.find(o => o.held.id === id && o.area === sim.area)
      // Inside there isn't far to look. In the open it is told which way until one stands in the circle on the map.
      if (l) { const far = Math.hypot(l.site.x - p.x, l.site.y - p.y); return { far, way: Math.atan2(l.site.y - p.y, l.site.x - p.x), here: sim.area !== sim.world || far < CIRCLE } }
      // From within a town or a house the way is told from where that is.
      const from = sim.trail[0]?.by ?? p, a = sim.mobs.find(m => m.post === huntedAs(id)) ?? s, far = Math.hypot(a.x - from.x, a.y - from.y)
      return { far, way: Math.atan2(a.y - from.y, a.x - from.x), here: false }
    },

    marks() {
      return held.flatMap(h => {
        const s = spots.get(h.id)
        return s && !h.ready ? [{ x: s.x, y: s.y, ring: s.inside ? 4 : CIRCLE, color: h.bounty.kind === 'hunt' ? '#ff6a4a' : '#ffe066', label: h.bounty.name }] : []
      })
    },
  }
}

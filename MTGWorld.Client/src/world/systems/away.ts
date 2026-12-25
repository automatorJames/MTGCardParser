import { hasLearned, ROSETTE } from '../learned.ts'
import { ROSTER, SET_NAMES, sizeOf } from '../mobs.ts'
import { spawn } from '../sim/people.ts'
import { remove } from '../sim/blow.ts'
import type { Actor, Look } from '../sim/types.ts'
import { type Away, type Hears, NOTHING, spotNear } from '../wild/told.ts'

/** Whoever isn't as its deck would have it, an ambusher or a warden, is known by its own face. */
interface Face { look: Look; name: string }
interface Whereabouts { x: number; y: number; face?: Face }
export interface Gone extends Hears { at: Map<number, Whereabouts>; who: Map<number, Actor> }

/** How far off it makes for with the card, and how wide a stretch is marked on the map for it. */
const NEAR = 34, OFF = 62, WIDE = 9

/** Whoever has won a card off the player roams on with it, somewhere in the same part of the world, marked on the map. Beaten, it gives it back. */
export function gone(): Gone {
  let last: (Face & { deck: string }) | null = null, wait = 0
  const make = (sim: Parameters<typeof spawn>[0], x: Away, at: Whereabouts): Actor => {
    const k = ROSTER.find(r => r.name === x.creature)
    // Nobody remembers the face of this one, so it wears a cloak.
    if (!k) at.face ??= { look: 'drifter', name: x.foe.replace(/^the /, '') }
    const life = k ? Math.round((k.life[0] + k.life[1]) / 2) : 20
    return Object.assign(spawn(sim, 'roam', at.x, at.y, x.strength, undefined, {
      strength: x.strength, life, size: sizeOf(life), deck: x.creature, set: at.face ? null : k!.set, look: at.face?.look ?? ((x.shiny ? `shiny/${k!.look}` : hasLearned(SET_NAMES.indexOf(k!.set), sim.released) ? k!.look + ROSETTE : k!.look) as Look), name: at.face?.name ?? `${x.shiny ? 'Shiny ' : ''}${k!.name}`,
      ...(k && !at.face && { pace: (k.pace[0] + k.pace[1]) / 2, poise: k.poise, jumps: !!k.jumps, girth: k.girth, still: !!k.still }),
    }), { post: `away/${x.id}` })
  }
  const me: Gone = {
    name: 'away', told: NOTHING, at: new Map(), who: new Map(),
    step(sim, dt) {
      if (sim.area !== sim.world || sim.banished || (wait -= dt) > 0) return
      wait = 0.5
      for (const [id, a] of me.who) if (!me.told.away.some(x => x.id === id)) { if (sim.mobs.includes(a) && a.mood !== 'bolt') remove(sim, a); me.who.delete(id); me.at.delete(id) }
      for (const x of me.told.away) {
        const was = me.who.get(x.id)
        if ((was && sim.mobs.includes(was)) || sim.beaten.has(`away/${x.id}`)) continue
        let at = me.at.get(x.id)
        // Nobody stands over the player as they come back, nor turns up before their eyes.
        if (!at || Math.hypot(at.x - sim.player.x, at.y - sim.player.y) < 12) {
          // They keep out of each other's way.
          let spot = spotNear(sim, sim.player, NEAR, OFF)
          for (let i = 0; i < 6 && spot && [...me.at].some(([id, o]) => id !== x.id && Math.hypot(o.x - spot!.x, o.y - spot!.y) < 30); i++) spot = spotNear(sim, sim.player, NEAR, OFF + i * 8)
          if (!spot) continue
          const face = at?.face ?? (last?.deck === x.creature && !last.look.startsWith('shiny/') && !last.look.endsWith(ROSETTE) && !ROSTER.some(k => k.look === last!.look) ? { look: last.look, name: last.name } : undefined)
          me.at.set(x.id, (at = { ...spot, ...(face && { face }) }))
        }
        me.who.set(x.id, make(sim, x, at))
      }
    },
    /** It makes off with the card, and isn't seen again round here: only its face is remembered. */
    parted(_, foe, __, won) {
      if (!foe.traits?.deck) return
      const id = foe.post?.startsWith('away/') ? Number(foe.post.slice(5)) : null
      last = id === null ? { look: foe.look, name: foe.name, deck: foe.traits.deck } : null
      // One that was beaten may yet win it all back, for double or nothing.
      if (won) return
      const at = id === null ? undefined : me.at.get(id)
      if (at) { at.x = foe.x; at.y = foe.y }
    },
    marks: sim => (sim.area !== sim.world ? [] : me.told.away.flatMap(x => {
      const at = me.at.get(x.id), more = x.cards.length - 1
      return at && !sim.beaten.has(`away/${x.id}`) ? [{ x: at.x, y: at.y, ring: WIDE, color: '#ffa9c4', label: `Has your ${x.cards[0].name}${more > 0 ? ` and ${more} more` : ''}` }] : []
    })),
    save: () => [...me.at].map(([id, at]) => [id, at]),
    load(_, saved) { me.at = new Map(saved as [number, Whereabouts][]) },
  }
  return me
}

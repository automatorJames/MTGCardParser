import { type Edition, type Facts, type News, printed } from '../mulligan/edition.ts'
import type { Sim } from '../sim.ts'
import type { System } from './system.ts'
import { wishingOf } from './wish.ts'

/** How somebody is called whom nobody has asked. */
export const NOBODY = 'A. Stranger'

export interface Paper extends System {
  /** The name the paper goes by for the player: the one they gave it, or else the one their game goes by, or else a stranger's. */
  readonly called: string
  /** The name their game goes by, for the page to say. */
  known: string | null
  latest: Edition | null
  call(name: string): void
  /** The issue on the stands: the last one, or if a day has gone by or something has happened since, another. */
  read(sim: Sim, news: readonly News[]): Edition
}
export const paperOn = (sim: Sim): Paper => sim.system<Paper>('paper')

/** What a place is called in the middle of a sentence. */
export function whereabouts(sim: Sim, place: string): string | null {
  const [kind, id] = place.split('/'), site = sim.world.sites.find(s => kind === 'hold' ? s.kind === 'keep' && s.region === Number(id) : (id === 'hive' ? s.kind === id : s.id === Number(id)) && (kind === 'chest' ? s.kind === 'town' : kind === 'den' ? s.kind === 'dungeon' : s.kind === kind || s.kind === id))
  if (!site) return null
  return kind === 'chest' ? `a house in ${site.name}` : site.name.replace(/^The /, 'the ')
}

/** The Daily Mulligan, as far as it is about more than the server knows: how often the player fell in, where they have been, and what was in the last issue. */
export function paper(): Paper {
  let issue = 0, falls = 0, fresh: number[] = [], given: string | null = null
  const been = new Set<number>()
  const me: Paper = {
    name: 'paper', known: null, latest: null,
    get called() { return given ?? me.known ?? NOBODY },
    call(name) { given = name.trim() || null },
    happened(sim, h) { if (h.kind === 'fall' && h.actor === sim.player) falls++ },
    entered(sim, area) { const id = sim.town?.id; if (area.kind === 'town' && id !== undefined && !been.has(id)) { been.add(id); if (been.size > 1) fresh.push(id) } },
    read(sim, news) {
      const last = me.latest, town = sim.town, newest = news[0]?.at ?? null
      // A misprint in the name isn't worth another issue, but it is put right in the next.
      if (last && last.day === sim.day && !fresh.length && (!newest || newest <= (last.upto ?? ''))) return last
      const facts: Facts = {
        player: me.called, town: town?.name ?? 'the Fields', land: town?.region ?? sim.color, color: sim.color, news, since: last?.upto ?? null, falls, wish: wishingOf(sim).card, newTown: fresh.includes(town?.id ?? -1),
        where: place => whereabouts(sim, place), told: last?.told ?? [],
      }
      me.latest = printed(facts, issue++, sim.day)
      falls = 0
      fresh = []
      return me.latest
    },
    save: () => (issue || falls || been.size || given ? { issue, falls, fresh, been: [...been], called: given ?? NOBODY, latest: me.latest } : undefined),
    load(_, saved) { const s = saved as { issue: number; falls: number; fresh: number[]; been: number[]; called: string; latest: Edition | null }; ({ issue, falls, fresh } = s); s.been.forEach(id => been.add(id)); given = s.called === NOBODY ? null : s.called; me.latest = s.latest },
  }
  return me
}

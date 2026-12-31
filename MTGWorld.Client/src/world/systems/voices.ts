import { guardianOf } from '../guardians/index.ts'
import type { News } from '../mulligan/edition.ts'
import { SET_NAMES } from '../mobs.ts'
import { hash2 } from '../rng.ts'
import type { Sim } from '../sim.ts'
import type { Actor } from '../sim/types.ts'
import { type Deed, deedsOf, theFoe } from '../talk/deeds.ts'
import { endOf, type Fact, factsFor, placeBy, type Word } from '../talk/facts.ts'
import type { Line } from '../talk/lines.ts'
import { type Soul, soulsIn, type Spot } from '../talk/who.ts'
import { fill } from '../factions/words.ts'
import { linksOf, type Threat } from './links.ts'
import { type Late, marketOf } from './market.ts'
import type { Night } from './night.ts'
import type { System } from './system.ts'
import { whereabouts } from './paper.ts'

// What the townsfolk say. What there is to say is worked out as one of them is spoken to (talk/facts.ts); here is what the
// player has done that people hear of, who has said what already, and the choice of what comes next.

export interface Voices extends System {
  readonly deeds: readonly Deed[]
  /** What the player lays their cards out on, for the page to say. */
  mat: string | null
  /** What one of them says next: the most pressing of what they haven't said, and what others in the town haven't, in words of their own. */
  speak(sim: Sim, soul: Soul): string
  /** All they could say, the most pressing first, in the order they would come to it. */
  sayable(sim: Sim, soul: Soul): Fact[]
  /** What the server has to tell, the latest first. It knows which card went with a duel, and what was sold where. */
  heard(sim: Sim, news: readonly News[]): void
}
export const voicesOf = (sim: Sim): Voices => sim.system<Voices>('voices')

/** What whoever keeps a place in the town has to say to somebody across the counter. */
export const overCounter = (sim: Sim, spot: Spot): string => { const soul = sim.town && soulsIn(sim.world, sim.town.id, spot)[0]; return soul ? voicesOf(sim).speak(sim, soul) : '' }

/** For how many days a deed is spoken of; how many there are at most; and how many people are remembered as having said something. */
const DAYS = 12, MOST = 60, PEOPLE = 90
/** What is left of the wish to tell a thing for everyone in the town who has told it, and for everyone who has told another of its sort. */
const STALE = 0.45, ALIKE = 0.84

interface Saved { deeds: Deed[]; run: { won: boolean; n: number }; said: [string, [string, number][]][]; word: [string, Word][]; fallen: string[]; released: number; upto: string | null; market: { night: number; town: string } | null; at: [string, number][] }

export function voices(): Voices {
  let deeds: Deed[] = [], run = { won: true, n: 0 }, released = -1, upto: string | null = null, threat: Threat | null = null, next: Late | null = null, market: Saved['market'] = null, wait = 0, fresh = true, carried = false
  /** What each has said, and in which of its wordings; how far word has got between those who know each other; which guardians were known to have fallen; and when it was that something undated came up. */
  /** The last things said, whoever said them, as the lines they are: another way of saying it is better, and another thing. */
  const worn: string[] = []
  const said = new Map<string, Map<string, number>>(), word = new Map<string, Word>(), fallen = new Set<string>(), came = new Map<string, number>()

  const done = (sim: Sim, kind: Deed['kind'], b: Record<string, string | number | undefined>, more: { day?: number | null; town?: number; id?: string } = {}) => {
    const { day = sim.day, town, id = `${kind}/${sim.day}/${deeds.length}/${Math.floor(sim.time)}` } = more
    const deed: Deed = { id, kind, day, b: Object.fromEntries(Object.entries(b).filter(([, v]) => v !== undefined)) as Deed['b'], ...(town !== undefined && { town }) }
    if (day === null) came.set(id, sim.day)
    deeds.push(deed)
    return deed
  }
  const forget = (sim: Sim) => {
    deeds = deeds.filter(d => sim.day - (d.day ?? came.get(d.id) ?? sim.day) <= (d.day === null ? 4 : DAYS)).slice(-MOST)
    for (const id of came.keys()) if (!deeds.some(d => d.id === id)) came.delete(id)
  }
  const spot = (sim: Sim, who: Actor) => placeBy(sim, sim.trail.length ? { x: sim.trail[0].by.ex, y: sim.trail[0].by.ey } : who)
  /** Which ways of saying it this one could use: nobody else's trade's, and none with a blank that can't be filled. */
  const ways = (f: Fact, me: Soul): number[] => f.lines.flatMap((l: Line, i) => {
    if (typeof l !== 'string' && !l.by.split(',').includes(me.trade)) return []
    return [...(typeof l === 'string' ? l : l.say).matchAll(/\{(\w+)\}/g)].some(([, k]) => f.b[k] === undefined || f.b[k] === '') ? [] : [i]
  })
  const others = (soul: Soul) => [...said].filter(([id]) => id !== soul.id && id.startsWith(`${soul.town.id}/`)).map(([, m]) => m)
  const sort = (key: string) => key.split('/')[0]
  const raw = (f: Fact, i: number): string => { const l = f.lines[i]; return typeof l === 'string' ? l : l.say }
  /** How long ago a line was last heard, counted in lines. */
  const since = (f: Fact, i: number) => { const at = worn.lastIndexOf(raw(f, i)); return at < 0 ? Infinity : worn.length - at }
  const luckOf = (key: string, soul: Soul, salt = 0) => hash2([...key].reduce((n, c) => (n * 31 + c.charCodeAt(0)) % 9973, 7), soul.town.id * 64 + soul.nth, soul.spot.length + salt)

  const me: Voices = {
    name: 'voices', mat: null,
    get deeds() { return deeds },
    sayable(sim, soul) {
      const town = others(soul), times = new Map<string, number>(), alike = new Map<string, number>()
      for (const m of town) for (const k of m.keys()) { times.set(k, (times.get(k) ?? 0) + 1); alike.set(sort(k), (alike.get(sort(k)) ?? 0) + 1) }
      // One good piece of advice from each is enough, and not the same again in the next town.
      const wise = [...said.get(soul.id)?.keys() ?? []].some(k => k.startsWith('tip')), tipped = (f: Fact) => (!f.key.startsWith('tip') ? 1 : (wise ? 0.4 : 1) * ([...said.values()].some(m => m.has(f.key)) ? 0.5 : 1))
      const wish = (f: Fact) => {
        const can = ways(f, soul), trade = can.some(i => typeof f.lines[i] !== 'string') ? 1.12 : 1, heard = Math.max(...can.map(i => since(f, i)))
        return f.weight * trade * (f.weight >= 90 ? 1 : 0.82 + 0.36 * luckOf(f.key, soul)) * (f.weight < 90 && heard < 14 ? 0.6 : f.weight < 90 && heard < 40 ? 0.85 : 1) * (f.weight >= 90 ? 0.7 : STALE) ** (times.get(f.key) ?? 0) * tipped(f) * (can.every(i => town.some(m => m.get(f.key) === i)) ? 0.3 : 1) * (f.weight >= 90 ? 1 : ALIKE ** Math.min(6, alike.get(sort(f.key)) ?? 0))
      }
      const know = { deeds, run, mat: me.mat, spoke: (id: string) => said.has(id), market, word }
      return factsFor(sim, soul, know).filter(f => f.weight > 0 && ways(f, soul).length).map(f => ({ f, w: wish(f) })).sort((a, b) => b.w - a.w).map(({ f }) => f)
    },
    speak(sim, soul) {
      const all = me.sayable(sim, soul), mine = said.get(soul.id) ?? new Map<string, number>()
      let f = all.find(o => !mine.has(o.key))
      // All of it has been said: they begin again, but not with what they have only just said.
      if (!f) { const last = [...mine.keys()].at(-1); mine.clear(); f = all.find(o => o.key !== last) ?? all[0] }
      if (!f) return `${soul.town.name} it is, and has been all day.`
      const used = others(soul).flatMap(m => (m.has(f.key) ? [m.get(f.key)!] : [])), can = ways(f, soul), left = can.filter(i => !used.includes(i)), all_ = left.length ? left : can
      // Of what is left to them the ways not heard for longest, and of those one of their own trade.
      const long = Math.min(60, Math.max(...all_.map(i => since(f, i)))), of = all_.filter(i => since(f, i) >= long), own = of.filter(i => typeof f.lines[i] !== 'string')
      const from = own.length && luckOf(f.key, soul, sim.day) < 0.8 ? own : of, i = from[Math.floor(luckOf(f.key, soul, sim.day + 7) * from.length)]
      worn.push(raw(f, i))
      if (worn.length > 200) worn.shift()
      mine.set(f.key, i)
      said.delete(soul.id)
      said.set(soul.id, mine)
      if (said.size > PEOPLE) said.delete(said.keys().next().value!)
      f.then?.()
      const text = fill(raw(f, i), f.b as Record<string, string | number>).replace(/\b([Aa]) (?=[AEIO][a-z])/g, '$1n ')
      // The machines have only the one voice.
      return soul.look === 'attendant' ? text.toUpperCase() : text
    },
    heard(sim, news) {
      const late = news.filter(n => !upto || n.at > upto), first = fresh
      fresh = false
      if (news.length) upto = news.reduce((m, n) => (n.at > m ? n.at : m), upto ?? '')
      const towns = (id: number) => sim.world.sites.find(s => s.kind === 'town' && s.id === id) ?? null
      for (const d of deedsOf(late, first ? null : sim.day, place => whereabouts(sim, place), towns).slice(0, first ? 8 : undefined).reverse()) {
        // The world has seen most of it already, but not which card it cost.
        const same = deeds.findLast(o => o.kind === d.kind && (d.kind === 'won' || d.kind === 'lost' ? o.b.foe === d.b.foe && !o.b.card : d.kind === 'set' ? o.b.set === d.b.set : d.kind === 'robbed' && o.b.robber === d.b.robber))
        if (same) Object.assign(same.b, d.b)
        else done(sim, d.kind, d.b, d)
      }
      forget(sim)
    },
    parted(sim, foe, how, won) {
      const post = foe.post ?? '', t = foe.traits
      if (how === 'loot') { done(sim, 'courier', { near: spot(sim, foe) }); return }
      if (!t?.deck && !post) return
      run = run.won === won ? { won, n: run.n + 1 } : { won, n: 1 }
      const b = { foe: theFoe(foe.name), near: spot(sim, foe) }, attacked = post.startsWith('attacker/') ? Number(post.split('/')[1]) : null, end = won ? endOf(sim, post) : null
      if (post.startsWith('guardian/')) { if (!won) done(sim, 'lost', { ...b, foe: foe.name }) }
      else if (end) done(sim, end.kind, { place: end.place, boss: end.boss })
      else if (won && attacked !== null) done(sim, 'saved', { ...b, town: sim.world.sites.find(s => s.kind === 'town' && s.id === attacked)?.name }, { town: attacked })
      else done(sim, won ? 'won' : 'lost', b)
    },
    happened(sim, h) {
      const mine = h.actor === sim.player
      if (h.kind === 'beaten' && h.actor) done(sim, 'robber', { robber: h.actor.name })
      else if (h.kind === 'gotaway' && h.actor) { if (sim.system<Night>('night').robbers.find(r => r.a === h.actor)?.loot) done(sim, 'robbed', { robber: h.actor.name }) }
      else if (h.kind === 'faint') carried = true
      else if (h.kind === 'fall' && mine && !sim.trail.length) { const near = placeBy(sim, sim.player); if (near) done(sim, 'fell', { near }) }
      else if (h.kind === 'chorus') { const s = sim.world.sites.filter(o => o.kind === 'shrine').sort((a, b) => Math.hypot(a.x - h.x, a.y - h.y) - Math.hypot(b.x - h.x, b.y - h.y))[0]; if (s) done(sim, 'sung', { place: s.name.replace(/^The /, 'the ') }) }
      else if (h.kind === 'sneeze' && sim.trail.length) done(sim, 'sneezed', { place: sim.trail[0].by.name.replace(/^The /, 'the ') })
    },
    step(sim, dt) {
      if ((wait -= dt) > 0) return
      wait = 0.5
      const links = linksOf(sim), late = marketOf(sim).next
      for (const post of sim.beaten) {
        const g = post.startsWith('guardian/') && !fallen.has(post) && guardianOf(post.slice(9))
        if (!g) continue
        fallen.add(post)
        const at = sim.world.sites.find(s => (g.home === 'pass' ? s.pass && sim.mobs.find(a => a.post === post) && Math.hypot(sim.mobs.find(a => a.post === post)!.x - s.x, sim.mobs.find(a => a.post === post)!.y - s.y) < 16 : s.kind === 'keep' && (g.colors.length ? s.region === g.colors[0] : s.region === 8)))
        done(sim, g.home === 'lodging' ? 'lodger' : 'guardian', { guardian: g.name, place: at?.name.replace(/^The /, 'the ') }, { day: released < 0 ? null : sim.day, id: post })
      }
      if (released < 0) released = sim.released
      if (sim.released > released) { released = sim.released; const by = deeds.findLast(d => d.kind === 'guardian' && d.day === sim.day); done(sim, 'set', { set: SET_NAMES[released], guardian: by?.b.guardian }) }
      // The calendar was put back (debug mode): nobody has heard of a set coming out.
      else if (sim.released < released) { released = sim.released; deeds = deeds.filter(d => d.kind !== 'set') }
      // Somebody who stood at a gate for as long as they were given, and nobody came.
      if (threat && links.threat?.key !== threat.key && !sim.beaten.has(threat.key) && sim.day >= threat.due) done(sim, 'failed', { foe: theFoe(threat.name), town: sim.world.sites.find(s => s.kind === 'town' && s.id === threat!.town)?.name }, { town: threat.town })
      threat = links.threat
      if (next && next !== late && sim.day > next.night && late?.night !== next.night) market = { night: next.night, town: next.town }
      next = late
      if (carried && sim.system<Night>('night').faint === null) { carried = false; const inn = sim.town ?? sim.world.sites.find(s => s.kind === 'town' && s.id === sim.system<Night>('night').inn); if (inn) done(sim, 'carried', { town: inn.name }, { town: inn.id }) }
    },
    dawn(sim) { forget(sim) },
    save: () => ({ deeds, run, said: [...said].map(([id, m]) => [id, [...m].slice(-40)]), word: [...word], fallen: [...fallen], released, upto, market, at: [...came] } satisfies Saved),
    load(_, saved) {
      // A game kept before some of this was remembered begins that part anew.
      const s = saved as Partial<Saved>
      ;({ deeds = [], run = { won: true, n: 0 }, released = -1, upto = null, market = null } = s)
      for (const [id, m] of s.said ?? []) said.set(id, new Map(m))
      for (const [id, w] of s.word ?? []) word.set(id, w)
      for (const post of s.fallen ?? []) fallen.add(post)
      for (const [id, day] of s.at ?? []) came.set(id, day)
    },
  }
  return me
}

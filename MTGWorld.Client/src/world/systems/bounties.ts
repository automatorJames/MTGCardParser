import type { Area, Site } from '../area.ts'
import { asking, type Draft, draftsFor, type Event, heardOf, type Memory, offerOf, type Paid, thanksFor, thingOf } from '../bounties/causes.ts'
import type { Bounty, Fetch, Hunt } from '../bounties/written.ts'
import { cornerOf, type Spot, whereLies } from '../bounties/where.ts'
import { swear } from '../factions/folk.ts'
import { heldBy } from '../guardians/index.ts'
import { LOOT, ROSTER, SET_NAMES, sizeOf } from '../mobs.ts'
import { ROBBERS_CAST } from '../robbers/cast.ts'
import type { Sim } from '../sim.ts'
import { kill, remove } from '../sim/blow.ts'
import { spawn } from '../sim/people.ts'
import { lookAt, say } from '../sim/places.ts'
import { type Actor, isActor } from '../sim/types.ts'
import { type Matter, MATTERS } from '../talk/matters.ts'
import { type Soul, soulOf } from '../talk/who.ts'
import type { System } from './system.ts'

/** What a bounty pays, down to the very card. */
export interface Prize { coins: number; card?: string | null; set?: string | null; foil: boolean; pack?: string | null; packName?: string | null; /** For cards sought: so many hundredths of what they are worth are paid on top. */ share?: number }
/** A bounty the player has taken, as the game's server tells of it. Ready is all but paid; fits are the copies that would do for a collection, those least missed first. */
export interface Held { id: number; key: string; town: number; townName: string; land: number; ready: boolean; bounty: Bounty; prize: Prize; fits?: number[] | null }

/** A thing that is lost, as it lies in an area. */
export interface Lying { held: Held; area: Area; site: Site; spot: Spot }
/** Where to look for one, from where the player is: how many tiles off and which way, in the overworld; or that it is here, or nearby. */
export interface Lead { far: number; way: number; here: boolean }

/** What hangs in a town, as the server has it. */
export interface Offered { key: string; bounty: Bounty }
/** The one person of the town who would speak of theirs, if they are spoken to: who it is, by their id, and what about. */
export interface Asker { soul: string; offer: Offered }
/** What the screen of a town's board is told; with only, it is one notice that somebody holds out, and what they say to it. */
export interface Hanging { town: number; name: string; land: number; only?: string; who?: string; says?: string }

export interface Bounties extends System {
  /** What people may speak of, and what a town could hang up because of it, the best first. */
  readonly memory: Memory
  draft(sim: Sim, town: Site): Draft[]
  /** What does hang in the town the player is in. */
  hang(sim: Sim, town: number, offers: readonly Offered[]): void
  readonly asker: Asker | null
  /** One was paid. */
  settled(sim: Sim, held: Held): void
  /** Against each creature how many duels were won, lost and drawn: only by this can one lost be told from a draw. */
  fared(sim: Sim, now: Record<string, readonly [number, number, number]>): void
  matter(sim: Sim, soul: Soul): Matter | null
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

/** How many things are remembered; for how many seconds of the world a duel that ended and the server's word on it are the same one; and how long somebody speaks before they hold out their notice. */
const KEPT = 40, SAME = 30, SPEAKS = 1.1
/** And how many notices back somebody would say: I've read that before. */
const LATELY = 18

// What somebody has to say of a bounty of theirs goes before all else they would say (talk/matters.ts).
MATTERS.push((sim, soul) => sim.systems.some(s => s.name === 'bounties') ? sim.system<Bounties>('bounties').matter(sim, soul) : null)

export function bounties(): Bounties {
  let events: Event[] = [], paid: Paid[] = [], words: string[] = [], latest: number | null = null, asker: Asker | null = null, read = '', holding: { left: number; with_: Hanging } | null = null
  let record: Record<string, readonly [number, number, number]> | null = null, lost: { who: string; x: number; y: number; time: number } | null = null
  const grew = new Map<string, number>(), spoken = new Set<string>(), made = new Map<string, string>()
  const note = (sim: Sim, what: Event['what'], who: string, at: { x: number; y: number }) => {
    if (events.some(e => e.what === what && e.who === who && e.day === sim.day)) return
    events = [...events, { what, who, day: sim.day, x: Math.round(at.x), y: Math.round(at.y) }].slice(-KEPT)
  }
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
    board.act = (s, at) => { if (known) s.wants.push({ kind: 'open', screen: 'bounties', with: { town: town.id, name: town.name, land: town.region } satisfies Hanging }); else lookAt(s, at) }
  }

  function send(sim: Sim, h: Held) {
    const { x, y } = spots.get(h.id)!, b = h.bounty
    if (b.kind === 'hunt') {
      const k = ROSTER.find(r => r.name === b.creature)
      if (!k) return
      // Those with a mark that is worn or a color of their own are another look; the giant and the tiny are only drawn so.
      const size = sizeOf(k.life[1]), look = b.mark === 'giant' || b.mark === 'tiny' || b.mark === 'plain' ? k.look : `${k.look}+${b.mark}`
      const a = spawn(sim, 'roam', x, y, b.strength, undefined, {
        look, name: b.name, strength: b.strength, life: k.life[1], size: b.mark === 'giant' ? size * 1.45 : b.mark === 'tiny' ? size * 0.55 : size, pace: (k.pace[0] + k.pace[1]) / 2,
        poise: k.poise, jumps: !!k.jumps, set: k.set, deck: huntedAs(h.id), girth: k.girth, still: !!k.still,
      })
      a.post = huntedAs(h.id)
      // One that is there for its side counts for it, as the others do.
      const [what, , side] = b.cause?.split('/') ?? []
      if (what === 'muster' || what === 'taken') swear(a, Number(side))
    } else spawn(sim, 'flee', x, y, 2, undefined, { name: 'Courier in a Hurry', loot: 3, pace: LOOT[3].pace }).post = huntedAs(h.id)
  }

  return {
    name: 'bounties',
    get held() { return held },
    get lying() { return lying },
    spotOf: id => spots.get(id),
    get memory() { return { events, paid, read: words } },
    get asker() { return asker },
    draft(sim, town) {
      const all = draftsFor(sim, { events, paid, read: words }, town)
      for (const d of all) made.set(d.id, d.words)
      return all
    },

    hang(sim, town, offers) {
      asker = null
      const now = offers.flatMap(o => made.get(o.key.slice(0, -9)) ?? [])
      words = [...words.filter(w => !now.includes(w)), ...now].slice(-LATELY)
      if (sim.town?.id !== town || held.length >= 3) return
      // Out in the street if there is one of theirs there, and not always the hunt.
      const may = new Set(asking(sim, town).map(s => s.id)), first = (town + sim.day) % 3, turned = [...offers.slice(first), ...offers.slice(0, first)].filter(o => o.bounty.soul && may.has(o.bounty.soul) && !spoken.has(o.key))
      const one = turned.find(o => o.bounty.soul!.split('/')[1] === 'street') ?? turned[0]
      if (one) asker = { soul: one.bounty.soul!, offer: one }
    },

    settled(sim, { key, bounty: b, town }) {
      if (!b.soul) return
      paid = [...paid.filter(p => p.key !== key), { key, kind: b.kind, name: b.name, creature: b.kind === 'hunt' ? b.creature : undefined, thing: thingOf(b), soul: b.soul, town, day: sim.day, step: b.step ?? 1 }].slice(-12)
    },

    fared(sim, now) {
      if (record) for (const [who, [, n]] of Object.entries(now)) if (n > (record[who]?.[1] ?? 0)) {
        grew.set(who, sim.time)
        if (lost?.who === who && sim.time - lost.time < SAME) { note(sim, 'lost', who, lost); lost = null }
      }
      record = now
    },

    matter(sim, soul) {
      const owes = paid.find(p => p.soul === soul.id && !p.thanked)
      if (owes) return { key: `thanks/${owes.key}`, says: thanksFor(sim, owes), then: () => { owes.thanked = true } }
      if (asker?.soul === soul.id && sim.town) {
        const { offer } = asker, says = offerOf(offer.bounty), town = sim.town
        return { key: `offer/${offer.key}`, says, then: () => { spoken.add(offer.key); asker = null; holding = { left: SPEAKS, with_: { town: town.id, name: town.name, land: town.region, only: offer.key, who: soul.name, says } } } }
      }
      for (const p of paid) { const says = p.heard ? null : heardOf(sim, p, soul); if (says) return { key: `heard/${p.key}`, says, then: () => { p.heard = true } } }
      return null
    },

    prompt(sim) {
      const to = sim.target
      return asker && to && isActor(to) && to.soul === asker.soul ? `Ask ${soulOf(sim.world, asker.soul)!.first} what it\u2019s about` : null
    },

    hold(sim, now) {
      held = now
      known = true
      for (const id of [...spots.keys()]) if (!find(id)) { spots.delete(id); asked.delete(id); due.delete(id) }
      for (const h of held) if (h.bounty.kind !== 'collect' && !spots.has(h.id)) spots.set(h.id, whereLies(sim, { key: h.key, town: h.town, kind: h.bounty.kind, where: (h.bounty as Fetch).where, at: h.bounty.at }))
      for (const h of held) for (const p of paid) if (h.bounty.cause === `next/${p.key.slice(-24)}`) p.led = true
      for (const a of [...sim.mobs]) { const id = bountyOf(a); if (id !== null && a !== sim.encounter?.foe && (find(id)?.ready ?? true)) remove(sim, a) }
      lay(sim)
      version = sim.version
    },

    step(sim, dt) {
      if (latest !== sim.released) { if (latest !== null && sim.released > latest) note(sim, 'set', SET_NAMES[sim.released], sim.player); latest = sim.released }
      if (holding && (holding.left -= dt) <= 0) { if (sim.town?.id === holding.with_.town && !sim.encounter) sim.wants.push({ kind: 'open', screen: 'bounties', with: holding.with_ }); holding = null }
      // What hangs in a town is looked up as one comes in, for whoever would speak of it.
      if (known && sim.area.kind === 'town' && sim.town && read !== `${sim.town.id}/${sim.day}`) { read = `${sim.town.id}/${sim.day}`; asker = null; sim.wants.push({ kind: 'ask', ask: 'bounty-board', with: sim.town.id }) }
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

    entered(sim, area) { if (area === sim.world) { read = ''; asker = null } },

    happened(sim, h) {
      if (h.kind === 'escape') { const id = bountyOf(h.actor); if (id !== null) due.set(id, sim.time + AGAIN) }
      else if (h.kind === 'snatch' || h.kind === 'beaten' || h.kind === 'nabbed' || h.kind === 'gotaway') { const r = ROBBERS_CAST.find(k => k.look === h.actor.look); if (r) note(sim, 'robber', r.key, h) }
      else if (h.kind === 'felled') { const g = heldBy(h.actor.post); if (g) note(sim, 'guardian', g.key, sim.area === sim.world ? h : sim.trail[0]?.by ?? h) }
    },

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
      // Whoever it was has to be one of a kind that is about, and not the player's quarry, whose end is told of otherwise.
      const who = foe.traits?.deck
      if (who && ROSTER.some(k => k.name === who)) {
        const at = sim.area === sim.world ? foe : sim.trail[0]?.by ?? foe
        if (won) note(sim, 'beat', who, at)
        else if (sim.time - (grew.get(who) ?? -99) < SAME) note(sim, 'lost', who, at)
        else lost = { who, x: at.x, y: at.y, time: sim.time }
      }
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

    save: () => (events.length || paid.length || latest ? { events, paid, words, latest } : undefined),
    load(_, saved) { const s = saved as { events: Event[]; paid: Paid[]; words?: string[]; latest: number | null }; events = s.events ?? []; paid = s.paid ?? []; words = s.words ?? []; latest = s.latest ?? null },
  }
}

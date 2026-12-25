import type { Site } from '../area.ts'
import { fill, GOSSIP, HELD, HELPED, HURRY, LEFT, LOST, midway, NUISANCES, SAVED, SIDES, THREAT } from '../factions/words.ts'
import { hasLearned, ROSETTE } from '../learned.ts'
import { rollMob, ROSTER, SET_NAMES } from '../mobs.ts'
import { pick } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { remove } from '../sim/blow.ts'
import { hardnessAt, spawn } from '../sim/people.ts'
import type { System } from './system.ts'
import { inWords, realm } from './territories.ts'
import { tell } from './tidings.ts'

/** How many links count for a life on the road (the server's Balance.MostLinks), and how many days a town can hold out. */
export const MOST_LINKS = 5, HOLDS = 3
/** Days between one town in trouble and the next, at the least, and how likely it is on each day after. */
const REST = 2, ODDS = 0.4

/** Someone at the gate of a town, until a day. key is what it is remembered by, here and on the server. */
export interface Threat { key: string; town: number; due: number; side: number; name: string; deck: string; strength: number; life: number }

/** What the server has of it (MTGWorld.Server/Factions): the towns with a link, and the latest threat, done if it was beaten or gave up. */
export interface Agreed { towns: { town: number; how: string }[]; threat: { key: string; done: boolean } | null }

export interface Links extends System {
  /** The towns the player has a link with, by their ids: since when, and how it came about. */
  towns: Map<number, { since: number; how: string }>
  threat: Threat | null
  /** Those just lost, of which the server may not have heard yet. */
  lost: Set<number>
  /** Makes what is here agree with the server's word. */
  agree(sim: Sim, with_: Agreed): void
}
export const linksOf = (sim: Sim): Links => sim.system<Links>('links')
const townOf = (sim: Sim, id: number): Site | undefined => sim.world.sites.find(s => s.id === id && s.kind === 'town')

/** Makes a link with a town, by its site's id. With a server it is the server's word that counts (Links.Make there), and this follows by itself. */
export function linkTown(sim: Sim, id: number, how = 'helped') {
  const me = linksOf(sim), town = townOf(sim, id)
  if (!town || me.towns.has(id)) return
  me.towns.set(id, { since: sim.day, how })
  me.lost.delete(id)
  tell(sim, fill(pick(sim.random, how === 'defended' ? SAVED : HELPED), { town: town.name }), town.region)
  sim.happenAt('linked', town)
}

/** The land one can come to from where the player began, by the gates that are open. */
export function landsOpen(sim: Sim): Set<number> {
  const { cell, w, sites } = sim.world, at = (p: { x: number; y: number }) => cell![Math.floor(p.y) * w + Math.floor(p.x)], open = new Set([at(sim.home), at(sim.trail.length ? { x: sim.trail[0].by.ex, y: sim.trail[0].by.ey } : sim.player)])
  for (let more = true; more;) {
    more = false
    for (const s of sites) if (s.pass && !s.pass.closed && s.pass.joins.some(j => open.has(j)) && !s.pass.joins.every(j => open.has(j))) { for (const j of s.pass.joins) open.add(j); more = true }
  }
  return open
}

/** The towns the player has a link with, and those that are in trouble. */
export function links(): Links {
  /** The day the last threat was over, or -1 before there was any. */
  let rested = -1
  /** Those just won, of which the server's word may be still on its way. */
  const won = new Set<number>()
  /** Folk who have had something of the day put into their mouths. */
  const primed = new WeakSet<object>()

  /** Puts whoever threatens a town before its gate, to one side, so that one can still get in. */
  const stand = (sim: Sim) => {
    const t = me.threat, town = t && townOf(sim, t.town)
    if (!t || !town || sim.beaten.has(t.key) || (sim.banished ?? sim.mobs).some(a => a.post === t.key)) return
    const { blocked, hurdle, w } = sim.world, free = (x: number, y: number) => { const k = Math.floor(y) * w + Math.floor(x); return !blocked[k] && !hurdle[k] && !sim.world.sites.some(s => s !== town && Math.hypot(s.x - x, s.y - y) < 2) }
    const [x, y] = ([[2.9, 0.7], [-2.9, 0.7], [2.9, 1.7], [-2.9, 1.7], [2.2, 2.6], [-2.2, 2.6], [0, 3.4]] as const).map(([u, v]) => [town.ex + u, town.ey + v]).find(([x, y]) => free(x, y)) ?? [town.ex + 2.9, town.ey + 0.7]
    const kind = rollMob('roam', t.side, t.strength, sim.random, 0, sim.released)
    const a = spawn(sim, 'guard', x, y, t.strength, t.side, { ...kind, ...likeness(t.deck, sim.released), behavior: 'guard', name: t.name, deck: t.deck, strength: t.strength, life: t.life })
    a.post = t.key
    if (sim.banished) { remove(sim, a); sim.banished.push(a) }
  }

  const begin = (sim: Sim, day: number) => {
    const open = landsOpen(sim), { cell, w } = sim.world, first = rested < 0, here = sim.town?.id
    const towns = sim.world.sites.filter(s => s.kind === 'town' && s.id !== here && open.has(cell![Math.floor(s.y) * w + Math.floor(s.x)]))
    const mine = towns.filter(s => me.towns.has(s.id)), others = towns.filter(s => !me.towns.has(s.id))
    const from = mine.length && (mine.length >= MOST_LINKS || !others.length || sim.random() < 0.5) ? mine : others
    if (!from.length) return
    // The first is near home, and after that it is one of the four nearest to where the player is.
    const p = first ? sim.home : sim.trail.length ? sim.trail[0].by : sim.player, near = [...from].sort((a, b) => Math.hypot(a.x - p.x, a.y - p.y) - Math.hypot(b.x - p.x, b.y - p.y))
    const town = first ? near[0] : pick(sim.random, near.slice(0, 4)), { board } = realm(sim)
    const side = board.campaign && board.campaign.by !== town.region ? board.campaign.by : pick(sim.random, [0, 1, 2, 3, 4].filter(c => c !== town.region))
    const most = first ? 1 : Math.min(5, hardnessAt(sim, town.x, town.y) + (me.towns.has(town.id) ? 1 : 0)), roll = () => rollMob('roam', side, most, sim.random, 0, sim.released)
    // Nobody much stronger than that comes, as the town can't choose another day for it.
    let k = roll()
    for (let n = 0; n < 40 && k.strength > most; n++) { const o = roll(); if (o.strength < k.strength) k = o }
    me.threat = { key: `attacker/${town.id}/${day}`, town: town.id, due: day + HOLDS, side, name: `${pick(sim.random, NUISANCES)} ${k.name.split(',')[0]}`, deck: k.name, strength: k.strength, life: k.life }
    stand(sim)
    tell(sim, fill(pick(sim.random, THREAT), { town: town.name, foe: me.threat.name, days: `${inWords(HOLDS)} days` }), side)
  }

  /** It is over, one way or the other. */
  const end = (sim: Sim, beaten: boolean) => {
    const t = me.threat!, town = townOf(sim, t.town)!, mine = me.towns.has(t.town), b = { town: town.name, foe: t.name }
    me.threat = null
    rested = sim.day
    if (beaten) {
      if (mine) tell(sim, fill(pick(sim.random, HELD), b), town.region)
      else { won.add(t.town); linkTown(sim, t.town, 'defended') }
      return
    }
    const foe = sim.mobs.find(a => a.post === t.key)
    if (foe) remove(sim, foe)
    if (sim.banished) sim.banished = sim.banished.filter(a => a.post !== t.key)
    if (mine) { me.towns.delete(t.town); me.lost.add(t.town) }
    tell(sim, fill(pick(sim.random, mine ? LOST : LEFT), b), t.side)
  }

  const me: Links = {
    name: 'links', towns: new Map(), threat: null, lost: new Set(),
    step(sim) { if (me.threat && sim.beaten.has(me.threat.key)) end(sim, true) },
    dawn(sim, day) {
      if (!sim.world.cell) return
      const t = me.threat
      if (t && !sim.beaten.has(t.key)) {
        if (day >= t.due) end(sim, false)
        else tell(sim, fill(pick(sim.random, HURRY), { town: townOf(sim, t.town)!.name, foe: t.name, days: t.due - day === 1 ? 'one day' : `${inWords(t.due - day)} days` }), t.side)
      } else if (!t && (rested < 0 || (day - rested >= REST && sim.random() < ODDS))) begin(sim, day)
    },
    /** In a town some have heard the news, and know who the player is. */
    entered(sim, area) {
      if (area.kind !== 'town' || !sim.town) return
      const folk = sim.actors.filter(a => a.lines.length && !primed.has(a)), lines = gossip(sim, sim.town)
      for (const a of folk) primed.add(a)
      // Every other one of them has something to say of it, and says that first.
      folk.filter((_, i) => i % 2 === 0).forEach((a, i) => { if (lines[i]) a.lines = [lines[i], ...a.lines] })
    },
    agree(sim, { towns, threat }) {
      // Who is just being beaten makes the link as they go (end), so that it is told once.
      const theirs = new Set(towns.map(t => t.town)), going = me.threat && threat?.done && threat.key === me.threat.key ? me.threat : null
      for (const id of [...me.lost]) if (!theirs.has(id)) me.lost.delete(id)
      for (const { town, how } of towns) { won.delete(town); if (!me.lost.has(town) && town !== going?.town) linkTown(sim, town, how) }
      for (const id of [...me.towns.keys()]) if (!theirs.has(id) && !won.has(id)) me.towns.delete(id)
      // Beaten in a duel that was over only after the page had been closed on it.
      if (going && !sim.encounter && sim.against !== going.key) {
        const foe = sim.mobs.find(a => a.post === going.key)
        if (foe) remove(sim, foe)
        sim.beaten.add(going.key)
      }
    },
    marks: sim => { const s = me.threat && townOf(sim, me.threat.town); return s ? [{ x: s.x, y: s.y, color: '#ff5a3c', ring: 5, label: `The ${me.threat!.name}` }] : [] },
    save: () => ({ towns: [...me.towns], threat: me.threat, rested, lost: [...me.lost] }),
    load(sim, saved) {
      const s = saved as { towns: [number, { since: number; how: string }][]; threat: Threat | null; rested: number; lost: number[] }
      me.towns = new Map(s.towns)
      me.threat = s.threat
      me.lost = new Set(s.lost)
      rested = s.rested
      stand(sim)
    },
  }
  return me
}

/** What a kind of creature looks like, from its own card. */
function likeness(deck: string, released: number) {
  const k = ROSTER.find(r => r.name === deck)!
  return { look: (hasLearned(SET_NAMES.indexOf(k.set), released) ? k.look + ROSETTE : k.look), girth: k.girth, set: k.set, still: false }
}

/** What there is to say in a town of late, the most pressing first. */
export function gossip(sim: Sim, town: Site): string[] {
  const { board } = realm(sim), { towns, threat } = linksOf(sim), list = sim.world.territories!, say: string[] = [], r = sim.random
  const place = (id: number) => midway(list[id - 1].name), left = threat && threat.due - sim.day
  if (threat) {
    const b = { foe: threat.name, town: sim.world.sites.find(s => s.id === threat.town)!.name, days: left === 1 ? 'one day' : `${inWords(left!)} days` }
    say.push(...(threat.town === town.id ? GOSSIP.besieged : [pick(r, GOSSIP.elsewhere)]).map(t => fill(t, b)))
  }
  if (towns.has(town.id)) say.push(...GOSSIP.friend.slice(0, threat ? 1 : 3))
  const mine = town.territory && list[town.territory - 1]
  if (mine && !mine.heart && mine.owner !== mine.native) say.push(fill(pick(r, GOSSIP.ours), { by: SIDES[mine.owner], from: SIDES[mine.native] }))
  if (board.campaign) say.push(fill(pick(r, GOSSIP.muster), { by: SIDES[board.campaign.by], place: place(board.campaign.at) }))
  const lately = list.filter(t => !t.heart && t !== mine && board.since[t.id] > 0 && sim.day - board.since[t.id] <= 4)
  for (const t of lately.slice(0, 2)) say.push(fill(pick(r, GOSSIP.taken), { by: SIDES[t.owner], place: place(t.id) }))
  for (const id of Object.keys(board.quiet)) say.push(fill(pick(r, GOSSIP.quiet), { place: place(Number(id)) }))
  for (const id of Object.keys(board.guests)) say.push(fill(pick(r, GOSSIP.guests), { place: place(Number(id)), by: SIDES[board.guests[Number(id)].of] }))
  return say
}

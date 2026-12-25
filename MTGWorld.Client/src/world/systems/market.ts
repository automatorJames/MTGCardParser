import { Hurdle, type Site, SOLID, tileAt } from '../area.ts'
import { AFTER, GUESTS, PACKED, RUMORS, SELLERS, SIGHTED, type StallKey } from '../market/cast.ts'
import { FAR, footing, glade, LIGHT, STALLS, STANDS, windOf } from '../market/ground.ts'
import { hash2, pick } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import { lookAt, say } from '../sim/places.ts'
import { type Actor, turnTo } from '../sim/types.ts'
import type { Night } from './night.ts'
import type { System } from './system.ts'
import { tell } from './tidings.ts'

/** On which night it is, by the number of the day before it, near which town, and where its middle is. */
export interface Late { night: number; town: string; x: number; y: number }

export interface Market extends System {
  /** The next one there is word of, or the one there is. */
  next: Late | null
  /** Seconds since the lamps were lit, or null while it doesn't stand. */
  since: number | null
  /** Whether a spot is in its light, where nobody robs anybody. */
  lights(x: number, y: number): boolean
}
export const marketOf = (sim: Sim): Market => sim.system<Market>('market')

/** From when to when its lamps are lit. The robbers are up just before. */
export const OPENS = 20.5, SHUTS = 5.2
/** One night in so many has a market, but never which; and how far from its town one still takes any notice of it. */
const EVERY = 3, HEARD = 22

/** Whether the night after a day has a market: one of the first two, and from then on one of every three. */
export const isMarketNight = (seed: number, day: number): boolean => (day < EVERY ? day === 1 + Math.floor(hash2(seed, 0, 71) * 2) : day % EVERY === Math.floor(hash2(seed, Math.floor(day / EVERY), 71) * EVERY))

/** The night market: on some nights lamps are lit in the wild not far from a town, and there are stalls till dawn. */
export function market(): Market {
  let undo: (() => void) | null = null, here: Actor[] = [], seen = false, after = false, stood = false
  const dark = (sim: Sim) => sim.hour >= OPENS || sim.hour < SHUTS

  /** Stands where they are put, and turns to whoever comes near. */
  const stand = (facing: number) => (sim: Sim, a: Actor, dt: number) => {
    const p = sim.player, near = Math.hypot(p.x - a.x, p.y - a.y) < 2.6
    a.facing += turnTo(a.facing, near ? Math.atan2(p.y - a.y, p.x - a.x) : facing) * (1 - Math.exp(-5 * dt))
    a.vx = a.vy = 0
    a.stun = 0
  }
  /** Everywhere that can be walked to from where the player is: a town past a shut gate is no use to anybody. */
  const about = (sim: Sim, x: number, y: number) => {
    const { w, blocked } = sim.world, been = new Uint8Array(blocked.length), todo = [tileAt(sim.world, x, y)]
    been[todo[0]] = 1
    while (todo.length) { const k = todo.pop()!; for (const n of [k - 1, k + 1, k - w, k + w]) if (n >= 0 && n < been.length && !been[n] && !blocked[n]) { been[n] = 1; todo.push(n) } }
    return been
  }
  /** Whoever of the day's creatures sleeps where it is going to be is put to bed a little further off. */
  const clear = (sim: Sim, at: Late) => {
    const a = sim.world, inTheWay = (x: number, y: number) => Math.hypot(x - at.x, y - at.y) < 7.5
    for (const m of sim.mobs) {
      if (m.post || !m.traits || !(inTheWay(m.x, m.y) || inTheWay(m.hx, m.hy))) continue
      for (let i = 0; i < 60; i++) {
        const way = sim.random() * Math.PI * 2, far = 9 + i * 0.1, x = at.x + Math.cos(way) * far, y = at.y + Math.sin(way) * far, k = tileAt(a, x, y)
        if (a.blocked[k] || a.hurdle[k] !== Hurdle.None || !sim.reached[k]) continue
        m.hx = x; m.hy = y
        if (inTheWay(m.x, m.y)) { m.x = m.safeX = m.bx = x; m.y = m.safeY = m.by = y }
        break
      }
    }
  }
  const put = (sim: Sim, at: Late) => {
    const a = sim.world, under = footing(a, at), were = under.map(k => a.blocked[k]), who: Actor[] = [], sites: Site[] = [], region = a.region[tileAt(a, at.x, at.y)]
    const site = (x: number, y: number, ey: number, of: Partial<Site> & { name: string }) => { const s: Site = { id: 8000 + sites.length, kind: 'stall', region, x, y, ex: x, ey, v: 0, ...of }; sites.push(s); return s }
    clear(sim, at)
    for (const k of under) a.blocked[k] = SOLID
    for (const s of STALLS) {
      const it = SELLERS[s.key], x = at.x + s.x, y = at.y + s.y
      const counter = site(x, y, y + 1.05, { name: it.sign, piece: `market ${s.key}`, reach: 1.75, tall: 3, prompt: it.prompt, act: (sim, site) => deal(sim, site, s.key) })
      who.push(Object.assign(actor(sim, it.look, region, it.name, null, x, y - 0.75), { facing: Math.PI / 2, serves: counter, mind: stand(Math.PI / 2) }))
    }
    const guests = GUESTS.map((g, i) => ({ g, luck: hash2(i, at.night, 73) })).sort((p, q) => p.luck - q.luck).slice(0, STANDS.length)
    guests.forEach(({ g }, i) => {
      const s = STANDS[i], x = at.x + s.x, y = at.y + s.y
      const spot = site(x, y, y + 0.6, { name: g.name, piece: 'guest', reach: 1.25, tall: 2, prompt: g.prompt, lines: g.lines, act: lookAt })
      who.push(Object.assign(actor(sim, g.look, g.region, g.name, null, x, y), { facing: s.facing, size: g.size ?? 1, serves: spot, mind: stand(s.facing) }))
    })
    a.sites.push(...sites)
    sim.mobs.push(...who)
    here = who
    undo = () => {
      under.forEach((k, i) => { a.blocked[k] = were[i] })
      a.sites = a.sites.filter(s => !sites.includes(s))
      for (const all of [sim.mobs, sim.banished ?? []]) for (let i = all.length - 1; i >= 0; i--) if (who.includes(all[i])) all.splice(i, 1)
      if (sim.near && sites.includes(sim.near)) sim.near = null
      if (sim.speech && (sites as unknown[]).includes(sim.speech.of)) sim.speech = null
      if (sim.errand && (sites as unknown[]).includes(sim.errand)) sim.stop()
    }
    me.since = 0
  }
  const deal = (sim: Sim, site: Site, key: StallKey) => {
    const { player: p } = sim
    p.facing = sim.reachedTo = Math.atan2(site.y - p.y, site.x - p.x)
    sim.sinceReach = 0
    if (key !== 'soup') { sim.wants.push({ kind: 'open', screen: 'nightmarket', with: { stall: key, night: me.next!.night } }); return }
    const night = sim.system<Night>('night'), lines = night.hearts < night.most ? SELLERS.soup.hello : [...SELLERS.soup.hello, ...SELLERS.soup.bare]
    night.hearts = night.most
    say(sim, site, pick(sim.random, lines))
    sim.happenAt('slurp', site)
    sim.wants.push({ kind: 'ask', ask: 'soup', with: me.next!.night })
  }

  const me: Market = {
    name: 'market', next: null, since: null,
    lights: (x, y) => me.since !== null && !!me.next && Math.hypot(x - me.next.x, y - me.next.y) < LIGHT,
    step(sim, dt) {
      const at = me.next, p = sim.player
      if (me.since !== null) me.since += dt
      if (!at) return
      const far = sim.area === sim.world ? Math.hypot(p.x - at.x, p.y - at.y) : Infinity
      // Whoever has sent the creatures away still finds the market kept.
      if (undo && sim.banished?.includes(here[0])) { sim.banished = sim.banished.filter(a => !here.includes(a)); sim.mobs.push(...here) }
      if (sim.day === at.night && dark(sim)) {
        if (undo) { if (!seen && far < 12) { seen = true; sim.notice = pick(sim.random, SIGHTED) } return }
        // Nobody has a stall put up on top of them, and what has changed hands or grown since may have left no room. Whoever left the game at a counter finds it where it was.
        const close = stood ? 0.75 : 1.3
        if (footing(sim.world, at).some(k => Math.hypot((k % sim.world.w) + 0.5 - p.x, Math.floor(k / sim.world.w) + 0.5 - p.y) < close) && far < 9) return
        stood = false
        put(sim, at)
        if (far < 40) sim.happenAt('lanterns', { x: at.x, y: at.y, region: sim.world.region[tileAt(sim.world, at.x, at.y)] })
        return
      }
      if (undo) {
        undo()
        undo = null
        me.since = null
        after = true
        if (far < 14) { sim.notice = PACKED; sim.happenAt('lampsout', { x: at.x, y: at.y, region: sim.world.region[tileAt(sim.world, at.x, at.y)] }) }
      } else if (sim.day > at.night && after && far < 3.5 && !sim.notice) { after = false; sim.notice = pick(sim.random, AFTER) }
    },
    dawn(sim, day) {
      if (!isMarketNight(sim.world.seed, day)) return
      if (undo) { undo(); undo = null; me.since = null }
      const p = sim.trail[0] ? { x: sim.trail[0].by.ex, y: sim.trail[0].by.ey } : sim.player, towns = sim.world.sites.filter(s => s.kind === 'town').sort((a, b) => Math.hypot(a.x - p.x, a.y - p.y) - Math.hypot(b.x - p.x, b.y - p.y))
      const reached = about(sim, p.x, p.y), open = towns.filter(t => reached[tileAt(sim.world, t.ex, t.ey + 0.5)])
      // Where the woods or the hills leave no room by any of them, it is held further out.
      for (const [town, most] of [FAR, 2 * FAR].flatMap(far => open.map(t => [t, far] as const))) {
        const at = glade(sim.world, reached, town, day, most)
        if (!at) continue
        me.next = { night: day, town: town.name, ...at }
        seen = after = false
        tell(sim, pick(sim.random, RUMORS).replaceAll('{town}', town.name).replaceAll('{way}', windOf(town, at)), town.region)
        return
      }
    },
    marks: sim => (me.next && sim.day === me.next.night && (dark(sim) || sim.hour > SHUTS) ? [{ x: me.next.x, y: me.next.y, ring: HEARD / 4, color: '#ffcf6a', label: me.since === null ? 'Lanterns, tonight' : 'The night market' }] : []),
    save: () => (me.next ? { next: me.next, seen, after, stood: me.since !== null } : undefined),
    load(_, saved) { ({ next: me.next, seen, after, stood = false } = saved as { next: Late; seen: boolean; after: boolean; stood?: boolean }) },
  }
  return me
}

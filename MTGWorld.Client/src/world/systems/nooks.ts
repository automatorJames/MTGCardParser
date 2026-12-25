import type { Site } from '../area.ts'
import { SOLID, tileAt } from '../area.ts'
import { SET_NAMES } from '../mobs.ts'
import { DO, type Hide, hidesOf, INSIDE, near, tideAt } from '../nooks/hides.ts'
import { layNooks, type NookKey, NOOKS, nookOf, siteOf } from '../nooks/lay.ts'
import { type Crab, crawl, home, type Statue, statues, tiptoe } from '../nooks/movers.ts'
import { storyOf } from '../nooks/stories.ts'
import { FINDS, LINES } from '../nooks/words.ts'
import { ambusher, threatened } from '../sim/blow.ts'
import { goInside, say } from '../sim/places.ts'
import { stop, teleport } from '../sim/walk.ts'
import type { Sim } from '../sim.ts'
import type { MapMark, System } from './system.ts'

export interface Nooks extends System {
  /** Those the player has come upon, and the caches they have emptied. */
  found: Set<NookKey>
  taken: Set<string>
  /** All that will ever be hidden in this world; and the one opened last, and how long ago. */
  hides: readonly Hide[]
  opened: { id: string; ago: number } | null
  /** Those of them that are there by now, and haven't been emptied. */
  left(sim: Sim): Hide[]
  /** The nook the player is in or by, if they are. */
  at: NookKey | null
  /** How often each has been tried, and how long ago the last time was. */
  tries: Partial<Record<NookKey, number>>
  since: Partial<Record<NookKey, number>>
  /** Those who move about there: the stone gardeners, and whether they have crept up on somebody who then turned round; and the crabs. */
  statues: Statue[]
  caught: boolean
  crabs: Crab[]
  /** Which rib was sounded last and how many have been in a row; and seconds left of the whale's being near. */
  rib: { last: number; run: number }
  song: number
  /** What the button does at one, and does it: false is to go in. */
  ask(sim: Sim, key: NookKey): string
  use(sim: Sim, key: NookKey, site: Site): boolean
  /** Opens a cache, once. */
  take(sim: Sim, id: string, at: { x: number; y: number; region: number }): void
}
export const nooksOn = (sim: Sim): Nooks => sim.system<Nooks>('nooks')

/** From how near a nook has been come upon, and how near the ribs one must pass to sound them. */
const COME = 4.5, RIBS = 7
/** For how long the whale stays. */
const SONG = 26

/** Small places off the road, what goes on in them, and what people have hidden there and elsewhere (world/nooks). */
export function nooks(): Nooks {
  let back: { key: NookKey; x: number; y: number } | null = null, wait = 0, scrape = 0
  const ready = (sim: Sim, h: Hide) => h.nook === undefined || (h.nook === 'statues' ? me.caught : h.nook === 'crabs' ? tideAt(sim.hour) < 0.35 : !INSIDE.has(h.nook))
  const here = (sim: Sim): Hide | null => (sim.area !== sim.world || sim.encounter ? null : me.hides.find(h => h.since <= sim.released && !me.taken.has(h.id) && near(sim.world, h, sim.player) && ready(sim, h)) ?? null)
  const me: Nooks = {
    name: 'nooks', found: new Set(), taken: new Set(), hides: [], opened: null, at: null, tries: {}, since: {}, statues: [], caught: false, crabs: [], rib: { last: -1, run: 0 }, song: 0,
    left: sim => me.hides.filter(h => h.since <= sim.released && !me.taken.has(h.id)),
    begin(sim) {
      const a = sim.world, p = sim.player
      if (layNooks(a, sim.reached)) {
        // Nobody is walled in who stood there, nor wades who can't.
        for (const m of [...sim.mobs]) if (!m.post && a.sites.some(s => s.kind === 'nook' && Math.hypot(s.x - m.x, s.y - m.y) < 7)) sim.mobs.splice(sim.mobs.indexOf(m), 1)
      }
      // Its own, as one of them moves about.
      me.hides = hidesOf(a, sim.reached, SET_NAMES.length).map(h => ({ ...h }))
      // Tall grass would hide what there is to notice.
      const bare = new Set(me.hides.filter(h => h.sign !== 'nook' && h.sign !== 'heart').flatMap(h => [-1, 0, 1].flatMap(v => [-1, 0, 1].map(u => tileAt(a, h.x + u, h.y + v)))))
      a.props = a.props.filter(o => { const k = tileAt(a, o.x, o.y); return !bare.has(k) || !!a.blocked[k] || !!a.hurdle[k] })
      me.statues = statues(siteOf(a, 'statues'))
      me.crabs = home(siteOf(a, 'crabs'))
      const into = back && siteOf(a, back.key)
      if (into && !sim.trail.length) { const { x, y } = back!; goInside(sim, into); teleport(sim, x, y) }
      else if (sim.area === a && a.blocked[tileAt(a, p.x, p.y)] === SOLID) teleport(sim, p.x, p.y)
      back = null
    },
    step(sim, dt) {
      if (me.opened) me.opened.ago += dt
      for (const k of Object.keys(me.since) as NookKey[]) me.since[k]! += dt
      me.song = Math.max(0, me.song - dt)
      if (sim.area !== sim.world) return
      const p = sim.player
      if ((wait -= dt) <= 0) {
        wait = 0.25
        const s = sim.world.sites.find(s => s.kind === 'nook' && Math.hypot(s.x - p.x, s.y - p.y) < COME + 2)
        me.at = s ? nookOf(s).key : null
        if (s && !me.found.has(me.at!) && Math.hypot(s.x - p.x, s.y - p.y) < COME) {
          me.found.add(me.at!)
          sim.notice = `${s.name}. ${FINDS[me.at!]}`
          sim.happenAt('nookfound', s)
        }
      }
      if (!me.at) { if (me.rib.last >= 0) me.rib = { last: -1, run: 0 }; return }
      const s = siteOf(sim.world, me.at)
      if (!s) return
      // Nobody is set upon while they look at the view.
      sim.grace = Math.max(sim.grace, 0.5)
      if (me.at === 'statues') {
        const { moved, caught } = tiptoe(sim, s, me.statues, dt)
        if (caught && !me.caught) { sim.happenAt('ahem', s); say(sim, { ...s, x: me.statues[0].x, y: me.statues[0].y }, me.taken.has('nook/statues') ? 'They are all looking somewhere else. One of them is whistling.' : 'All of them stand very still. One is holding something out.') }
        me.caught = caught
        if (caught) Object.assign(me.hides.find(h => h.nook === 'statues')!, { x: me.statues[0].x, y: me.statues[0].y })
        if (moved && (scrape -= dt) <= 0) { scrape = 0.5 + sim.random() * 0.4; sim.happenAt('grate', s) }
      } else if (me.at === 'crabs') crawl(sim, me.crabs, dt, me.since.crabs ?? 99)
      else if (me.at === 'whale') {
        const x = p.x - s.x, y = p.y - s.y + 3.5, i = Math.floor(y)
        if (Math.abs(x) > 1.6 || i < 0 || i >= RIBS) { if (i < -1 || i > RIBS) me.rib.last = -1; return }
        if (i === me.rib.last) return
        const run = me.rib.last < 0 ? 1 : Math.abs(i - me.rib.last) === 1 ? me.rib.run + 1 : 1
        me.rib = { last: i, run }
        sim.happenAt('rib', { x: s.x, y: s.y - 3 + i, region: s.region }, i + 1)
        if (run < RIBS || me.song > 0) return
        me.rib.run = 0
        me.song = SONG
        sim.happenAt('whalesong', s)
        say(sim, s, 'Something very large has heard its name.')
      }
    },
    prompt(sim) { if (threatened(sim)) return null; const h = here(sim); return h ? (h.nook ? LINES[h.nook].take! : DO[h.sign]) : null },
    act(sim) {
      if (threatened(sim) || ambusher(sim)) return false
      const h = here(sim)
      if (!h) return false
      me.take(sim, h.id, h)
      return true
    },
    take(sim, id, at) {
      const h = me.hides.find(h => h.id === id)
      if (!h || me.taken.has(id)) return
      me.taken.add(id)
      me.opened = { id, ago: 0 }
      stop(sim)
      sim.sinceReach = 0
      sim.reachedTo = Math.atan2(at.y - sim.player.y, at.x - sim.player.x)
      sim.happenAt(h.sign === 'glint' || h.nook === 'letters' || h.nook === 'crabs' ? 'plop' : 'dig', at)
      sim.happenAt('uncover', at)
      const story = storyOf(sim.world, h, me.hides)
      if (story) say(sim, { ...sim.world.sites[0], x: at.x, y: at.y, reach: 1.5, tall: 1.2 }, story.note)
      sim.wants.push({ kind: 'ask', ask: 'cache', with: { id, from: story?.from ?? 'a hiding place' } })
    },
    ask(sim, key) { const { ask } = LINES[key]; return typeof ask === 'string' ? ask : ask(sim) },
    use(sim, key, site) {
      const n = me.tries[key] ?? 0
      me.tries[key] = n + 1
      if (INSIDE.has(key)) { sim.happenAt(LINES[key].sound, site); return false }
      me.since[key] = 0
      const lines = LINES[key].say(sim, site)
      say(sim, site, lines[n % lines.length])
      sim.happenAt(LINES[key].sound, site)
      return true
    },
    marks: (sim): MapMark[] => [...me.found].flatMap(key => { const s = siteOf(sim.world, key); return s ? [{ x: s.x, y: s.y, color: '#c9f0b4', label: s.name }] : [] }),
    entered(sim, area) { if (area === sim.world) me.at = null },
    save(sim) {
      const by = sim.trail[0]?.by
      return { found: [...me.found], taken: [...me.taken], tries: me.tries, ...(by?.kind === 'nook' && { in: { key: nookOf(by).key, x: Math.round(sim.player.x * 100) / 100, y: Math.round(sim.player.y * 100) / 100 } }) }
    },
    load(_, saved) {
      const o = saved as { found?: NookKey[]; taken?: string[]; tries?: Nooks['tries']; in?: typeof back }
      me.found = new Set((o.found ?? []).filter(k => NOOKS.some(n => n.key === k)))
      me.taken = new Set(o.taken)
      me.tries = o.tries ?? {}
      back = o.in ?? null
    },
  }
  return me
}

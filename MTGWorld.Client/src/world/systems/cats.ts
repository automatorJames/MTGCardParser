import type { Area, Site } from '../area.ts'
import { Ground, tileAt } from '../area.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { drive } from '../sim/body.ts'
import { actor } from '../sim/people.ts'
import { say } from '../sim/places.ts'
import { type Actor, type Look, turnTo } from '../sim/types.ts'
import { ASLEEP, type CatIs, COATS, ENOUGH, houseCat, ROAD_CATS, roadCat, SAYS, townCats } from '../wild/cats.ts'
import type { System } from './system.ts'

/** What a cat is doing: glad is while it is petted, and follow what comes of enough of it. */
export type Doing = 'sit' | 'sleep' | 'walk' | 'dash' | 'glad' | 'follow'
export interface Cat { is: CatIs; who: Actor; site: Site; doing: Doing; left: number; petted: number }
export interface Cats extends System {
  /** Those that are where the player is now. */
  here: Cat[]
  pet(sim: Sim, site: Site): void
}
export const catsOf = (sim: Sim): Cats => sim.system<Cats>('cats')

/** How far from where it lives a cat goes, how near one must be for it to look up, how many strokes it takes for it to come along, and for how long. */
const HOME = 4.5, SEES = 2.6, FOND = 3, ALONG = 28
const pose: Record<Doing, string> = { sit: 'sit', sleep: 'sleep', walk: 'walk', dash: 'walk', glad: 'glad', follow: 'walk' }

/** Cats, in towns, by the roads and in the houses. Every one of them can be petted, and that is all there is to it. */
export function cats(): Cats {
  const road: Cat[] = []
  const live = (sim: Sim, c: Cat, me: Actor, dt: number) => {
    const p = sim.player, dx = p.x - me.x, dy = p.y - me.y, d = Math.hypot(dx, dy), turn = (to: number) => { me.facing += turnTo(me.facing, to) * (1 - Math.exp(-7 * dt)) }
    c.left -= dt
    // A blow struck beside it, or somebody coming down out of the air, is no way to behave.
    if (c.doing !== 'dash' && d < 2.4 && (sim.sinceSwing < 0.1 || (p.z > 0.3 && d < 1.2))) { c.doing = 'dash'; c.left = 0.9; const way = Math.atan2(-dy, -dx) + (sim.random() - 0.5); me.tx = me.x + Math.cos(way) * 9; me.ty = me.y + Math.sin(way) * 9; sim.happenAt('hiss', c.site) }
    const go = (x: number, y: number, pace: number) => { const u = x - me.x, v = y - me.y, far = Math.hypot(u, v); if (far > 0.15) drive(sim, me, (u / far) * pace, (v / far) * pace, dt, 9); else drive(sim, me, 0, 0, dt, 9); return far }
    if (c.doing === 'follow') {
      if (c.left < 0 || d > 9) { c.doing = 'sit'; c.left = 4; me.hx = me.x; me.hy = me.y }
      else if (d > 1.3) go(p.x, p.y, Math.min(5.5, d * 2.4))
      else { drive(sim, me, 0, 0, dt, 9); turn(Math.atan2(dy, dx)) }
    } else if (c.doing === 'walk' || c.doing === 'dash') {
      const far = go(me.tx, me.ty, c.doing === 'dash' ? 6 : 1.1)
      if (c.left < 0 || far < 0.2) { c.left = 4 + sim.random() * 8; c.doing = c.doing === 'walk' && sim.random() < 0.35 && d > SEES ? 'sleep' : 'sit' }
      else if (c.doing === 'walk' && d < SEES) { c.doing = 'sit'; c.left = 3 }
    } else {
      drive(sim, me, 0, 0, dt, 9)
      if (c.doing !== 'sleep' && d < SEES + 1) turn(Math.atan2(dy, dx))
      if (c.left < 0) {
        if (c.doing === 'glad') { c.doing = c.petted % 7 >= FOND ? 'follow' : 'sit'; c.left = c.doing === 'follow' ? ALONG : 5 }
        else if (d < SEES) c.left = 2
        else { const way = sim.random() * 6.28, r = sim.random() * HOME; c.doing = 'walk'; c.left = 6; me.tx = me.hx + Math.cos(way) * r; me.ty = me.hy + Math.sin(way) * r }
      }
    }
    const still = Math.hypot(me.vx, me.vy) < 0.25
    me.look = `cat/${COATS[c.is.coat]}/${pose[c.doing] === 'walk' && still ? 'sit' : pose[c.doing]}` as Look
    c.site.x = c.site.ex = me.x
    c.site.y = me.y
    c.site.ey = me.y + 0.5
  }
  const put = (sim: Sim, area: Area, is: CatIs, x: number, y: number, n: number): Cat => {
    const site: Site = { id: 9000 + n, kind: 'cat', name: is.name, region: area.region[tileAt(area, x, y)], x, y, ex: x, ey: y + 0.5, v: 0, piece: 'cat' }
    const who = actor(sim, `cat/${COATS[is.coat]}/sit` as Look, site.region, is.name, null, x, y), c: Cat = { is, who, site, doing: sim.random() < 0.4 ? 'sleep' : 'sit', left: 2 + sim.random() * 8, petted: 0 }
    who.serves = site
    who.mind = (s, a, dt) => live(s, c, a, dt)
    area.sites.push(site)
    return c
  }
  const me: Cats = {
    name: 'cats', here: [],
    /** Those of the road live by signs and rings of stones, all over the world. */
    begin(sim) {
      const r = rng(sim.world.sites.filter(s => s.kind !== 'hive' && s.kind !== 'home').length * 101 + 7), by = sim.world.sites.filter(s => s.kind === 'sign' || s.kind === 'shrine' || s.kind === 'landmark').sort((a, b) => a.id - b.id || a.x - b.x), open = (x: number, y: number) => { const k = tileAt(sim.world, x, y); return !sim.world.blocked[k] && !sim.world.hurdle[k] && !!sim.reached[k] }
      if (!by.length || road.length) return
      const named = sim.world.sites.filter(s => s.kind === 'town')
      for (let n = 0, tries = 0; n < ROAD_CATS && tries < 900; tries++) {
        const s = by[Math.floor(((n + r()) / ROAD_CATS) * by.length)], x = s.x + (r() - 0.5) * 7, y = s.y + 1 + r() * 3
        if (!open(x, y) || road.some(c => Math.hypot(c.who.x - x, c.who.y - y) < 20)) continue
        const near = s.kind !== 'shrine' ? named.reduce((a, b) => (Math.hypot(a.x - x, a.y - y) < Math.hypot(b.x - x, b.y - y) ? a : b), named[0] ?? s) : s, c = put(sim, sim.world, roadCat(n++, near), x, y, n)
        road.push(c)
        ;(sim.banished ?? sim.mobs).push(c.who)
      }
      me.here = sim.area === sim.world ? road : []
    },
    entered(sim, area) {
      if (area === sim.world) { me.here = road; return }
      me.here = []
      const town = sim.trail.at(-1)?.by
      if (area.kind !== 'town' || town?.kind !== 'town' || area.sites.some(s => s.kind === 'cat')) return
      const r = rng(town.id * 53 + 5)
      for (const is of townCats(town)) for (let tries = 0; tries < 200; tries++) {
        const x = 9 + r() * (area.w - 18), y = 11 + r() * (area.h - 20), k = tileAt(area, x, y)
        // Nor on a pier, where nobody would get past it.
        if (area.blocked[k] || area.hurdle[k] || area.ground[k] === Ground.Bridge || sim.actors.some(a => Math.hypot(a.x - x, a.y - y) < 1.5)) continue
        const c = put(sim, area, is, x, y, me.here.length)
        sim.actors.push(c.who)
        me.here.push(c)
        break
      }
    },
    /** The one in the house does its own purring. */
    happened(sim, h) {
      if (h.kind !== 'purr' || sim.area.kind !== 'room') return
      const outside = sim.trail.at(-1)?.by, town = sim.trail.map(t => t.by).find(s => s.kind === 'town')
      sim.wants.push({ kind: 'ask', ask: 'pet', with: houseCat(sim.where, town ? `a house in ${town.name}` : outside?.name ?? 'a house') })
    },
    pet(sim, site) {
      const c = me.here.find(c => c.site === site)
      if (!c || c.doing === 'dash') return
      sim.reachedTo = Math.atan2(site.y - sim.player.y, site.x - sim.player.x)
      sim.sinceReach = 0
      c.petted++
      const asleep = c.doing === 'sleep'
      if (!asleep) c.doing = 'glad'
      c.left = asleep ? 5 : 1.8
      // After so many it has had enough of it, for the moment, and says so.
      say(sim, site, c.petted % 7 === 0 ? ENOUGH : asleep ? ASLEEP[c.petted % ASLEEP.length] : SAYS[(c.petted + c.is.coat * 3 + c.site.id) % SAYS.length])
      sim.happenAt('purr', site)
      if (c.petted % 7 === 0) { c.doing = 'walk'; c.left = 5; c.who.tx = c.who.hx; c.who.ty = c.who.hy }
      sim.wants.push({ kind: 'ask', ask: 'pet', with: c.is })
    },
  }
  return me
}

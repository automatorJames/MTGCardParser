import { type Site, tileAt } from '../area.ts'
import { breathe, type Den, makeDungeon, TIPTOE } from '../dungeon.ts'
import { rollMob } from '../mobs.ts'
import { SLASH, turnTo, WALK } from './types.ts'
import { grounded } from './body.ts'
import { actor } from './people.ts'
import { move, say } from './places.ts'
import { stop } from './walk.ts'
import type { Sim } from '../sim.ts'

// The den of the sleeping dragon.

/** Fires that a spark will light, and pots, which were asking for it. */
export function strikeThings(sim: Sim, den: Den, to: number) {
  const p = sim.player
  const touched = (x: number, y: number) => {
    const off = turnTo(sim.swungAt, Math.atan2(y - p.y, x - p.x)) * sim.sweepWay
    return Math.hypot(x - p.x, y - p.y) < SLASH.reach + 0.3 && off > -SLASH.half - 0.25 && off < to + 0.25
  }
  for (const f of den.fires) {
    if (f.lit || !touched(f.site.x, f.site.y)) continue
    f.lit = true
    f.site.name = 'Brazier'
    sim.happenAt('lit', f.site)
    if (den.open || den.fires.some(o => !o.lit)) continue
    den.open = true
    for (const k of den.gate) sim.area.blocked[k] = 0
    const k = den.gate[1]
    sim.happenAt('gate', { x: (k % sim.area.w) + 0.5, y: Math.floor(k / sim.area.w) + 0.5, region: f.site.region })
    sim.notice = 'Somewhere to the north, a gate goes down.'
  }
  for (const q of den.pots) {
    if (!q.whole || !touched(q.x, q.y)) continue
    q.whole = false
    sim.area.blocked[q.k] = 0
    sim.happenAt('smash', { x: q.x, y: q.y, region: sim.regionHere })
  }
}

export function enterDungeon(sim: Sim, site: Site) {
  let down = sim.dungeons.get(site)
  if (!down) {
    const area = makeDungeon(site)
    down = { area, actors: [] }
    sim.dungeons.set(site, down)
    for (const [x, y] of area.den.posts) {
      const t = rollMob('roam', site.region, 2, sim.random)
      down.actors.push(actor(sim, t.look, site.region, t.name, t, x, y))
    }
  }
  sim.delve = site
  move(sim, down.area)
  sim.actors = down.actors
  sim.grace = 2
}

export function leaveDungeon(sim: Sim) {
  const site = sim.delve!
  sim.delve = null
  move(sim, sim.world, site.ex, site.ey + 0.8)
  sim.actors = sim.mobs
  sim.grace = 2
}

/** Lights the torches as the player comes by, and sees to the dragon and what she makes of them. */
export function stepDen(sim: Sim, den: Den, dt: number) {
  const p = sim.player, d = den.dragon, here = p.y < den.threshold && !sim.blown
  for (const t of den.torches) if (!t.lit && Math.hypot(t.x - p.x, t.y - p.y) < 6.5) { t.lit = true; sim.happenAt('kindle', { x: t.x, y: t.y, region: sim.regionHere }) }
  if (den.coins.has(tileAt(sim.area, p.x, p.y)) && grounded(sim, p) && Math.abs(p.stride - sim.jingled) > 0.6) { sim.jingled = p.stride; sim.happenAt('jingle', { x: p.x, y: p.y, region: sim.regionHere }) }
  const v = Math.hypot(p.vx, p.vy), noise = !here ? 0 : v > TIPTOE || !grounded(sim, p) ? Math.max(0.5, v / WALK) : sim.sinceSwing < SLASH.time ? 0.8 : 0
  const heard = breathe(d, dt, noise, sim.random)
  if (heard) sim.happenAt(heard, d.site)
  if (heard === 'sneeze') {
    stop(sim)
    sim.blown = { x: p.x, y: p.y, t: 0 }
    sim.soot = 9
  }
  if (d.speak > 0 && (d.speak -= dt) <= 0) { say(sim, d.site, 'Mm? Oh. Take it, dear. I have two.'); sim.happenAt('tame', d.site) }
}

/** Tumbles through the air to the mat at the door of her chamber. */
export function fly(sim: Sim, dt: number) {
  const p = sim.player, b = sim.blown!, { x, y } = sim.area.den!.mat
  b.t = Math.min(1, b.t + dt / 0.85)
  p.x = p.safeX = b.x + (x - b.x) * b.t
  p.y = p.safeY = b.y + (y - b.y) * b.t
  p.z = Math.sin(b.t * Math.PI) * 2.4
  p.vx = p.vy = p.vz = p.kx = p.ky = 0
  p.facing = -Math.PI / 2
  if (b.t < 1) return
  p.z = 0
  sim.blown = null
  sim.happen('land', p)
}

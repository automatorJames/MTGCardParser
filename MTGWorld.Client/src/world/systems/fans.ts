import { tileAt } from '../area.ts'
import { seedOf } from '../bounties/where.ts'
import { rivalsOut } from '../mobs.ts'
import { pick, rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { drive, grounded } from '../sim/body.ts'
import { remove } from '../sim/blow.ts'
import { actor } from '../sim/people.ts'
import { say } from '../sim/places.ts'
import { type Actor, turnTo } from '../sim/types.ts'
import type { Bounties } from './bounties.ts'
import type { System } from './system.ts'

/** What it says as somebody comes for the thing it has been sitting with. */
export const FOND = [
  'We\u2019ve been very happy here, it and I.',
  'Shh. It was just about to say something.',
  'It followed me home. Well, I followed it. Well, it lay here.',
  'It\u2019s a good listener. Go on, ask it something.',
  'I\u2019ve told it everything. You\u2019ll have to take me seriously as well now.',
  'Is it yours? It never mentioned you.',
]

/** How far off it looks up, how near one is when it says so, and for how long it comes along behind whoever has the thing now. */
const SEES = 7, SAYS = 4.2, ALONG = 14
interface Fan { id: number; who: Actor; x: number; y: number; said: boolean; left: number | null }
export interface Fans extends System { readonly here: readonly Fan[] }

/** Something small has taken a liking to whatever lies lost in the open: it sits with it, hops about, and sees it off for a way. It fights nobody, and stops nobody. */
export function fans(): Fans {
  let here: Fan[] = []
  const live = (sim: Sim, f: Fan, dt: number) => {
    const { who: me } = f, p = sim.player, d = Math.hypot(p.x - me.x, p.y - me.y)
    const go = (x: number, y: number, pace: number, stop: number) => { const u = x - me.x, v = y - me.y, far = Math.hypot(u, v), to = far > stop ? pace : 0; drive(sim, me, (u / (far || 1)) * to, (v / (far || 1)) * to, dt, 8); return far <= stop }
    const face = (x: number, y: number) => { me.facing += turnTo(me.facing, Math.atan2(y - me.y, x - me.x)) * (1 - Math.exp(-7 * dt)) }
    me.timer -= dt
    if (f.left !== null) { f.left -= dt; if (go(p.x, p.y, 3.2, 1.5)) face(p.x, p.y) } else {
      // Its place is just beside the thing, where both are seen, and on the side where one isn't, so that it is never in the way of the hand that picks it up.
      if (go(f.x + (p.x > f.x ? -1.05 : 1.05), f.y + 0.1, 1.8, 0.2)) { if (d < SEES) face(p.x, p.y); else face(f.x, f.y) }
      if (d < SAYS && !f.said && !sim.speech) { f.said = true; say(sim, me, pick(rng(f.id * 7 + 3), FOND)) }
    }
    if (me.timer < 0 && grounded(sim, me)) { me.timer = (d < SEES ? 0.7 : 2.5) + sim.random() * (d < SEES ? 0.8 : 4); me.vz = 2.6 }
  }
  return {
    name: 'fans',
    get here() { return here },
    step(sim) {
      if (sim.area !== sim.world || sim.banished) return
      const { lying } = sim.system<Bounties>('bounties'), p = sim.player
      for (const f of here) if (f.left === null && !lying.some(l => l.held.id === f.id)) f.left = ALONG
      // When it has come far enough it stays behind, and goes its way once nobody is looking.
      for (const f of here.filter(f => f.left !== null && f.left < 0 && Math.hypot(f.who.x - p.x, f.who.y - p.y) > 1.4)) { sim.happen('land', f.who); remove(sim, f.who); here = here.filter(o => o !== f) }
      for (const { held, area, site } of lying) {
        if (area !== sim.world || here.some(f => f.id === held.id)) continue
        const region = area.region[tileAt(area, site.x, site.y)], all = rivalsOut(sim.released)[region].filter(k => !k.still)
        // One of the smallest there are in that land.
        const r = rng(seedOf(held.key)), k = pick(r, [...all].sort((a, b) => a.strength - b.strength || a.life[1] - b.life[1]).slice(0, 2))
        const f: Fan = { id: held.id, who: Object.assign(actor(sim, k.look, region, k.name, null, site.x + 0.9, site.y - 0.2), { size: 0.62 }), x: site.x, y: site.y, said: false, left: null }
        f.who.mind = (s, _, dt) => live(s, f, dt)
        here.push(f)
        sim.mobs.push(f.who)
      }
    },
  }
}

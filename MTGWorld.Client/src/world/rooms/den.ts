import type { Site } from '../area.ts'
import { makeDungeon } from '../dungeon.ts'
import { rollMob } from '../mobs.ts'
import { swing } from '../sim/blow.ts'
import { actor } from '../sim/people.ts'
import { lookAt, openChest } from '../sim/places.ts'
import type { Actor } from '../sim/types.ts'
import type { Plan } from './plan.ts'

/** What is kept of it: which fires, torches and pots are as they were, and whether the gate is down and the dragon tame. */
interface Kept { fires: boolean[]; torches: boolean[]; pots: boolean[]; open: boolean; tame: boolean }

/** The den of the sleeping dragon, which is under every dungeon there is. What goes on in it is in systems/den.ts. */
export const den: Plan = {
  name: 'den', lasting: true,
  make(_, door) {
    const area = makeDungeon(door), { den } = area
    for (const { site } of den.fires) {
      const lit = () => den.fires.some(f => f.site === site && f.lit)
      site.act = (sim, s) => { if (lit()) lookAt(sim, s); else swing(sim, Math.atan2(s.y - sim.player.y, s.x - sim.player.x)) }
      site.prompt = () => (lit() ? undefined : 'Strike the brazier')
    }
    const chest = area.sites.find(s => s.piece === 'chest')!, { dragon } = den
    area.prize = 3
    area.prizeId = `den/${door.id}`
    chest.prompt = sim => `${sim.chestOpen ? 'Close' : 'Open'} the chest`
    chest.act = (sim, s) => { openChest(sim, s); if (sim.chestOpen && !dragon.tame) { tame(dragon.site); dragon.tame = true; dragon.tickle = dragon.voiced = 0; dragon.speak = 3.2 } }
    dragon.site.act = (sim, s) => { if (dragon.tame) sim.happenAt('purr', s); lookAt(sim, s) }
    return area
  },
  people(sim, area, door) {
    const all: Actor[] = []
    area.den!.posts.forEach(([x, y], i) => {
      const post = `dungeon/${door.id}/${i}`
      if (sim.beaten.has(post)) return
      const t = rollMob('roam', door.region, 2, sim.random, 0, sim.released)
      all.push(Object.assign(actor(sim, t.look, door.region, t.name, t, x, y), { post }))
    })
    return all
  },
  save: ({ den }): Kept => ({ fires: den!.fires.map(f => f.lit), torches: den!.torches.map(t => t.lit), pots: den!.pots.map(p => p.whole), open: den!.open, tame: den!.dragon.tame }),
  load(_, area, __, saved) {
    const { fires, torches, pots, open, tame: tamed } = saved as Kept, den = area.den!
    den.fires.forEach((f, i) => { if ((f.lit = !!fires[i])) f.site.name = 'Brazier' })
    den.torches.forEach((t, i) => { t.lit = !!torches[i] })
    den.pots.forEach((p, i) => { p.whole = pots[i] !== false; if (!p.whole) area.blocked[p.k] = 0 })
    if ((den.open = open)) for (const k of den.gate) area.blocked[k] = 0
    if ((den.dragon.tame = tamed)) tame(den.dragon.site)
  },
}

function tame(lady: Site) { Object.assign(lady, { name: 'Dragon', verb: 'Pet', lines: ['She leans into it. The floor hums.', 'Her scales are as warm as a stove.', 'One wing lifts, to let you at the good spot.'] }) }

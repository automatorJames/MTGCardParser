import type { Area } from '../area.ts'
import { recallCar } from '../dungeons/archive.ts'
import type { Deep } from '../dungeons/deep.ts'
import { kindOf, lordOf, reveal } from '../dungeons/index.ts'
import type { Sim } from '../sim.ts'
import { kill } from '../sim/blow.ts'
import { leave, say } from '../sim/places.ts'
import type { System } from './system.ts'

export interface Deeps extends System {
  /** Whether the game is under way, and not just being taken up again. */
  under: boolean
  /** Seconds since the player was last put out of one, for whoever wants to make something of it. */
  out: number
  /** Whether the player has all the life they came with, as the page says: then the fountain isn't wasted on them. */
  well: boolean
  /** A game taken up again in one of them, where no duel is waiting any more: how the one that was on has gone, as the server has it (ui/asks/deep.ts). */
  resumed(sim: Sim, how: 'won' | 'lost' | 'neither'): void
}

const WAKES = ['You lost the duel, so you were put out. You wake up at the door. You can go in again.', 'You lost the duel. You wake up on the doorstep, with a note: \u201cBetter luck next time.\u201d', 'You lost the duel. Somebody carries you out, quite gently, and sets you down by the door.']

/** What goes on in every dungeon laid out by chance, and what its kind does in it (dungeons/). Whoever loses there is put outside, and whoever goes outside has it all before them again, but for doors and chests. */
export function deep(): Deeps {
  let was: Area | null = null, hailed: Deep | null = null, against: string | null = null
  const here = (sim: Sim) => sim.area.deep
  const lose = (sim: Sim) => { leave(sim); sim.notice = WAKES[Math.floor(sim.random() * WAKES.length)]; me.out = 0 }
  const me: Deeps = {
    name: 'deep', under: false, out: 99, well: false,
    begin(sim) { me.under = true; was = sim.area.deep ? sim.area : null; if (sim.against && here(sim) && sim.against.startsWith(here(sim)!.key)) against = sim.against; if (was) sim.wants.push({ kind: 'ask', ask: 'deep-resumed', with: { key: was.deep!.key } }) },
    resumed(sim, how) {
      if (!here(sim)) return
      if (how === 'won' && sim.against) sim.beaten.add(sim.against)
      if (how === 'neither' || !against) against = null
      // The next step sees to whoever it was, or to the player.
      const was = against
      sim.against = null
      if (how === 'lost' && !was) lose(sim)
    },
    entered(sim, area) {
      if (was?.deep && was !== area) over(sim, was)
      was = area.deep ? area : null
      if (!area.deep) return
      hailed = null
      kindOf(area.deep.kind).entered?.(area.deep, sim)
      if (me.under) sim.wants.push({ kind: 'ask', ask: 'deep-in', with: { key: area.deep.key, kind: area.deep.kind, depth: area.deep.depth, land: area.deep.land } })
    },
    step(sim, dt) {
      me.out += dt
      const d = here(sim), p = sim.player
      if (!d) return
      // A duel that was left with the page and gone on with since: it was somebody in here.
      if (against && !sim.against) {
        const foe = sim.actors.find(a => a.post === against), won = sim.beaten.has(against)
        against = null
        if (!won) { lose(sim); return }
        if (foe) { kill(sim, foe); me.parted!(sim, foe, 'challenge', true) }
      }
      kindOf(d.kind).step?.(d, sim, dt)
      if (hailed !== d && Math.hypot(p.x - d.boss[0], p.y - d.boss[1]) < 5.5) {
        const boss = sim.actors.find(a => a.post === `${d.key}/boss`)
        if (boss) { hailed = d; say(sim, boss, lordOf(d).hail) }
      }
    },
    struck(sim, touched) {
      const d = here(sim)
      if (!d) return
      kindOf(d.kind).struck?.(d, sim, touched)
      const { secret: s } = d
      if (s.found || !touched(s.x, s.y)) return
      reveal(sim.area)
      sim.happenAt('crumble', { x: s.x, y: s.y, region: d.land })
      sim.notice = 'It wasn\u2019t a real wall! There is a hidden room behind it.'
    },
    // One left with the page and skipped since wasn't lost.
    skipped() { against = null },
    parted(sim, foe, _, won) {
      const d = here(sim)
      if (!d || !foe.post?.startsWith(`${d.key}/`)) return
      if (!won) { lose(sim); return }
      if (foe.post !== `${d.key}/boss`) return
      sim.happenAt('triumph', { x: d.boss[0], y: d.boss[1], region: d.land })
      say(sim, { id: 91, kind: 'thing', name: foe.name, region: d.land, v: 0, tall: 1.4, x: d.boss[0], y: d.boss[1], ex: d.boss[0], ey: d.boss[1], reach: 5 }, lordOf(d).beaten)
    },
  }
  return me
}

/** The player has gone out of one: whoever was in the way there gets up again, unless they have been right to the end, and the fountain fills. */
function over(sim: Sim, area: Area) {
  const d = area.deep!
  if (!sim.beaten.has(`${d.key}/boss`)) for (const post of [...sim.beaten]) if (post.startsWith(`${d.key}/`)) sim.beaten.delete(post)
  d.fountain.drunk = false
  if (d.kind === 'archive') recallCar(d, area)
  // A castle is another one when it has changed hands.
  if (d.castle) for (const [key, inside] of sim.insides) if (inside.area === area) sim.insides.delete(key)
  sim.wants.push({ kind: 'ask', ask: 'deep-out', with: { key: d.key } })
}

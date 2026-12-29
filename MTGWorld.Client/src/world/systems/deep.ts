import { type Area, tileAt } from '../area.ts'
import { recallCar } from '../dungeons/archive.ts'
import { footpath } from '../dungeons/catacomb.ts'
import { type Deep, passed, unlock, within } from '../dungeons/deep.ts'
import { kindOf, lordOf, reveal } from '../dungeons/index.ts'
import type { Sim } from '../sim.ts'
import type { Actor } from '../sim/types.ts'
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

/** What whoever has a key says when somebody comes up to them. */
const KEYS = ['I have the key. You want the key. I think we both know what happens now.', 'Nobody goes past without the key, and the key is staying with me.', 'You can have the key if you beat me. Nobody has yet. It is a very shiny key.', 'Lost? The way on is locked, and I have the key. Get out your deck.']

/** What goes on in every dungeon laid out by chance, and what its kind does in it (dungeons/). Whoever loses there is put outside, and whoever goes outside has it all before them again, but for doors, chests and those who had a key. */
export function deep(): Deeps {
  let was: Area | null = null, hailed: Deep | null = null, against: string | null = null
  let greeted = new Set<string>(), rounds = new Map<Actor, Round>()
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
      greeted = new Set()
      rounds = new Map()
      for (const t of area.deep.turnkeys) if (passed(sim, area.deep, t)) unlock(area, t)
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
      for (const a of sim.actors) if (a.post?.startsWith(`${d.key}/w`)) goAbout(sim, d, a, rounds, dt)
      for (const t of d.turnkeys) {
        const who = sim.actors.find(a => a.post === t.post)
        // Beaten, or gone some other way, as when a duel is skipped.
        if (!who) { if (t.link && !t.link.open) { unlock(sim.area, t); sim.happenAt('unbar', { x: t.link.x, y: t.link.y, region: d.land }) } }
        else if (!greeted.has(t.post) && within(d.rooms[t.room], p.x, p.y) && Math.hypot(p.x - who.x, p.y - who.y) < 5) { greeted.add(t.post); say(sim, who, KEYS[(t.n + d.land) % KEYS.length]) }
      }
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
      const key = d.turnkeys.find(t => t.post === foe.post)
      if (key) sim.notice = `You beat the ${key.name}. ${key.link ? 'The gate they had the key to is open now' : 'The drawer they were minding is unlocked now'}, and so is their chest.`
      if (foe.post !== `${d.key}/boss`) return
      sim.happenAt('triumph', { x: d.boss[0], y: d.boss[1], region: d.land })
      say(sim, { id: 91, kind: 'thing', name: foe.name, region: d.land, v: 0, tall: 1.4, x: d.boss[0], y: d.boss[1], ex: d.boss[0], ey: d.boss[1], reach: 5 }, lordOf(d).beaten)
    },
  }
  return me
}

/** Where one of those who go about is off to, a tile at a time, how long they have been at the next, and how long they rest before they go again. */
interface Round { way: [number, number][]; at: number; rest: number }
/** How far they go at a time, in steps. */
const FURTHEST = 46

/** From room to room, by floor that holds, and never into the first or the last. Whoever has seen the player has other things to do. */
function goAbout(sim: Sim, d: Deep, a: Actor, rounds: Map<Actor, Round>, dt: number) {
  let o = rounds.get(a)
  if (!o) rounds.set(a, (o = { way: [], at: 0, rest: 1 + sim.random() * 4 }))
  if (a.mood !== 'idle') { o.way = []; o.rest = 2; return }
  const next = o.way[0]
  if (!next) {
    if ((o.rest -= dt) > 0) return
    o.rest = 0.6 + sim.random()
    const rooms = d.rooms.filter(q => q.role !== 'entry' && q.role !== 'boss' && !within(q, a.x, a.y) && Math.abs(q.x - a.x) + Math.abs(q.y - a.y) < FURTHEST), to = rooms[Math.floor(sim.random() * rooms.length)]
    if (!to) return
    const x = to.x + Math.floor(sim.random() * 5) - 2, y = to.y + Math.floor(sim.random() * 5) - 2, k = tileAt(sim.area, x, y)
    if (sim.area.blocked[k] || sim.area.hurdle[k]) return
    const way = footpath(sim.area, tileAt(sim.area, a.x, a.y), k)
    // The archive's car is for those with a card.
    if (way.length > FURTHEST || way.some(([i, j]) => d.rock[tileAt(sim.area, i, j)] === 2)) return
    o.way = way; o.at = 0
    return
  }
  // The floor may have gone from under where they were going, or something stands in the way.
  if ((o.at += dt) > 4 || sim.area.hurdle[tileAt(sim.area, ...next)] || sim.area.blocked[tileAt(sim.area, ...next)]) { o.way = []; o.rest = 1; a.hx = a.x; a.hy = a.y; return }
  // Where they are is where they are at home: it is from there that they are drawn away.
  a.hx = a.tx = next[0]; a.hy = a.ty = next[1]; a.timer = 0.5
  if (Math.hypot(next[0] - a.x, next[1] - a.y) > 0.35) return
  o.way.shift(); o.at = 0
  if (!o.way.length) o.rest = 3 + sim.random() * 6
}

/** The player has gone out of one: whoever was in the way there gets up again, but for those who had a key, unless they have been right to the end, and the fountain fills. */
function over(sim: Sim, area: Area) {
  const d = area.deep!
  if (!sim.beaten.has(`${d.key}/boss`)) for (const post of [...sim.beaten]) if (post.startsWith(`${d.key}/`) && !d.turnkeys.some(t => t.post === post)) sim.beaten.delete(post)
  d.fountain.drunk = false
  if (d.kind === 'archive') recallCar(d, area)
  // A castle is another one when it has changed hands.
  if (d.castle) for (const [key, inside] of sim.insides) if (inside.area === area) sim.insides.delete(key)
  sim.wants.push({ kind: 'ask', ask: 'deep-out', with: { key: d.key } })
}

import { type Area, Colorless, type Site } from '../area.ts'
import type { Rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { grounded } from '../sim/body.ts'
import type { Actor } from '../sim/types.ts'
import { type Deep, every, type Kind, type Laid, pit, put, type Room, stand, within } from './deep.ts'
import { lay } from './layout.ts'

// The hive, where what is done to one is done to all of its kind. There is a chasm in it with shells to cross on: stand on one,
// and every other of its make goes down with it. In the other chasm they are all asleep below, until somebody pokes a bud of
// their make. The slivers themselves are no different: strike one, and they all see stars. It is the one place of its sort, and
// is shut until the set is out that has its queen in it.

/** Where Stronghold stands among the sets (mobs.ts). */
export const OPENS = 13
/** How long all of a make bear somebody on one of them, how long they take to come up again, and how long the woken stay awake. */
export const BEARS = 1.5, RISES = 1.3, AWAKE = 7.5
/** What shells there are: a claw, a wing and an eye. */
export const MAKES = 3
export interface Shell { x0: number; y0: number; x1: number; y1: number; make: number; room: number }
/** A chasm: whether its shells sink under one's weight, or sleep; how far under those of each make are, from 0 to 1, and which have gone down altogether, and stay down until they are most of the way up again; and since when they were last woken. */
export interface Chasm { room: number; how: 'sink' | 'sleep'; x0: number; y0: number; x1: number; y1: number; under: number[]; down: boolean[]; woken: number[]; shells: Shell[] }
export interface Bud { site: Site; make: number; room: number; struck: number }
export interface Hive { chasms: Chasm[]; buds: Bud[]; safe: { x: number; y: number }; /** When they last all felt something, and how many there were. */ felt: number; many: number }
const of = (d: Deep) => d.trick as Hive
const shuffled = (r: Rng, list: number[]): number[] => { const all = [...list]; for (let i = all.length - 1; i > 0; i--) { const j = Math.floor(r() * (i + 1)); [all[i], all[j]] = [all[j], all[i]] } return all }
export const gone = (c: Chasm, make: number): boolean => (c.how === 'sink' ? c.down[make] : c.under[make] >= 0.4)
export const shellAt = (c: Chasm, x: number, y: number): Shell | undefined => c.shells.find(s => within(s, x, y))

function settle(area: Area, c: Chasm) { for (const s of c.shells) for (let y = s.y0; y <= s.y1; y++) for (let x = s.x0; x <= s.x1; x++) pit(area, y * area.w + x, gone(c, s.make)) }

/** Everyone in the hive but the one it happened to. */
const others = (d: Deep, sim: Sim, a: Actor | null) => sim.actors.filter(o => o !== a && o.post?.startsWith(`${d.key}/`) && o.post !== `${d.key}/boss`)
const was = new WeakMap<Actor, { stun: number; mood: string }>()

export const hive: Kind = {
  name: 'hive', land: Colorless, brood: 'Muscle Sliver', title: 'a hive, with a queen in it', rumor: 'What is done to one of them is done to all of them. That goes for the furniture.',
  boss: {
    name: 'Her Majesty the Sliver Queen', look: 'sliverQueen', life: 40, size: 1.7, girth: [1.35, 1.2, 2.4],
    about: 'Her Majesty the Sliver Queen, who has never had a thought to herself, and would like to share this one: go away.',
    hail: 'We are pleased. We are hungry. We are eleven hundred, and one of us has your boot. Do sit.', beaten: 'Ow. Ow. Ow. Ow. No, let us finish, there are a great many of us. Ow.',
  },
  // One goes through both its chasms from the south to the north. It is always as deep as it is.
  layout(_: number, r: Rng): Laid {
    for (;;) {
      const laid = lay(4, false, r), tricks = laid.rooms.filter(o => o.role === 'trick')
      if (tricks.every(o => laid.links.filter(l => l.from === o.id || l.to === o.id).every(l => l.ns) && !within(o, laid.secret.x, laid.secret.y, 1.5))) return laid
    }
  },
  build(d, area, r) {
    const t: Hive = { chasms: [], buds: [], safe: { ...area.start }, felt: -9, many: 0 }
    d.trick = t
    d.rooms.filter(o => o.role === 'trick').forEach((o: Room, n) => {
      const c: Chasm = { room: o.id, how: n ? 'sleep' : 'sink', x0: o.x0, y0: o.y0 + 1, x1: o.x1, y1: o.y1 - 1, under: Array(MAKES).fill(n ? 1 : 0), down: Array(MAKES).fill(false), woken: Array(MAKES).fill(-99), shells: [] }
      const mid = Math.floor(o.x), makes = shuffled(r, [0, 1, 2])
      // Two rows of three, each two tiles by two. Straight on lies one of the same make, which is no good to anyone; or of the other make that is asleep.
      for (const [row, y] of [[0, o.y1 - 3], [1, o.y0 + 2]] as const) for (const i of [-1, 0, 1]) {
        const make = c.how === 'sink' ? makes[i + 1] : makes[row]
        const x = mid + i * 3 - 1 + row
        c.shells.push({ x0: x, y0: y, x1: x + 1, y1: y + 1, make, room: o.id })
      }
      for (let y = c.y0; y <= c.y1; y++) for (let x = c.x0; x <= c.x1; x++) pit(area, y * area.w + x)
      settle(area, c)
      t.chasms.push(c)
      if (c.how === 'sleep') for (const y of [o.y1, o.y0]) for (const [i, make] of [[o.x0, makes[0]], [o.x1, makes[1]]]) t.buds.push({ site: put(area, 'Bud', i + 0.5, y + 0.5, { piece: 'bud', tall: 1.3, reach: 1.5, ex: i + (i < o.x ? 1.5 : -0.5), ey: y + 0.5 }), make, room: o.id, struck: -99 })
    })
    for (const b of t.buds) { b.site.prompt = () => 'Poke the bud'; b.site.act = sim => poke(d, sim, b) }
    for (const room of d.rooms) {
      if (room.role === 'trick') continue
      for (const [i, j] of [[room.x0, room.y0], [room.x1, room.y0], [room.x0, room.y1], [room.x1, room.y1], [room.x0 + 2, room.y0], [room.x1, room.y0 + 2]]) if (r() < 0.75) stand(d, area, room, r() < 0.45 ? 'egg' : r() < 0.6 ? 'comb' : 'spine', i, j, r)
    }
  },
  step(d, sim, dt) {
    const t = of(d), p = sim.player, c = t.chasms.find(o => within(o, p.x, p.y)), on = c && grounded(sim, p) && p.mood !== 'fallen' ? shellAt(c, p.x, p.y) : undefined
    for (const o of t.chasms) {
      const before = o.under.map((_, m) => gone(o, m))
      for (let m = 0; m < MAKES; m++) {
        if (o.how === 'sink') { const heavy = o === c && on?.make === m; if (heavy && o.under[m] === 0) sim.happenAt('settle', { x: p.x, y: p.y, region: d.land }); o.under[m] = Math.max(0, Math.min(1, o.under[m] + (heavy ? dt / BEARS : -dt / RISES))); o.down[m] = o.under[m] >= 1 || (o.down[m] && o.under[m] > 0.35) }
        else { const up = sim.time - o.woken[m] < AWAKE; o.under[m] = Math.max(0, Math.min(1, o.under[m] + (up ? -dt / 0.45 : dt / 0.9))); if (o === c && up && AWAKE - (sim.time - o.woken[m]) < 1.6 && every(sim, dt, 0.4)) sim.happenAt('yawn', { x: p.x, y: p.y, region: d.land }) }
      }
      if (o.under.some((_, m) => gone(o, m) !== before[m])) settle(sim.area, o)
    }
    // Whoever goes down comes up on the last bank they stood on, and not on a shell.
    if (!c && grounded(sim, p) && p.mood !== 'fallen') t.safe = { x: p.x, y: p.y }
    if (p.mood === 'fallen') { p.safeX = t.safe.x; p.safeY = t.safe.y }
    // They feel each other's bumps, and what one of them has seen the others in the room have too.
    for (const a of others(d, sim, null)) {
      const w = was.get(a) ?? { stun: 0, mood: a.mood }
      if (a.stun > w.stun + 0.05 && sim.time - t.felt > 0.3) {
        t.felt = sim.time
        for (const o of others(d, sim, a)) { o.stun = Math.max(o.stun, a.stun); sim.happen('ow', o) }
      }
      if (a.mood === 'chase' && w.mood !== 'chase') for (const o of others(d, sim, a)) if (o.mood === 'idle' && Math.hypot(o.x - a.x, o.y - a.y) < 9) { o.mood = 'chase'; o.timer = a.timer; sim.happen('chitter', o) }
      was.set(a, { stun: 0, mood: a.mood })
    }
    // And when there is one fewer of them, the rest have to sit down.
    const left = others(d, sim, null)
    if (left.length < t.many) for (const o of left) { o.stun = Math.max(o.stun, 2.2); sim.happen('ow', o) }
    t.many = left.length
    for (const a of left) was.get(a)!.stun = a.stun
  },
  struck(d, sim, touched) { for (const b of of(d).buds) if (sim.time - b.struck > 0.6 && touched(b.site.x, b.site.y)) poke(d, sim, b) },
  entered(d, sim) { of(d).many = 0; of(d).safe = { x: sim.player.x, y: sim.player.y }; for (const c of of(d).chasms) { c.woken.fill(-99); c.down.fill(false); c.under.fill(c.how === 'sink' ? 0 : 1); settle(sim.area, c) } },
}

/** A bud is poked, and all of its make wake up. */
export function poke(d: Deep, sim: Sim, b: Bud) {
  const t = of(d), c = t.chasms.find(o => o.room === b.room)!
  c.woken[b.make] = sim.time
  for (const o of t.buds) if (o.make === b.make) o.struck = sim.time
  sim.happenAt(`bud${b.make}`, { x: b.site.x, y: b.site.y, region: d.land })
}

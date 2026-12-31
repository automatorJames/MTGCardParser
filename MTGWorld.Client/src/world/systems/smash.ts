import { type Area, GROWTH, groundAt, Hurdle, type Prop, type PropType, tileAt, WATER, wetAt } from '../area.ts'
import { DAY } from '../day.ts'
import { COLD, layOut, LEAVES, OCCUPIED, SMASHABLE, type SmashKind, stand, type Thing } from '../marvels/things.ts'
import { prowls } from '../mobs.ts'
import { hash2 } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { crosses } from '../sim/blow.ts'
import { slashFrame, STEP, SURFACE, sweptTo } from '../sim/types.ts'
import type { System } from './system.ts'
import { touchesOn } from './touches.ts'

/** What the game's server says was in one of them: nothing mostly, or some coins, a button, a card, and once in a long while a rare as good as new. */
export interface Spill { what: 'nothing' | 'coins' | 'junk' | 'card' | 'splendid'; coins: number; card: string | null; name: string; says: string }
/** One that has just gone to pieces, by a number that only goes up; sunk is a barrel that found water. */
export interface Broken { n: number; at: number; kind: SmashKind; x: number; y: number; z: number; way: number; v: number; region: number; nth: number; sunk: boolean }
/** Grass that was cut: when, and what it is. */
export interface Mown { at: number; x: number; y: number; type: PropType; region: number }

export interface Smash extends System {
  things: Thing[]
  /** Those there are to see about the player. */
  near: Thing[]
  broken: Broken[]
  mown: Map<number, Mown>
  spills: { n: number; at: number; x: number; y: number; it: Spill }[]
  /** How many of each kind have been broken in all, and the last few of them. */
  count: Partial<Record<SmashKind, number>>
  lately: { kind: SmashKind; x: number; y: number; time: number }[]
  /** What was in the one that lay there, once that is known. */
  spill(sim: Sim, it: Spill, x: number, y: number): void
  /** Strikes one, for whoever does. */
  strike(sim: Sim, t: Thing, way: number): void
}
export const smashOn = (sim: Sim): Smash => sim.system<Smash>('smash')

/** How long cut grass stays short, and how long it takes to grow again. */
export const SHORT = 40, GROWS = 26
/** What can be cut, how wide to each side and how tall, as it is drawn (art/plants.ts). */
const SOFT: Partial<Record<PropType, readonly [number, number]>> = { wheat: [0.44, 0.95], tuft: [0.34, 0.4], reeds: [0.36, 0.8], heather: [0.44, 0.85], flowers: [0.34, 0.5] }
/** How far about the player they are seen to, and how far off one is out of sight and may be there again. */
const ABOUT = 26, AWAY = 30
/** How soon the same one can be struck again. */
const AGAIN = 0.22
const ROLLS = 8.5, RUNS = 3.4, TICKS = 4.6

/** Things to break with a blow, and grass to cut. A blow strikes what the slash is seen to touch, and nothing else about it is any different for that. */
export function smash(): Smash {
  let n = 0, wait = 0, soft = new Map<number, Prop>(), changes = -1, fell = false
  const chain: { t: Thing; left: number }[] = [], bumped = new Set<number>()
  const grass = (a: Area) => {
    if (changes === (a.changes?.length ?? 0) && soft.size) return
    changes = a.changes?.length ?? 0
    soft = new Map(a.props.filter(p => SOFT[p.type]).map(p => [tileAt(a, p.x, p.y), p]))
  }
  const height = (sim: Sim, x: number, y: number) => groundAt(sim.area, x, y) * STEP
  const free = (sim: Sim, x: number, y: number) => { const k = tileAt(sim.area, x, y); return !sim.area.blocked[k] && !sim.area.hurdle[k] }

  const breaks = (sim: Sim, t: Thing, sunk = false) => {
    const p = sim.player
    stand(sim.area, t, false)
    t.gone = sim.time
    t.going = null
    me.broken.push({ n: n++, at: sim.time, kind: t.kind, x: t.x, y: t.y, z: t.z, way: t.way, v: t.v, region: t.region, nth: t.nth, sunk })
    if (me.broken.length > 16) me.broken.shift()
    sim.happenAt(sunk ? 'glug' : `${t.kind}burst`, t, t.nth)
    me.count[t.kind] = (me.count[t.kind] ?? 0) + 1
    me.lately = [...me.lately.filter(o => o.kind !== t.kind), { kind: t.kind, x: t.x, y: t.y, time: sim.time }].slice(-5)
    if (sunk) return
    if (t.kind === 'puffball') {
      // One sets off the next, all round the ring, and whoever stands in it sneezes and forgets what they were about.
      const ring = me.things.filter(o => o.scene === t.scene && o.gone === null && o !== t && !chain.some(c => c.t === o)), next = ring.sort((a, b) => Math.hypot(a.x - t.x, a.y - t.y) - Math.hypot(b.x - t.x, b.y - t.y))[0]
      if (next) chain.push({ t: next, left: 0.13 })
      for (const a of sim.actors) if (a.traits && prowls(a.traits) && a.mood !== 'hidden' && Math.hypot(a.x - t.x, a.y - t.y) < 1.7) { a.stun = Math.max(a.stun, 1.2); a.numb = Math.max(a.numb, 6); sim.happen('atchoo', a) }
      if (ring.length) return
    }
    if (t.kind === 'hive') touchesOn(sim).swarm(sim, t.x, t.y)
    if (Math.hypot(t.x - p.x, t.y - p.y) < 18) sim.wants.push({ kind: 'ask', ask: 'smashed', with: { kind: t.kind, x: t.x, y: t.y } })
  }

  /** Off it rolls, the way it was struck, until something is in its way. */
  const roll = (sim: Sim, t: Thing, dt: number) => {
    const g = t.going!, a = sim.area, v = Math.hypot(g.vx, g.vy), on = Math.max(0, v - 1.7 * dt) / (v || 1)
    g.vx *= on; g.vy *= on
    const x = t.x + g.vx * dt, y = t.y + g.vy * dt, ahead = { x: x + (g.vx / v) * 0.26, y: y + (g.vy / v) * 0.26 }, k = tileAt(a, ahead.x, ahead.y), rise = height(sim, ahead.x, ahead.y) - height(sim, t.x, t.y) - t.z
    const other = me.near.find(o => o !== t && o.gone === null && o.kind !== 'hive' && Math.hypot(o.x - x, o.y - y) < SMASHABLE[o.kind].half + 0.34)
    if (other && !bumped.has(other.id)) { bumped.add(other.id); t.way = Math.atan2(g.vy, g.vx); me.strike(sim, other, t.way); g.vx *= 0.8; g.vy *= 0.8; if (SMASHABLE[other.kind].stands === 'solid') { breaks(sim, t); return } }
    if (wetAt(a, x, y) && t.z < SURFACE) { t.x = x; t.y = y; breaks(sim, t, true); return }
    if (rise > 0.1 || (a.blocked[k] && a.blocked[k] !== WATER && !(a.blocked[k] === GROWTH && Math.hypot(ahead.x - Math.floor(ahead.x) - 0.5, ahead.y - Math.floor(ahead.y) - 0.5) > 0.42)) || (a.hurdle[k] && a.hurdle[k] !== Hurdle.Pit && !other && t.z < 0.35)) { breaks(sim, t); return }
    for (const o of sim.actors) {
      if (!o.traits || o.mood === 'hidden' || o.mood === 'fallen' || o.traits.behavior === 'guard' || bumped.has(-o.id - 1) || Math.hypot(o.x - x, o.y - y) > 0.3 + 0.32 * o.size) continue
      bumped.add(-o.id - 1)
      const give = 1 - o.traits.poise
      if (give <= 0) { sim.happen('block', o); breaks(sim, t); return }
      o.kx = (g.vx / v) * (4 + give * 6); o.ky = (g.vy / v) * (4 + give * 6); o.stun = Math.max(o.stun, 0.6 + give)
      g.vx *= 0.8; g.vy *= 0.8
      sim.happen('hit', o)
    }
    const was = height(sim, t.x, t.y)
    t.x = x; t.y = y
    t.z += was - height(sim, x, y)
    if (t.z > 0 || g.vz > 0) { g.vz -= 20 * dt; t.z += g.vz * dt; if (t.z <= 0) { t.z = 0; const hard = -g.vz; g.vz = hard > 2 ? hard * 0.35 : 0; if (hard > 2) sim.happenAt('bump', t) } }
    g.far += v * dt
    if (Math.floor(g.far / 1.6) !== Math.floor((g.far - v * dt) / 1.6)) sim.happenAt('trundle', t, v)
    // Spent, it stays where it is, on its side, until somebody gives it another.
    if (v > 0.5) return
    t.going = null
    if (free(sim, t.x, t.y)) { t.lies = Math.atan2(g.vy, g.vx); stand(a, t, true) } else breaks(sim, t)
  }

  /** The egg has put out legs, and makes off as fast as its spring lets it. */
  const run = (sim: Sim, t: Thing, dt: number) => {
    const g = t.going!, p = sim.player
    if ((g.left -= dt) <= 0) { breaks(sim, t); return }
    let way = Math.atan2(g.vy, g.vx) + Math.sin(g.left * 7 + t.v * 9) * 2.2 * dt
    if (Math.hypot(t.x - p.x, t.y - p.y) < 2.2) way += Math.sin(Math.atan2(t.y - p.y, t.x - p.x) - way) * 5 * dt
    for (let i = 0; i < 12 && !(free(sim, t.x + Math.cos(way) * 0.5, t.y + Math.sin(way) * 0.5) && height(sim, t.x + Math.cos(way) * 0.5, t.y + Math.sin(way) * 0.5) === height(sim, t.x, t.y)); i++) way += i % 2 ? i * 0.35 : -i * 0.35
    const v = RUNS * Math.min(1, 0.25 + g.left / 2)
    g.vx = Math.cos(way) * v; g.vy = Math.sin(way) * v
    t.x += g.vx * dt; t.y += g.vy * dt
    if (Math.floor(g.far * 2) !== Math.floor((g.far += v * dt) * 2)) sim.happenAt('tock', t, g.left)
  }

  const me: Smash = {
    name: 'smash', things: [], near: [], broken: [], mown: new Map(), spills: [], count: {}, lately: [],
    begin(sim) {
      const gone = new Map(kept)
      me.things = layOut(sim.world, sim.reached)
      for (const t of me.things) { const at = gone.get(t.id); if (at !== undefined && sim.time - at < DAY) t.gone = at; else stand(sim.world, t, true) }
      me.near = me.things.filter(t => Math.hypot(t.x - sim.player.x, t.y - sim.player.y) < ABOUT)
    },
    strike(sim, t, way) {
      if (t.gone !== null || sim.time - t.hitAt < AGAIN) return
      const first = t.hits++ === 0, sort = SMASHABLE[t.kind], says = OCCUPIED[t.kind]
      t.hitAt = sim.time
      t.way = way
      if (says && t.lies === null && !t.going && hash2(t.id, sim.day, 71) < 0.09) {
        if (first) {
          // Somebody is in. It gets up, moves a step out of the way and sits down again.
          for (const off of [0, 0.8, -0.8, 1.6, -1.6]) { const x = t.x + Math.cos(way + off) * 1.05, y = t.y + Math.sin(way + off) * 1.05; if (free(sim, x, y) && height(sim, x, y) === height(sim, t.x, t.y)) { stand(sim.area, t, false); t.x = x; t.y = y; stand(sim.area, t, true); break } }
          sim.happenAt('occupied', t, Math.floor(t.v * says.length))
          return
        }
        touchesOn(sim).loose(sim, 'tenant', t.x, t.y, way)
        sim.happenAt('evicted', t, Math.floor(t.v * LEAVES.length))
        breaks(sim, t)
        return
      }
      if (t.kind === 'barrel') {
        bumped.clear()
        bumped.add(t.id)
        stand(sim.area, t, false)
        t.lies = null
        t.going = { vx: Math.cos(way) * ROLLS, vy: Math.sin(way) * ROLLS, vz: 1.6, far: t.going?.far ?? 0, left: 0 }
        sim.happenAt('rolls', t)
      } else if (t.kind === 'egg' && first) {
        stand(sim.area, t, false)
        t.going = { vx: Math.cos(way), vy: Math.sin(way), vz: 0, far: 0, left: TICKS }
        sim.happenAt('hatches', t)
      } else if (t.hits < sort.blows) {
        sim.happenAt(t.kind === 'chime' ? 'chime' : 'coldhands', t, t.kind === 'chime' ? t.nth : Math.floor(hash2(t.id, sim.day, 5) * COLD.length))
      } else breaks(sim, t)
    },
    /** What the slash is seen to touch, from its foot to its top. */
    struck(sim) {
      if (sim.area !== sim.world) return
      // One slash strikes a thing once, however long it is in it.
      const to = sweptTo(slashFrame(sim.sinceSwing)), p = sim.player, a = sim.area, since = sim.time - sim.sinceSwing - 0.001
      for (const t of me.near) {
        if (t.gone !== null || Math.abs(t.x - p.x) > 3 || Math.abs(t.y - p.y) > 3 || t.hitAt >= since) continue
        const { half, tall, off = 0 } = SMASHABLE[t.kind], big = t.kind === 'chime' ? 0.72 + t.nth * 0.16 : 1
        if (crosses(sim, { x: t.x, y: t.y, up: height(sim, t.x, t.y) + t.z + off, half: t.lies !== null || t.going ? half + 0.05 : half, tall: tall * big, deep: half + 0.3, low: off ? 0 : half * sim.slope * 0.8 }, to)) me.strike(sim, t, Math.hypot(t.x - p.x, t.y - p.y) > 0.1 ? Math.atan2(t.y - p.y, t.x - p.x) : sim.swungAt)
      }
      grass(a)
      for (let v = -2; v <= 2; v++) for (let u = -2; u <= 2; u++) {
        const k = tileAt(a, p.x + u, p.y + v), s = soft.get(k)
        if (!s || me.mown.has(k)) continue
        const [half, tall] = SOFT[s.type]!
        if (!crosses(sim, { x: s.x, y: s.y, up: height(sim, s.x, s.y), half, tall, deep: 0.5 }, to)) continue
        me.mown.set(k, { at: sim.time, x: s.x, y: s.y, type: s.type, region: s.region })
        sim.happenAt('mow', s)
        if (hash2(k, Math.floor(sim.time), 17) < 0.07) touchesOn(sim).loose(sim, 'cricket', s.x, s.y, Math.atan2(s.y - p.y, s.x - p.x))
      }
    },
    step(sim, dt) {
      if (sim.area !== sim.world) return
      const p = sim.player, a = sim.area
      if ((wait -= dt) < 0) {
        wait = 0.4
        for (const t of me.things) {
          if (Math.hypot(t.x - p.x, t.y - p.y) < AWAY || t.going) continue
          // Out of sight, and a day later, it is as it was; and one that was only pushed about finds its way home.
          const back = t.gone !== null ? sim.time - t.gone > DAY && (SMASHABLE[t.kind].stands === null || free(sim, t.hx, t.hy)) : t.hits > 0 && (SMASHABLE[t.kind].stands === null || (t.x === t.hx && t.y === t.hy) || free(sim, t.hx, t.hy))
          if (!back || Math.hypot(t.hx - p.x, t.hy - p.y) < AWAY) continue
          if (t.gone === null) stand(a, t, false)
          t.x = t.hx; t.y = t.hy; t.z = 0; t.gone = null; t.hits = 0; t.lies = null
          stand(a, t, true)
        }
        me.near = me.things.filter(t => Math.hypot(t.x - p.x, t.y - p.y) < ABOUT)
        for (const [k, m] of me.mown) if (sim.time - m.at > SHORT + GROWS + 1) me.mown.delete(k)
      }
      for (const c of chain) c.left -= dt
      for (const c of chain.filter(c => c.left <= 0)) { chain.splice(chain.indexOf(c), 1); if (c.t.gone === null) { c.t.way = 0; breaks(sim, c.t) } }
      const down = p.vz < -1 && p.z < 0.45
      for (const t of me.near) {
        if (t.gone !== null) continue
        if (t.going) { if (t.kind === 'egg') run(sim, t, dt); else roll(sim, t, dt); continue }
        const d = Math.hypot(t.x - p.x, t.y - p.y)
        // Whoever comes down on a pumpkin or a puffball goes through it, and a puffball minds a foot as well.
        if ((t.kind === 'pumpkin' || t.kind === 'puffball') && ((down && !fell && d < 0.45) || (t.kind === 'puffball' && d < 0.36 && p.z < 0.3))) { t.way = Math.atan2(p.vy, p.vx); breaks(sim, t); continue }
        // So does somebody who is thrown into it, or in too much of a hurry to look where they jump.
        if (t.kind === 'hive') continue
        for (const o of sim.actors) {
          if (!o.traits || Math.abs(o.x - t.x) > 1 || Math.abs(o.y - t.y) > 1 || o.mood === 'hidden') continue
          const thrown = Math.hypot(o.kx, o.ky), off = Math.hypot(o.x - t.x, o.y - t.y)
          if ((thrown > 2.2 && off < 0.42 + SMASHABLE[t.kind].half) || (o.mood === 'chase' && o.z > 0.05 && o.vz < 0 && off < 0.45)) { me.strike(sim, t, thrown > 2.2 ? Math.atan2(o.ky, o.kx) : Math.atan2(o.vy, o.vx)); break }
        }
      }
      fell = down
    },
    entered() { chain.length = 0; for (const t of me.things) if (t.going) { t.going = null; t.gone = -DAY } },
    spill(sim, it, x, y) {
      if (sim.area !== sim.world) return
      me.spills.push({ n: n++, at: sim.time, x, y, it })
      if (me.spills.length > 6) me.spills.shift()
      if (it.what !== 'nothing') sim.happenAt(it.what === 'junk' ? 'button-out' : it.what === 'coins' ? 'coins-out' : 'card-out', { x, y, region: sim.player.region }, it.coins)
      // Nothing to pay for, but not always nobody.
      else if (hash2(Math.floor(x * 7), Math.floor(sim.time), 23) < 0.16) touchesOn(sim).loose(sim, 'frog', x, y, hash2(Math.floor(y * 7), Math.floor(sim.time), 29) * 6.28)
    },
    save: () => ({ gone: me.things.filter(t => t.gone !== null && t.gone > 0).map(t => [t.id, Math.round(t.gone!)]), count: me.count, lately: me.lately }),
    load(_, saved) { const o = saved as { gone?: [number, number][]; count?: Smash['count']; lately?: Smash['lately'] }; kept = o.gone ?? []; me.count = o.count ?? {}; me.lately = o.lately ?? [] },
  }
  let kept: [number, number][] = []
  return me
}

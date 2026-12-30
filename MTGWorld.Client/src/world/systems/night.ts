import { Ground, Hurdle, tileAt } from '../area.ts'
import type { Sim } from '../sim.ts'
import { drive } from '../sim/body.ts'
import { hardnessAt } from '../sim/people.ts'
import { stroll } from '../sim/pursuit.ts'
import type { Actor } from '../sim/types.ts'
import { ROBBERS_CAST } from '../robbers/cast.ts'
import { answered, appear, knock, landing, type Loot, type Robbing, struck } from '../robbers/fight.ts'
import { FALLS, type FindKind, type NightFind, ODD } from '../robbers/finds.ts'
import { gateOf, openTown, TOLL } from '../robbers/gates.ts'
import { carriedHome } from '../robbers/inn.ts'
import type { System } from './system.ts'
import type { First } from './first.ts'
import type { Market } from './market.ts'

// The night, which is another game: nobody duels, the day's creatures are asleep, and robbers are about, who fight for what
// one carries (robbers/fight.ts). Hearts, who comes and when, what there is to be found, and what becomes of whoever has had
// enough. What is taken and what comes back is for the game's server to say (ui/asks/night.ts).

export const HEARTS = 5
/** From when to when robbers are about; and from when on evenings one is told of it. */
export const DUSK = 20.4, ENDS = 5.3, WARNS = 18.2
/** How near a town its lanterns reach, where no robber comes. One that is shut for the night has none (robbers/gates.ts). */
export const LIT = 9

export interface Word { who: string; text: string; a: Actor; x: number; y: number; left: number; long: number }

export interface Night extends System {
  hearts: number
  readonly most: number
  robbers: Robbing[]
  finds: NightFind[]
  /** What robbers have just said, one line to each of them. */
  words: Word[]
  /** How many nights there have been. */
  nights: number
  /** How long the player hasn't done anything. */
  idle: number
  /** Whether it is time for all of them to go home; and whether robbers are about at all. */
  over: boolean
  /** Whether the first evening's word of warning is to be shown, or has been. */
  letter: 'due' | 'shown' | 'read'
  /** The town where the player last slept. */
  inn: number | null
  /** Seconds left of being rooted to the spot, and where. */
  rooted: { left: number; x: number; y: number } | null
  /** Seconds since they went down for the last time, if they have. */
  faint: number | null
  /** The last heart lost, as a time, for whoever shows it. */
  stung: number
  safe(sim: Sim, x: number, y: number): boolean
  /** Whether it is a creature of the day, asleep. */
  sleeps(a: Actor): boolean
  say(a: Actor, text: string): void
  /** A robber's blow has touched the player. */
  touched(sim: Sim, r: Robbing): void
  /** What a robber got hold of, as the server says; null for nothing. */
  took(sim: Sim, id: number, loot: Loot | null): void
  /** A robber gives back what it has; is gone with it; is beaten. */
  back(sim: Sim, r: Robbing): void
  gone(sim: Sim, r: Robbing): void
  beaten(sim: Sim, r: Robbing): void
  /** Sends them all away, with whatever they have. */
  clear(sim: Sim): void
}

/** How hard each is, from 1 to 3. */
const TIER: Record<string, number> = { underwoods: 1, wick: 1, hush: 1, lapel: 1.4, dennis: 1.6, fingers: 1.8, crumpet: 2.2, overdue: 2.4, otherMoon: 2.6, dimity: 3 }
const MUTTERS = ['Five more minutes.', 'Mmf.', 'Is it Tuesday?', 'I pass the turn\u2026', 'No blocks\u2026', 'Not the left sock\u2026', 'Go home. It\u2019s night.']
const EVENINGS = ['It\u2019s getting dark. After dark there are robbers outside the towns.', 'Dusk. The creatures are going to sleep, and the robbers are getting up.', 'It is getting dark. You should be behind a gate soon.', 'Evening. The robbers will be out before long.']
/** What is to be heard in the wild at night, and how often each. */
const SOUNDS = ['owl', 'owl', 'twig', 'twig', 'gust', 'gust', 'howl', 'whisper']

export function night(): Night {
  let dark = false, next = 9, star = 9, odd = 11, flower = 3, sound = 4, scan = 0, ids = 0, last = '', told = -1, was = false
  const asleep = new Set<Actor>()

  /** What a creature of the day does at night. Struck, it turns over. */
  const doze = (sim: Sim, a: Actor, dt: number) => {
    a.numb = 1
    if (a.stun > 0) { a.stun -= dt; drive(sim, a, 0, 0, dt, 8); return }
    a.timer -= dt
    // Whoever is still up goes home first.
    if (a.mood !== 'hidden' && Math.hypot(a.hx - a.x, a.hy - a.y) > 1 && a.vain < 12) { a.vain += dt; a.mood = 'home'; a.tx = a.hx; a.ty = a.hy; stroll(sim, a, dt, 1.5); return }
    if (a.mood !== 'hidden') a.mood = 'idle'
    drive(sim, a, 0, 0, dt, 10)
  }
  const hush = (sim: Sim) => {
    for (const a of sim.mobs) {
      const b = a.traits?.behavior
      if ((b !== 'roam' && b !== 'ambush' && b !== 'flee') || a.mind || a.post || a.fled || (b === 'ambush' && a.mood === 'chase')) continue
      a.mind = doze
      a.vain = 0
      a.fedUp = false
      a.route = []
      asleep.add(a)
    }
  }
  const wake = (sim: Sim) => { for (const a of asleep) if (a.mind === doze) { a.mind = undefined; a.vain = 0; a.numb = Math.min(a.numb, 0); a.timer = sim.random() * 3 } asleep.clear() }

  /** A spot of open ground so far from the player, rather before them than behind, or null. */
  const spot = (sim: Sim, from: number, to: number, fits: (x: number, y: number) => boolean = () => true) => {
    const { w, h, blocked, hurdle, sites } = sim.world, p = sim.player, v = Math.hypot(p.vx, p.vy), ahead = v > 1 ? Math.atan2(p.vy, p.vx) : null
    for (let i = 0; i < 60; i++) {
      const way = ahead !== null && i < 30 ? ahead + (sim.random() - 0.5) * 2 : sim.random() * Math.PI * 2, far = from + sim.random() * (to - from), x = Math.floor(p.x + Math.cos(way) * far), y = Math.floor(p.y + Math.sin(way) * far), k = y * w + x
      if (x < 3 || y < 3 || x > w - 4 || y > h - 4 || blocked[k] || hurdle[k] !== Hurdle.None || !sim.reached[k] || me.safe(sim, x, y) || !fits(x, y)) continue
      if (sites.some(s => Math.hypot(s.x - x, s.y - y) < 3.5) || [1, -1, w, -w].some(d => blocked[k + d])) continue
      return { x: x + 0.5, y: y + 0.5 }
    }
    return null
  }
  const byRoad = (sim: Sim) => (x: number, y: number) => {
    const { w, ground } = sim.world
    if (ground[y * w + x] !== Ground.Natural) return false
    return [1, -1, w, -w].some(d => ground[y * w + x + d] === Ground.Road)
  }
  /** Who comes next: the further out and the more nights gone by, the harder; and never the same twice running. */
  const whom = (sim: Sim): string => {
    if (!me.nights && !last) return 'underwoods'
    const hard = Math.min(3, 0.8 + (hardnessAt(sim, sim.player.x, sim.player.y) - 1) * 0.4 + me.nights * 0.3), odds = ROBBERS_CAST.map(k => (k.key === last ? 0 : 0.3 ** Math.abs(TIER[k.key] - hard)))
    let t = sim.random() * odds.reduce((a, b) => a + b)
    return ROBBERS_CAST[Math.max(0, odds.findIndex(o => (t -= o) < 0))].key
  }
  const leaveOut = (sim: Sim, kind: FindKind, at: { x: number; y: number }, what = '') => { me.finds.push({ id: ++ids, kind, ...at, age: 0, what }); if (kind === 'star') sim.happen('starfall', sim.player) }

  /** Whatever was in a robber's hands when the page was last closed goes back where it belongs. */
  const returned = (sim: Sim) => { sim.wants.push({ kind: 'ask', ask: 'night-open' }) }

  const me: Night = {
    name: 'night', hearts: HEARTS, most: HEARTS, robbers: [], finds: [], words: [], nights: 0, idle: 0, over: true, letter: 'due', inn: null, rooted: null, faint: null, stung: -9,
    safe: (sim, x, y) => sim.world.sites.some(s => s.kind === 'town' && Math.hypot(s.x - x, s.y - y) < LIT && gateOf(sim, s) !== 'shut') || sim.system<Market>('market').lights(x, y),
    sleeps: a => a.mind === doze && a.mood !== 'home',
    say(a, text) {
      me.words = me.words.filter(o => o.a !== a)
      const long = 1.5 + text.length * 0.045
      me.words.push({ who: a.name, text, a, x: a.x, y: a.y, left: long, long })
    },
    touched(sim, r) {
      const p = sim.player
      me.hearts--
      me.stung = sim.time
      sim.shield = 1.8
      sim.freeze = 0.09
      sim.stop()
      sim.happen('ouch', p, r.move.heavy ? 2 : 1)
      knock(sim, r)
      if (r.move.roots) me.rooted = { left: r.move.roots, x: p.x, y: p.y }
      if (me.hearts <= 0) {
        me.rooted = null
        me.faint = 0
        // They are down, and don't flicker as one who has got off with it does.
        sim.shield = 0
        sim.happen('faint', p)
        if (sim.oof === null) knock(sim, { ...r, move: { ...r.move, heavy: true } })
        return
      }
      r.asked = true
      sim.wants.push({ kind: 'ask', ask: 'rob', with: { robber: r.a.id, key: r.kind.key, name: r.kind.name, takes: r.kind.steals } })
      sim.happen('snatch', r.a)
      me.say(r.a, r.kind.lines.snatch[Math.floor(sim.random() * r.kind.lines.snatch.length)])
    },
    took(sim, id, loot) {
      const r = me.robbers.find(o => o.a.id === id)
      if (!r?.asked) return
      r.asked = false
      r.loot = loot
      if (!loot) me.say(r.a, EMPTY[Math.floor(sim.random() * EMPTY.length)])
    },
    back(sim, r) { sim.wants.push({ kind: 'ask', ask: 'unrob', with: { robber: r.a.id } }); sim.happen('back', r.a) },
    gone(sim, r) {
      if (!r.asked && !r.loot) return
      sim.wants.push({ kind: 'ask', ask: 'robbed', with: { robber: r.a.id, name: r.kind.name } })
      sim.happen('gotaway', r.a)
    },
    beaten(sim, r) {
      sim.wants.push({ kind: 'ask', ask: 'spoils', with: { key: r.kind.key, name: r.kind.name, night: sim.day } })
      sim.happen('beaten', r.a)
      if (me.hearts < me.most && sim.random() < 0.5) leaveOut(sim, 'heart', { x: r.a.x, y: r.a.y })
      // A breather, and the longer the harder it was.
      next = Math.max(next, 6 + r.kind.hearts)
    },
    clear(sim) {
      for (const r of me.robbers) { me.gone(sim, r); const i = sim.mobs.indexOf(r.a); if (i >= 0) sim.mobs.splice(i, 1) }
      me.robbers = []
      me.words = []
    },
    step(sim, dt) {
      // The evening a new game begins with is no night yet: it isn't warned of, and there is nobody about.
      if (sim.system<First>('first').stage === 'home') return
      const p = sim.player, { hour } = sim, out = sim.area === sim.world
      me.idle = Math.hypot(sim.course.x, sim.course.y) > 0.05 || sim.sinceSwing < 0.2 || sim.sinceReach < 0.2 || sim.path.length ? 0 : me.idle + dt
      for (const o of me.words) { o.left -= dt; if (o.a.traits && sim.actors.includes(o.a)) { o.x = o.a.x; o.y = o.a.y } }
      me.words = me.words.filter(o => o.left > 0)
      me.robbers = me.robbers.filter(r => sim.mobs.includes(r.a))
      const now = hour >= DUSK || hour < ENDS
      if (now !== dark) { dark = now; if (now) { next = me.nights ? 5 : 8; returned(sim) } else wake(sim) }
      me.over = !now
      // Nobody sees the evening from under the ground: whoever comes up in time is told of it then.
      if (hour >= WARNS && hour < DUSK && told !== sim.day && !sim.area.deep) { told = sim.day; if (me.letter === 'due') me.letter = 'shown'; else { const o = openTown(sim, p); sim.notice = `${EVENINGS[Math.floor(sim.random() * EVENINGS.length)]}${out && o ? ` ${o.town.name}, ${o.way} of here, lets people in at night${o.gate === 'toll' ? ` for ${TOLL} coins` : ''}.` : ''}` } }
      if (me.faint !== null) {
        if ((me.faint += dt) > 1.5) {
          me.faint = null
          sim.oof = null
          const inn = carriedHome(sim)
          sim.wants.push({ kind: 'ask', ask: 'woke', with: { town: inn.name } })
        } else if (me.faint > 0.5) sim.oof = 0.6
        return
      }
      if (me.rooted) {
        if ((me.rooted.left -= dt) <= 0) me.rooted = null
        else { p.x = me.rooted.x; p.y = me.rooted.y; p.vx = p.vy = 0; if (sim.path.length) sim.stop() }
      }
      if (!out) return
      if (now && (scan -= dt) < 0) { scan = 1.5; hush(sim) }
      look(sim, dt)
      if (!now || sim.encounter) return
      if ((sound -= dt) < 0) {
        sound = 5 + sim.random() * 7
        const way = sim.random() * Math.PI * 2, x = p.x + Math.cos(way) * 6, y = p.y + Math.sin(way) * 5, { w, h, region } = sim.world
        if (!sim.system<Market>('market').lights(p.x, p.y)) sim.happenAt(SOUNDS[Math.floor(sim.random() * SOUNDS.length)], { x, y, region: region[tileAt(sim.world, Math.max(0, Math.min(w - 1, x)), Math.max(0, Math.min(h - 1, y)))] })
      }
      if (sim.banished) return
      // Nobody comes for someone who isn't there, nor into the light.
      if (me.idle > 3 || me.safe(sim, p.x, p.y)) return
      star -= dt; odd -= dt; flower -= dt
      if (star < 0) { star = 22 + sim.random() * 16; const at = spot(sim, 7, 10); if (at) leaveOut(sim, 'star', at) }
      if (odd < 0) { odd = 26 + sim.random() * 20; const at = spot(sim, 9, 13); if (at) leaveOut(sim, 'odd', at, ODD[Math.floor(sim.random() * ODD.length)].what) }
      if (flower < 0) { flower = 7 + sim.random() * 5; const at = me.finds.filter(f => f.kind === 'flower').length < 4 && spot(sim, 9, 14, (x, y) => sim.world.ground[y * sim.world.w + x] === Ground.Natural); if (at) leaveOut(sim, 'flower', at) }
      const about = me.robbers.filter(r => r.doing !== 'thief' && r.doing !== 'leave').length, most = Math.min(3, 1 + (me.nights >= 1 ? 1 : 0) + (me.nights >= 4 ? 1 : 0))
      if ((next -= dt) > 0 || about >= most || me.robbers.length > 3) return
      const key = whom(sim), at = spot(sim, 10.5, 13.5, key === 'dennis' ? byRoad(sim) : undefined)
      next = at ? 9 + sim.random() * 8 : 1
      if (!at) return
      last = key
      const r = appear(sim, me, key, at.x, at.y)
      if (r.doing !== 'lurk') coming.add(r)
    },
    happened(sim, h) {
      if (h.kind === 'jump' && h.actor === sim.player) me.idle = 0
      if (h.kind === 'swing' && h.actor === sim.player && sim.sinceFirst === 0) {
        const r = me.robbers.find(o => landing(sim, o))
        if (!r) return
        sim.player.facing = sim.swungAt = Math.atan2(r.a.y - sim.player.y, r.a.x - sim.player.x)
        answered(sim, me, r)
      } else if (h.kind === 'hit') {
        const r = me.robbers.find(o => o.a === h.actor)
        if (r) struck(sim, me, r)
        else if (h.actor.mind === doze) me.say(h.actor, MUTTERS[Math.floor(sim.random() * MUTTERS.length)])
      }
    },
    // Whoever goes in somewhere has got away from them, though not from the one who has something.
    entered(sim, area) { if (area !== sim.world) { me.clear(sim); me.finds = [] } },
    dawn() { me.nights++; me.hearts = me.most; me.finds = me.finds.filter(f => f.kind === 'odd') },
    save: () => ({ hearts: me.hearts, nights: me.nights, letter: me.letter === 'due' ? 'due' : 'read', inn: me.inn, owed: me.robbers.some(r => r.asked || r.loot) }),
    load(_, saved) { const { owed, ...rest } = saved as { owed?: boolean }; Object.assign(me, rest); if (owed) was = true },
    begin(sim) { if (was) returned(sim) },
  }

  /** Those who have yet to say something: they do as soon as they are near enough to be seen saying it. */
  const coming = new Set<Robbing>()
  const look = (sim: Sim, dt: number) => {
    const p = sim.player
    for (const r of coming) {
      if (!me.robbers.includes(r) || r.doing !== 'stalk') { coming.delete(r); continue }
      if (Math.hypot(r.a.x - p.x, r.a.y - p.y) > 6.5) continue
      coming.delete(r)
      r.doing = 'spot'
      r.t = 0
      sim.happen('notice', r.a)
      me.say(r.a, r.kind.lines.spot[Math.floor(sim.random() * 3)])
    }
    for (const f of me.finds) f.age += dt
    me.finds = me.finds.filter(f => {
      const d = Math.hypot(f.x - p.x, f.y - p.y)
      if (d > 26 || f.age > 100 || (f.kind === 'heart' && f.age > 14)) return false
      if (f.kind === 'star' && f.age - dt < FALLS && f.age >= FALLS) sim.happenAt('starland', { x: f.x, y: f.y, region: sim.world.region[tileAt(sim.world, f.x, f.y)] })
      if (d > 0.75 || (f.kind === 'star' && f.age < FALLS) || (f.kind === 'heart' && f.age < 0.6) || p.z > 0.9 || sim.oof !== null) return true
      sim.happen(`found-${f.kind}`, p)
      if ((f.kind === 'heart' || f.kind === 'flower') && me.hearts < me.most) me.hearts++
      else if (f.kind !== 'heart') sim.wants.push({ kind: 'ask', ask: 'night-find', with: { kind: f.kind, night: sim.day } })
      if (f.kind === 'odd') sim.notice = f.what
      return false
    })
  }
  return me
}

const EMPTY = ['You have nothing to steal? NOTHING? I am so sorry for you.', 'I looked in all your pockets. They are empty. I feel dreadful.', 'You have nothing worth stealing. I will tell the other robbers to leave you be.']

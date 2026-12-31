import { Green, type Site } from '../area.ts'
import type { Sim } from '../sim.ts'
import { grounded } from '../sim/body.ts'
import { swing } from '../sim/blow.ts'
import { lookAt, say } from '../sim/places.ts'
import { type Deep, freeLink, type Kind, type Link, onward, put, shutLink, stand } from './deep.ts'

// The green root cellar, whose doors were trees and are asleep. Each sleeps in its own way. One yawns, and while it does one can
// run in at its mouth. One sleeps like a log, and has to be knocked up. And one sleeps so lightly that it only lets go when it is
// quite, quite sure that it is alone. What they mumble says which is which, and so does how they look. The turnips look on, and duck.

export type Temper = 'yawner' | 'log' | 'light'
export interface Door {
  link: Link
  site: Site
  temper: Temper
  /** How far its mouth is open, from 0 to 1. */
  gape: number
  /** Where it is in its yawning, in seconds, and for how long it is cross yet. */
  t: number
  cross: number
  knocks: number
  struck: number
  /** For how long it has been quiet about it. */
  calm: number
  /** It has let go for good. */
  up: boolean
}
export interface Sleepers { doors: Door[]; turnips: { x: number; y: number; v: number }[] }
const of = (d: Deep) => d.trick as Sleepers

/** A yawner's round: asleep, an intake of breath, and its mouth open from and until. */
export const YAWN = { round: 6, from: 3.4, until: 5.4 }
export const QUIET = 2.6
const KNOCKS = 3

const MUMBLE: Record<Temper, string[]> = {
  yawner: ['\u201cMmf\u2026 so tired\u2026 any moment now\u2026 aaah\u2026\u201d', 'It smacks its lips. It was about to yawn, and will be again.', '\u201c\u2026not a DOOR, a tree\u2026 aaah\u2026\u201d'],
  log: ['It is sleeping like a log. In fairness, it is one.'],
  light: ['One eye was open just now. You are sure of it.', '\u201cWho is there? Stand still. I can hear you standing.\u201d', '\u201c\u2026if they would only keep quiet a moment, I might drop off\u2026\u201d'],
}
const NAME: Record<Temper, string> = { yawner: 'Yawning Door', log: 'Sleeping Door', light: 'Wary Door' }

function knock(sim: Sim, o: Door) {
  if (o.up || sim.time - o.struck < 0.42) return
  if (sim.time - o.struck > 4) o.knocks = 0
  o.struck = sim.time
  o.calm = 0
  sim.happenAt('rap', o.site)
  if (o.temper === 'log') {
    if (++o.knocks < KNOCKS) { say(sim, o.site, ['\u201cMf?\u201d', '\u201cNobody home\u2026\u201d'][o.knocks - 1] ?? '\u201cZzz\u2026\u201d'); return }
    wake(sim, o, '\u201cWHAT? What is it? Is it spring? It is NOT spring. Oh, go on, then.\u201d')
  } else {
    // Those two only shut the tighter for it.
    if (o.temper === 'yawner' && o.gape < 0.4) { o.cross = 3; o.t = 0 }
    say(sim, o.site, o.temper === 'yawner' ? '\u201cMmMMf. Rude.\u201d It has clamped its mouth shut.' : '\u201cAHA. I KNEW there was somebody.\u201d')
  }
}
/** What is to be read at one that has let go for good. */
const AWAKE = ['It leans into your hand. It is open now, and stays open.']
function wake(sim: Sim, o: Door, says: string) { o.up = true; o.site.lines = AWAKE; say(sim, o.site, says); freeLink(sim.area, o.link); sim.happenAt('unbar', o.site) }

export const cellar: Kind = {
  name: 'cellar', land: Green, title: 'a root cellar, asleep', rumor: 'The doors down here are alive. One yawns wide enough to slip through, one has to be knocked awake, and one opens only when you stand quite still.',
  boss: {
    name: 'Grandfather Turnip', look: 'grandfatherTurnip', life: 40, size: 1.35, girth: [0.95, 0.9, 1.9],
    about: 'Grandfather Turnip, who was put down here one autumn to keep, and has kept.',
    hail: 'In my day we came up in the spring, like decent vegetables. What is your excuse?', beaten: 'Uprooted, at my age. Well, well. Pass me my hat. It is the green one. It is growing out of my head.',
  },
  build(d, area, r) {
    const t: Sleepers = { doors: [], turnips: [] }
    d.trick = t
    const tempers: Temper[] = ['yawner', 'log', 'light', 'yawner', 'log'], sides = d.links.filter(l => d.rooms[l.to].role === 'side')
    const doors = [...d.rooms.filter(o => o.role === 'trick').map(o => onward(d, o)!), d.links.find(l => d.rooms[l.to].role === 'boss')!, ...sides].filter((l, i, all) => all.indexOf(l) === i)
    doors.forEach((link, i) => {
      const temper = d.rooms[link.to].role === 'side' && i === doors.indexOf(sides[0]) ? 'light' : tempers[i % 5]
      const site = put(area, NAME[temper], link.x, link.y, { piece: 'door', reach: 2.1, tall: 2.5, lines: MUMBLE[temper] }, false)
      const o: Door = { link, site, temper, gape: 0, t: r() * 2, cross: 0, knocks: 0, struck: -9, calm: 0, up: false }
      site.prompt = () => (o.up ? 'Pat the door' : temper === 'log' ? 'Knock on the door' : 'Listen at the door')
      // The button that reads and opens things strikes as well, so what only a blow is any use on is struck by it, and isn't only listened to.
      if (temper === 'log') site.act = sim => { if (o.up) { lookAt(sim, site); return } knock(sim, o); swing(sim, Math.atan2(link.y - sim.player.y, link.x - sim.player.x)) }
      if (link.ns) { site.ex = link.x; site.ey = link.y + 1.4 } else { site.ex = link.x + (d.rooms[link.from].x < link.x ? -1.4 : 1.4); site.ey = link.y }
      shutLink(area, link)
      t.doors.push(o)
    })
    for (const room of d.rooms) {
      for (const [i, j] of [[room.x0, room.y0], [room.x1, room.y0], [room.x0, room.y1], [room.x1, room.y1], [room.x0 + 2, room.y0], [room.x1 - 2, room.y0], [room.x0, room.y0 + 3]]) if (r() < 0.8) stand(d, area, room, r() < 0.4 ? 'barrel' : r() < 0.4 ? 'sacks' : 'toadstool', i, j, r)
      for (let n = 0, tries = 0; n < (room.role === 'boss' ? 9 : 5) && tries < 60; tries++) {
        const x = room.x0 + 0.6 + r() * (room.x1 - room.x0 - 0.2), y = room.y0 + 0.8 + r() * (room.y1 - room.y0 - 0.6)
        if (area.blocked[Math.floor(y) * area.w + Math.floor(x)] || t.turnips.some(o => Math.hypot(o.x - x, o.y - y) < 0.9) || Math.hypot(x - d.boss[0], y - d.boss[1]) < 1.6) continue
        t.turnips.push({ x, y, v: r() }); n++
      }
    }
  },
  step(d, sim, dt) {
    const p = sim.player, loud = Math.hypot(p.vx, p.vy) > 0.3 || !grounded(sim, p) || sim.sinceSwing < 0.4
    for (const o of of(d).doors) {
      const far = Math.hypot(o.link.x - p.x, o.link.y - p.y), inside = Math.abs(o.link.ns ? p.y - o.link.y : p.x - o.link.x) < 0.85 && Math.abs(o.link.ns ? p.x - o.link.x : p.y - o.link.y) < 1.6
      let want = o.up ? 1 : 0
      if (!o.up && o.temper === 'yawner') {
        o.cross = Math.max(0, o.cross - dt)
        const was = o.t
        if (o.cross <= 0) o.t = (o.t + dt) % YAWN.round
        if (was < YAWN.from - 0.7 && o.t >= YAWN.from - 0.7 && far < 12) sim.happenAt('yawn', o.site)
        want = o.t > YAWN.from && o.t < YAWN.until ? 1 : 0
        if (o.link.open && inside) want = 1
      }
      if (!o.up && o.temper === 'light') {
        o.calm = far < 6 && !loud ? o.calm + dt : 0
        want = Math.min(0.5, (o.calm / QUIET) * 0.5)
        if (o.calm > QUIET) wake(sim, o, '\u201c\u2026gone. Good\u2026\u201d Its jaw drops, and it begins to snore.')
      }
      o.gape += Math.max(-dt * 3.4, Math.min(dt * 3.4, want - o.gape))
      if (o.up) continue
      const open = o.gape > 0.6
      if (open !== o.link.open && (open || !inside)) { if (open) freeLink(sim.area, o.link); else { shutLink(sim.area, o.link); if (far < 9) sim.happenAt('gulp', o.site) } }
    }
  },
  struck(d, sim, touched) { for (const o of of(d).doors) if (o.link.tiles.some((_, i) => touched(o.link.x + (o.link.ns ? i - 1 : 0), o.link.y + (o.link.ns ? 0 : i - 1)))) knock(sim, o) },
  save: d => of(d).doors.map(o => o.up),
  load(d, area, saved) { of(d).doors.forEach((o, i) => { if ((saved as boolean[])[i]) { o.up = true; o.gape = 1; o.site.lines = AWAKE; freeLink(area, o.link) } }) },
}

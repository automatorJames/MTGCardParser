import { type Site, White } from '../area.ts'
import type { Sim } from '../sim.ts'
import { say } from '../sim/places.ts'
import { type Deep, every, type Kind, type Link, onward, openLink, put, type Room, shutLink, stand, within } from './deep.ts'

// The white crypt, where the bells are. A small clockwork cantor strikes up a phrase, and whoever rings it back to him on the
// big bells has the next door opened for them. Every note goes out over the floor as a ring of light, and the saints in the
// walls, who have had nothing to do for a long while, lift their halos to it as it goes by.

export interface Bell { site: Site; room: number; note: number; rung: number; swing: number }
export interface Cantor {
  site: Site
  room: number
  link: Link
  phrase: number[]
  /** How much of it has been rung back, what is being struck now, or -1, and how long until the next. */
  got: number
  playing: number
  left: number
  /** How many times it has been heard. */
  heard: number
}
export interface Wave { x: number; y: number; t: number; note: number }
export interface Bells { bells: Bell[]; cantors: Cantor[]; waves: Wave[] }

/** How fast a wave goes, in tiles a second, and how long it lasts. */
export const WAVE = { pace: 7, time: 2 }
const APART = 0.62
const NAMES = ['Little Toll', 'Plain Mary', 'Old Gabriel', 'The Dumb Waiter', 'Great Bertha']
const of = (d: Deep) => d.trick as Bells

function ring(d: Deep, sim: Sim, b: Bell) {
  b.rung = sim.time
  of(d).waves.push({ x: b.site.x, y: b.site.y, t: 0, note: b.note })
  sim.happenAt(`bell${b.note}`, b.site)
}

/** The player rings a bell: the right one of the phrase, or not. */
function answer(d: Deep, sim: Sim, b: Bell) {
  if (sim.time - b.rung < 0.35) return
  ring(d, sim, b)
  const c = of(d).cantors.find(o => o.room === b.room)
  if (!c || c.link.open || c.playing >= 0) return
  if (c.phrase[c.got] !== b.note) {
    const near = c.got > 0
    c.got = 0
    c.playing = -1
    c.left = 1.1
    sim.happenAt('thunk', c.site)
    say(sim, c.site, near ? 'No, no, no. From the top. Listen.' : c.heard < 2 ? 'Listen first. Then ring.' : 'That was the wrong tune. A lovely one, though. Listen again.')
    c.heard = Math.max(c.heard, 1)
    c.playing = -2
    return
  }
  if (++c.got < c.phrase.length) return
  for (const o of of(d).bells) if (o.room === b.room) o.rung = sim.time + 0.12 * o.note
  sim.happenAt('peal', c.site)
  say(sim, c.site, 'Oh! Oh, that was it. Two hundred years, and somebody was LISTENING.')
  openLink(sim, c.link)
}

function begin(c: Cantor) { c.playing = 0; c.left = 0.4; c.got = 0 }

export const crypt: Kind = {
  name: 'crypt', land: White, title: 'a crypt of bells', rumor: 'The bells play you a tune. Ring the same bells back, in the same order.',
  boss: {
    name: 'Big Agnes', look: 'bigAgnes', life: 34, size: 1.25, girth: [0.8, 0.7, 2.1],
    about: 'Big Agnes, a bell so large that nobody has ever dared to ring her. She would like somebody to dare.',
    hail: 'I have been hanging about for you. Forgive me. I have had four hundred years to think of that.', beaten: 'Dong. Oh, so THAT is what it feels like.',
  },
  build(d, area, r) {
    const t: Bells = { bells: [], cantors: [], waves: [] }
    d.trick = t
    let nth = 0
    for (const room of d.rooms.filter(o => o.role === 'trick')) {
      const link = onward(d, room)!, many = Math.min(5, 3 + nth + (d.depth > 3 ? 1 : 0))
      shutLink(area, link)
      const spots = places(room, many)
      spots.forEach(([x, y], n) => {
        const note = Math.round((n * 4) / Math.max(1, many - 1))
        const site = put(area, NAMES[note], x, y, { piece: 'bell', reach: 1.7, tall: 2.2 })
        const b: Bell = { site, room: room.id, note, rung: -9, swing: 0 }
        site.prompt = 'Ring the bell'
        site.act = sim => answer(d, sim, b)
        t.bells.push(b)
      })
      const site = put(area, 'The Cantor', Math.floor(room.x) + 2.5, Math.floor(room.y) + 2.5, { piece: 'cantor', reach: 1.5, tall: 1.5 })
      const notes = t.bells.filter(b => b.room === room.id).map(b => b.note), phrase: number[] = []
      while (phrase.length < many) { const n = notes[Math.floor(r() * notes.length)]; if (phrase.at(-1) !== n) phrase.push(n) }
      const c: Cantor = { site, room: room.id, link, phrase, got: 0, playing: -1, left: 0, heard: 0 }
      site.prompt = () => (link.open ? undefined : 'Hear it again')
      site.act = (sim, s) => { if (link.open) say(sim, s, 'Ring what you like now. They like the company.'); else if (c.playing < 0) begin(c) }
      t.cantors.push(c)
      nth++
    }
    // The rest hang about in twos, for the pleasure of it, among candles and coffins.
    for (const room of d.rooms) {
      if (room.role === 'trick') continue
      for (const [i, j] of [[room.x0 + 1, room.y0 + 1], [room.x1 - 1, room.y0 + 1], [room.x0 + 1, room.y1 - 1], [room.x1 - 1, room.y1 - 1]]) stand(d, area, room, room.role === 'side' || room.role === 'boss' ? 'candles' : r() < 0.55 ? 'coffin' : 'candles', i, j, r)
    }
  },
  step(d, sim, dt) {
    const t = of(d), p = sim.player
    for (const w of t.waves) w.t += dt
    if (t.waves[0]?.t > WAVE.time) t.waves.shift()
    for (const c of t.cantors) {
      if (c.link.open) continue
      const here = within(d.rooms[c.room], p.x, p.y)
      if (!here) { if (c.playing >= 0) c.playing = -1; continue }
      // He begins of his own accord when somebody comes in, and again when they have it wrong, or have stood there long enough.
      if (c.playing === -1 && c.heard === 0) { say(sim, c.site, 'Ahem. After me.'); c.heard = 1; c.playing = -2; c.left = 1 }
      if (c.playing === -2) { if ((c.left -= dt) <= 0) begin(c); continue }
      if (c.playing < 0 || (c.left -= dt) > 0) continue
      ring(d, sim, t.bells.find(b => b.room === c.room && b.note === c.phrase[c.playing])!)
      c.left = APART
      if (++c.playing >= c.phrase.length) { c.playing = -1; c.heard++ }
    }
    if (every(sim, dt, 11, 3)) { const b = d.rooms.at(-1); if (b && !within(b, p.x, p.y, 20)) return; if (sim.actors.some(a => a.look === 'bigAgnes')) { t.waves.push({ x: d.boss[0], y: d.boss[1], t: 0, note: 5 }); sim.happenAt('bell5', { x: d.boss[0], y: d.boss[1], region: sim.regionHere }) } }
  },
  struck(d, sim, touched) { for (const b of of(d).bells) if (touched(b.site.x, b.site.y)) answer(d, sim, b) },
}

/** Where so many bells hang in a room: along its north wall, either side of the way on, and then down its sides. */
function places(room: Room, many: number): [number, number][] {
  const mx = Math.floor(room.x), north = room.y0 + 1.5, all: [number, number][] = [[mx - 2.5, north], [mx + 3.5, north], [room.x0 + 1.5, north + 2.5], [room.x1 - 0.5, north + 2.5], [room.x0 + 1.5, room.y1 - 0.5]]
  // From west to east, so that the low ones are to one side and the high ones to the other.
  return all.slice(0, many).sort((a, b) => a[0] - b[0] || b[1] - a[1])
}

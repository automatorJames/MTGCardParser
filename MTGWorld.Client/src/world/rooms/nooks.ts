import { isNight } from '../day.ts'
import { nooksOn } from '../systems/nooks.ts'
import { other, soulsIn, type Soul, tiesOf } from '../talk/who.ts'
import { townBy } from '../nooks/stories.ts'
import { furnished, type Furniture } from './plan.ts'
import type { Sim } from '../sim.ts'
import type { Site } from '../area.ts'
import { lookAt, say } from '../sim/places.ts'

// The three nooks one can go into (world/nooks): a pool that the moon sleeps in by day, a grotto with glowworms, and the
// house in the oak where whatever is lost is kept until it is asked for.

/** The pool: the moon lies in it for as long as the sun is up. */
const pool: Furniture[] = [
  { piece: 'moonpool', at: [6.5, 4.6], on: [5, 4, 7, 5], use: { name: 'The Pool', from: [6.5, 6.6], reach: 2.7, tall: 1.2, lines: [], prompt: sim => (isNight(sim.hour) ? 'Look into the pool' : 'Touch the moon'), act(sim, s) {
    const n = sim.told.get(s) ?? 0, night = isNight(sim.hour)
    sim.told.set(s, n + 1)
    sim.happenAt(night ? 'plop' : 'moontouch', s)
    const lines = night ? ['Nothing but stars, and a dent where something round has been lying.', 'It is out. It goes to work at eight in the evening.'] : ['It is cold, and smooth, and it turns over in its sleep.', 'So this is where it goes.', 'It is a little smaller than yesterday, or a little larger. It would rather you didn\u2019t say which.']
    say(sim, s, lines[n % lines.length])
  } } },
  { piece: 'moonchair', at: [2.5, 3.4], on: [2, 3, 2, 3], use: { name: 'Bedside Table', from: [3.4, 3.8], reach: 1.4, tall: 1.2, lines: ['A pair of slippers, silver, one of them larger than the other. It depends on the week.', 'A glass of water, full to the brim. It rises and falls by itself.', 'An alarm clock, set for eight in the evening.'] } },
  { piece: 'loosestone', at: [10.5, 6.4], on: [10, 6, 10, 6], use: { name: 'Loose Stone', from: [9.6, 6.6], reach: 1.35, tall: 0.9, lines: ['It rocks, and there is nothing under it any more.'], prompt: sim => (nooksOn(sim).taken.has('nook/moonpool') ? 'Look at the loose stone' : 'Lift the loose stone'), act: (sim, s) => open(sim, 'nook/moonpool', s) } },
]
const open = (sim: Sim, id: string, s: Site) => { if (nooksOn(sim).taken.has(id)) lookAt(sim, s); else nooksOn(sim).take(sim, id, s) }
export const moonpool = furnished({ name: 'nook moonpool', size: [13, 10], furniture: pool, title: () => 'Where the Moon Sleeps', lamps: [{ x: 6.5, y: 4.9, up: 1.5, color: 0xb8d4ff, strong: 15, far: 10 }] })

/** The grotto: its worms go out when anybody moves, and light up one by one for whoever keeps still, and then they point. */
export const LIT = 3.2
let still = { of: null as Sim | null, x: 0, y: 0, from: 0 }
/** For how many seconds of the world whoever is in there has kept still. */
export function stillness(sim: Sim): number {
  const p = sim.player
  if (still.of !== sim || Math.hypot(p.x - still.x, p.y - still.y) > 0.12 || p.z > 0.05) still = { of: sim, x: p.x, y: p.y, from: sim.time }
  return sim.time - still.from
}
const cave: Furniture[] = [
  { piece: 'grottopool', at: [3.4, 3.6], on: [2, 3, 4, 4], use: { name: 'Still Water', from: [4.6, 5.4], reach: 1.9, tall: 0.9, lines: ['It is so still that the ceiling is in it. When you breathe out, a few of the lights go out.', 'A blind fish comes up, listens to you, and goes down to tell the others.'] } },
  { piece: 'glowwall', at: [9.4, 1.5], on: [8, 1, 10, 1], use: { name: 'The Wall', from: [9.4, 2.6], reach: 1.7, tall: 1.9, lines: ['There was something behind the third stone. There is a very small bed there now.'], prompt: sim => (nooksOn(sim).taken.has('nook/grotto') ? 'Look at the wall' : stillness(sim) > LIT ? 'Press the stone they point at' : 'Feel along the wall'), act(sim, s) {
    if (nooksOn(sim).taken.has('nook/grotto')) lookAt(sim, s)
    else if (stillness(sim) > LIT) { sim.happenAt('stoneslide', s); nooksOn(sim).take(sim, 'nook/grotto', s) }
    else say(sim, s, 'Stone upon stone, and one of them must be the one. The worms would know, if you kept still for a bit.')
  } } },
  { piece: 'mudbath', at: [10.6, 5.4], on: [10, 5, 11, 5], use: { name: 'Something Asleep', verb: 'Look at', from: [9.6, 6.2], reach: 1.7, tall: 1.2, lines: ['A very small dragon, or a very large newt. It is smiling.', 'Its nose lets out one ring of smoke. It is having the dream about sheep.', 'By its tail, in small letters: DO NOT WAKE UNTIL SCOURGE.'] } },
]
export const grotto = furnished({ name: 'nook grotto', size: [13, 9], furniture: cave, title: () => 'Behind the Curtain', lamps: [{ x: 3.4, y: 3.8, up: 1.2, color: 0x7fe6e0, strong: 7, far: 7 }, { x: 10.6, y: 5.8, up: 1.1, color: 0xff9a50, strong: 5, far: 5 }] })

const LOST: ((who: Soul) => string)[] = [
  w => `\u201cOne left boot, ${w.first}\u2019s, ${w.town.name}. Has bought two new pairs since, both right.\u201d`,
  w => `\u201cA good opening hand. ${w.name}, ${w.town.name}. Let go by mistake.\u201d`,
  w => `\u201cThe thread of a story. Belongs to ${w.name} of ${w.town.name}, who is still telling it.\u201d`,
  w => `\u201cA wager. ${w.first}, ${w.town.name}. Not to be given back unless asked for nicely.\u201d`,
  w => `\u201cCount. ${w.first} of ${w.town.name} had got to four hundred and six.\u201d`,
  w => `\u201cAn umbrella, ${w.first}\u2019s, ${w.town.name}. Left here to be found; it was the wrong umbrella.\u201d`,
]
/** What is on a shelf in there: things that belong to people of the towns about. */
function lost(sim: Sim, at: Site, from: number): string[] {
  const door = sim.trail[0]?.by ?? at, town = townBy(sim.world, door), near = town ? soulsIn(sim.world, town.id) : [], all = near.flatMap(s => [s, ...tiesOf(sim.world, s.id).map(t => other(t, s))]).filter(s => !s.child)
  return all.length ? [0, 1, 2].map(i => LOST[(from * 3 + i) % LOST.length](all[(from * 17 + i * 11) % all.length])) : ['\u201cA town, whole. Nobody has asked.\u201d']
}
const shelf = (n: number, x: number): Furniture => ({ piece: 'lostshelf', at: [x, 1.35], on: [x - 1, 1, x, 1], use: { name: 'Lost Things', verb: 'Read the labels on', from: [x, 2.5], reach: 1.6, tall: 2.3, lines: [], prompt: 'Read the labels', act(sim, s) { s.lines = lost(sim, s, n); lookAt(sim, s) } } })
const tree: Furniture[] = [
  shelf(0, 3), shelf(1, 8),
  { piece: 'cubby', at: [5.5, 1.3], on: [5, 1, 5, 1], use: { name: 'Pigeonhole Fourteen', from: [5.5, 2.4], reach: 1.2, tall: 1.9, lines: ['Empty, but for two eyes, which are pleased for you.'], prompt: sim => (nooksOn(sim).taken.has('nook/hollow') ? 'Look into the pigeonhole' : 'Reach into the pigeonhole'), act: (sim, s) => open(sim, 'nook/hollow', s) } },
  { piece: 'backclock', at: [9.45, 3.4], on: [9, 3, 9, 3], use: { name: 'The Clock', from: [8.5, 3.8], reach: 1.4, tall: 2.2, lines: ['It goes backward, and is very exact about it. It is for finding out when one last had something.', 'Cuckoo. A moment later the bird comes out.'] } },
  { piece: 'tinytable', at: [3, 5], on: [2, 5, 3, 5], use: { name: 'The Table', from: [3, 6], reach: 1.5, tall: 1, lines: ['Laid for one, who is about as tall as your knee. The kettle has just boiled.', 'The big book of what has been lost. The last line is today\u2019s, and it is your name, and a question mark.', '\u201cBACK SOON. IF YOU HAVE LOST SOMETHING, DESCRIBE IT TO THE CLOCK.\u201d'] } },
]
export const hollow = furnished({ name: 'nook hollow', size: [11, 8], furniture: tree, title: () => 'Lost Property', lamps: [{ x: 3, y: 4.6, up: 2 }, { x: 8, y: 4.6, up: 2, strong: 7 }] })

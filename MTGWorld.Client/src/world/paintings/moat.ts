import type { Area, Site } from '../area.ts'
import { White } from '../area.ts'
import type { Plan } from '../rooms/plan.ts'
import { lookAt, say } from '../sim/places.ts'
import type { Sim } from '../sim.ts'
import { canvas } from './canvas.ts'

// Moat: creatures without flying can't attack. Nor can they visit. There is a balloon, with goblins to it.

export const W = 26, H = 19
/** The castle's island, and the water about it: from one corner to the other, both within. */
export const ISLE = [9, 4, 16, 9] as const, WATER = [5, 1, 20, 12] as const
const within = ([a, b, c, d]: readonly [number, number, number, number], x: number, y: number) => x >= a && x <= c && y >= b && y <= d
/** The two spots the balloon comes down on, and how long it is on the way. */
export const LANDINGS = [[13.5, 14.5], [11, 8.4]] as const
export const FLIGHT = 6.5, UP = 2.7

export interface Moat { balloon: Site; /** At which landing it lies, or left from. */ at: 0 | 1; /** How much of the way it has come, or null while it is down. */ t: number | null; cried: number }
const states = new WeakMap<Area, Moat>()
export const moatOf = (a: Area): Moat => states.get(a)!

const CRIES = ['Up! Up! Who\u2019s holding the string?', 'Nobody look down!', 'It only flies until end of turn!', 'How long is a turn?', 'Is that a duck? DUCK!']

export const moat: Plan = {
  name: 'painted moat',
  make() {
    const area = canvas({
      name: 'Moat', plan: 'painted moat', region: White, w: W, h: H, out: [5.5, 15.5], chest: [14.5, 5.6],
      solid: (x, y) => (within(WATER, x, y) && !within(ISLE, x, y)) || (within(ISLE, x, y) && (y === 4 || x === 9 || x === 16 || (y === 9 && x !== 11 && x !== 10 && x !== 12))),
      lines: ['Nobody had come for it. Nobody could.', 'It\u2019s quite safe here.'],
      sites: [
        { name: 'Goblin Balloon', piece: 'balloon', x: LANDINGS[0][0], y: LANDINGS[0][1], reach: 1.7, tall: 3.2, prompt: 'Climb aboard', act: board },
        { name: 'A Bear', piece: 'bear', x: 8.5, y: 14.3, tall: 1.9, prompt: 'Ask the bear', act: lookAt, lines: ['\u201cWe\u2019re attacking,\u201d says the bear. It doesn\u2019t move.', '\u201cEvery turn we say: this turn.\u201d', '\u201cHe can\u2019t swim either,\u201d says the bear, of the other bear.'] },
        { name: 'The Other Bear', piece: 'bear', x: 19.5, y: 14.8, tall: 1.9, prompt: 'Ask the other bear', act: lookAt, lines: ['\u201cIt isn\u2019t the water. It\u2019s the principle.\u201d', '\u201cThe goblins offered. We\u2019ve seen the goblins.\u201d', '\u201cI had wings once. It was an aura. It fell off.\u201d'] },
        { name: 'Notice', piece: 'notice', x: 16.5, y: 13.6, tall: 1.4, prompt: 'Read the notice', act: lookAt, lines: ['CREATURES WITHOUT FLYING CAN\u2019T ATTACK. Ducks by arrangement.', 'NO SWIMMING. NO BRIDGES. NO, NOT EVEN THAT.'] },
      ],
    })
    states.set(area, { balloon: area.sites.find(s => s.piece === 'balloon')!, at: 0, t: null, cried: 0 })
    return area
  },
}

function board(sim: Sim) {
  const m = moatOf(sim.area)
  if (m.t !== null) return
  m.t = m.cried = 0
  sim.happen('balloon', sim.player)
}

/** Whether the player hangs from the balloon just now. */
export const aloft = (sim: Sim): boolean => sim.area.plan === moat.name && moatOf(sim.area).t !== null

export function stepMoat(sim: Sim, dt: number) {
  const m = moatOf(sim.area), p = sim.player
  if (m.t === null) return
  m.t = Math.min(1, m.t + dt / FLIGHT)
  const [ax, ay] = LANDINGS[m.at], [bx, by] = LANDINGS[1 - m.at], { t } = m, s = t * t * (3 - 2 * t), z = UP * Math.min(1, Math.sin(t * Math.PI) * 1.5)
  p.x = p.safeX = m.balloon.x = ax + (bx - ax) * s + Math.sin(t * Math.PI) * Math.sin(t * 9) * 1.3
  p.y = p.safeY = m.balloon.y = ay + (by - ay) * s
  p.z = z
  p.vx = p.vy = p.vz = 0
  p.facing = Math.PI / 2
  const cry = Math.floor(t * 5)
  if (t < 1 && t > 0.04 && m.cried <= cry) { m.cried = cry + 1; say(sim, m.balloon, CRIES[(cry + m.at * 2) % CRIES.length]) }
  if (t < 1) return
  m.t = null
  m.at = m.at ? 0 : 1
  p.z = 0
  p.y = p.safeY = by + 0.02
  Object.assign(m.balloon, { x: bx, y: by, ex: bx, ey: by })
  sim.happen('land', p)
}

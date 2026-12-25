import { type Area, Blue, type Site } from '../area.ts'
import type { Plan } from '../rooms/plan.ts'
import { lookAt, openChest, say } from '../sim/places.ts'
import type { Sim } from '../sim.ts'
import { canvas } from './canvas.ts'

// Stasis: nothing untaps. Everybody is lying on their side, and the chest won't open, being tapped as well. Only the player
// moves, and seven cards on the wind; with a full hand of them, there is time for one untap step.

export const W = 22, H = 17, HAND = 7
/** How long the untap step takes. */
export const STEP_LONG = 5

export interface Blown { x: number; y: number; z: number; caught: boolean }
export interface Stasis { clock: number; cards: Blown[]; caught: number; /** Since when time has run again, or null. */ since: number | null }
const states = new WeakMap<Area, Stasis>()
export const stasisOf = (a: Area): Stasis => states.get(a)!
export const untapped = (a: Area): boolean => stasisOf(a).since !== null

/** Who has stopped here, with what they say lying down and what they say after. */
const TAPPED: { name: string; piece: string; x: number; y: number; lines: string[]; after: string }[] = [
  { name: 'Llanowar Elves', piece: 'llanowarElves', x: 4.5, y: 8.5, lines: ['They tapped for one green mana. That was Tuesday.'], after: '\u201cWhat day is it?\u201d' },
  { name: 'Craw Wurm', piece: 'crawWurm', x: 17.2, y: 6.2, lines: ['It attacked once. It has been lying here since, thinking about it.'], after: 'The wurm looks about for whoever it was attacking.' },
  { name: 'Prodigal Sorcerer', piece: 'prodigalSorcerer', x: 7.5, y: 11.5, lines: ['One finger is still out. One point of damage hangs in the air before it.'], after: '\u201cPing,\u201d says the sorcerer, at last.' },
  { name: 'Hurloon Minotaur', piece: 'hurloonMinotaur', x: 14.6, y: 11.8, lines: ['Tapped. Somebody has hung a coat on a horn.'], after: '\u201cWhose coat is this?\u201d' },
  { name: 'White Knight', piece: 'whiteKnight', x: 7.2, y: 5.6, lines: ['The knight had wanted to attack and to block. You see how that goes.'], after: '\u201cVigilance,\u201d mutters the knight. \u201cI must look into vigilance.\u201d' },
]

export const stasis: Plan = {
  name: 'painted stasis',
  make() {
    const area = canvas({
      name: 'Stasis', plan: 'painted stasis', region: Blue, w: W, h: H, out: [3.5, 13], chest: [11, 3.6],
      solid: (x, y) => (x >= 10 && x <= 11 && y >= 7 && y <= 8) || TAPPED.some(t => Math.floor(t.x) === x && Math.floor(t.y) === y),
      lines: ['It had been waiting for its untap step.', 'Shut. Untapped, though.'],
      sites: [
        ...TAPPED.map(({ after, lines, ...t }): Partial<Site> => ({ ...t, lines: [...lines], tall: 1.7, prompt: 'Look closer', act: (sim, s) => { if (untapped(sim.area)) say(sim, s, after); else lookAt(sim, s) } })),
        { name: 'Fountain', piece: 'fountain', x: 11, y: 8, ex: 11, ey: 9.6, reach: 2, tall: 2.6, prompt: 'Look at the water', act: (sim, s) => say(sim, s, untapped(sim.area) ? 'It splashes, as fountains do. You had stopped noticing that they do.' : 'You can see every drop. None of them is going anywhere.') },
      ],
    })
    const chest = area.sites.find(s => s.piece === 'chest')!
    chest.prompt = sim => (untapped(sim.area) ? (sim.chestOpen ? 'Close the chest' : 'Open the chest') : 'Open the chest')
    chest.act = (sim, s) => {
      if (untapped(sim.area)) { openChest(sim, s); return }
      const left = HAND - stasisOf(sim.area).caught
      say(sim, s, `It won\u2019t open. It\u2019s tapped. ${left === HAND ? 'Only the cards on the wind still move.' : `${left} more ${left === 1 ? 'card' : 'cards'} on the wind.`}`)
    }
    states.set(area, { clock: 0, caught: 0, since: null, cards: Array.from({ length: HAND }, (_, i) => ({ ...spotOf(i, 0), caught: false })) })
    return area
  },
}

/** Where a card on the wind is by then. Every other one goes too high to be had without a jump. */
function spotOf(i: number, t: number) {
  const slow = 0.32 + (i % 3) * 0.07, a = t * slow + i * 2.4
  return { x: 11 + Math.sin(a) * (4 + (i % 3) * 1.9), y: 8.6 + Math.sin(a * 2 + i) * (2.4 + (i % 2) * 1.5), z: (i % 2 ? 1.95 : 0.95) + Math.sin(t * 1.7 + i) * 0.16 }
}

export function stepStasis(sim: Sim, dt: number) {
  const s = stasisOf(sim.area), p = sim.player
  s.clock += dt
  if (s.since !== null) { s.since += dt; return }
  s.cards.forEach((c, i) => {
    if (c.caught) return
    Object.assign(c, spotOf(i, s.clock))
    if (Math.hypot(c.x - p.x, c.y - p.y) > 0.75 || Math.abs(c.z - p.z - 0.95) > 0.62) return
    c.caught = true
    s.caught++
    sim.happen('snatched', p, s.caught)
    if (s.caught < HAND) return
    s.since = 0
    sim.happen('untap', p)
    sim.notice = 'You have caught every card! Time moves again, and the chest is untapped. Open it.'
  })
}

import { type Site, type Territory, territoryAt, tileAt } from '../area.ts'
import { beat, type Board, dawn, fell, holder, opening, type Tiding, TURN_BACK } from '../factions/board.ts'
import { crowdOf, empty, roamers, send, sideOf } from '../factions/folk.ts'
import { BACK, EMPTIED, fill, FOILED, GUESTS, midway, MUSTER, QUIET, SHAKEN, SIDES, TAKEN, TOPPLED, WARY } from '../factions/words.ts'
import { changeHands } from '../overworld.ts'
import { pick } from '../rng.ts'
import type { Sim } from '../sim.ts'
import type { System } from './system.ts'
import { tell } from './tidings.ts'

/** How long the sight of the land goes while it changes: seconds until it is hidden, until it changes, and until it is seen again. */
export const VEIL = { shut: 0.6, change: 0.8, open: 2.6 }
/** From how near a change would be seen. */
const SEEN = 46
const NUMBERS = ['no', 'one', 'two', 'three', 'four', 'five', 'six', 'seven', 'eight', 'nine', 'ten']
export const inWords = (n: number): string => NUMBERS[n] ?? String(n)

export interface Territories extends System {
  board: Board
  /** While the land changes under the player's eyes: how long it has been at it, and what it says meanwhile. */
  veil: { since: number; text: string; color: number } | null
}
export const realm = (sim: Sim): Territories => sim.system<Territories>('territories')

/** For whoever builds the insides of castles: the lord of a castle has been beaten, so its patch is up for grabs at the next dawn. */
export function castleFell(sim: Sim, castle: Site) {
  if (castle.territory) tellAll(sim, fell(realm(sim).board, sim.world.territories!, castle.territory))
}

const blanks = (sim: Sim, t: { at: number; by?: number; from?: number }): Record<string, string> => ({ place: midway(sim.world.territories![t.at - 1].name), by: SIDES[t.by!] ?? '', from: SIDES[t.from!] ?? '' })

function tellAll(sim: Sim, told: Tiding[]) {
  for (const t of told) {
    const b = blanks(sim, t)
    if (t.kind === 'taken') tell(sim, fill(pick(sim.random, t.how === 'hunted' ? EMPTIED : t.how === 'castle' ? TOPPLED : TAKEN[t.by]), b), t.by)
    else if (t.kind === 'muster') tell(sim, fill(pick(sim.random, MUSTER), { ...b, n: inWords(t.left) }), t.by)
    else if (t.kind === 'foiled') tell(sim, fill(pick(sim.random, FOILED), b), t.by)
    else if (t.kind === 'guests') tell(sim, fill(pick(sim.random, GUESTS), b), t.by)
    else tell(sim, fill(pick(sim.random, { wary: WARY, quiet: QUIET, back: BACK, shaken: SHAKEN }[t.kind]), b))
  }
}

/** Who has which patch, and what comes of the player's hunting there (factions/board.ts). */
export function territories(): Territories {
  let since = 0
  /** Changes waiting for the veil to be shut. */
  let due: (() => void) | null = null
  const list = (sim: Sim): Territory[] => sim.world.territories ?? []

  /** Makes the land and who lives in it as the board has it. */
  const settle = (sim: Sim, ids: Iterable<number>) => {
    const changed = changeHands(sim.world, me.board.owners)
    for (const id of new Set([...ids, ...changed])) {
      const t = list(sim)[id - 1], guests = me.board.guests[id]
      empty(sim, id)
      if (me.board.quiet[id]) continue
      send(sim, id, guests?.of ?? holder(me.board, t), Math.max(0, crowdOf(t) - roamers(sim, id).length), guests ? 1 : 0)
    }
    if (changed.length) sim.happenAt('changed', { x: sim.player.x, y: sim.player.y, region: sim.regionHere })
  }
  /** A few of a side's creatures go ahead of it. */
  const scouts = (sim: Sim) => { const c = me.board.campaign; if (c) send(sim, c.at, c.by, TURN_BACK - 1, 0) }
  const inSight = (sim: Sim, id: number): boolean => {
    if (sim.area !== sim.world) return false
    const { w, h, territory } = sim.world, { x, y } = sim.player
    for (let v = -SEEN; v <= SEEN; v += 3) for (let u = -SEEN; u <= SEEN; u += 3) {
      const i = Math.floor(x + u), j = Math.floor(y + v)
      if (i >= 0 && j >= 0 && i < w && j < h && u * u + v * v < SEEN * SEEN && territory![j * w + i] === id) return true
    }
    return false
  }

  const me: Territories = {
    name: 'territories', board: opening([]), veil: null,
    begin(sim) { if (!Object.keys(me.board.owners).length && list(sim).length) me.board = opening(list(sim)) },
    step(sim, dt) {
      if (me.veil) {
        me.veil.since += dt
        // Nobody is caught while they can't see.
        sim.shield = Math.max(sim.shield, 1.2)
        if (due && me.veil.since >= VEIL.change) { due(); due = null }
        if (me.veil.since >= VEIL.open) me.veil = null
      }
      if ((since += dt) < 2) return
      since = 0
      // Whoever turns up where all has been hunted out doesn't stay.
      for (const id of Object.keys(me.board.quiet)) empty(sim, Number(id))
    },
    dawn(sim, day) {
      if (!list(sim).length) return
      const told = dawn(me.board, list(sim), day, sim.random), taken = told.find(t => t.kind === 'taken')
      tellAll(sim, told)
      const ids = told.filter(t => t.kind !== 'muster').map(t => t.at), act = () => { settle(sim, ids); if (told.some(t => t.kind === 'muster')) scouts(sim) }
      if (taken && inSight(sim, taken.at)) {
        due = act
        me.veil = { since: 0, color: (taken as { by: number }).by, text: fill('In the night, {place} went from {from} to {by}.', blanks(sim, taken as { at: number })) }
      } else act()
    },
    parted(sim, foe, _, won) {
      if (!won || !foe.traits || foe.traits.behavior === 'flee' || !list(sim).length) return
      tellAll(sim, beat(me.board, list(sim), sideOf(foe), sim.area === sim.world ? (sim.world.territory![tileAt(sim.world, foe.x, foe.y)] ?? 0) : 0))
    },
    save: () => me.board,
    load(sim, saved) {
      me.board = { ...opening(list(sim)), ...(saved as Partial<Board>) }
      settle(sim, [...Object.keys(me.board.quiet), ...Object.keys(me.board.guests)].map(Number))
      scouts(sim)
    },
  }
  return me
}

/** Whose the land is at a spot, or undefined on nobody's. */
export const sideAt = (sim: Sim, x: number, y: number): number | undefined => { const t = territoryAt(sim.world, x, y); return t && holder(realm(sim).board, t) }

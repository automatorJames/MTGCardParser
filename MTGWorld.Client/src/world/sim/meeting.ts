import { type Actor, type Encounter, MEETING, SHIELD } from './types.ts'
import { kill } from './blow.ts'
import { stop } from './walk.ts'
import type { Sim } from '../sim.ts'

// Two who meet.

export function meet(sim: Sim, foe: Actor, how: Encounter['how']) {
  stop(sim)
  sim.player.vx = sim.player.vy = 0
  sim.encounter = { foe, how, left: MEETING }
  if (how === 'loot') sim.wants.push({ kind: 'found', rarity: foe.traits!.loot - 1, place: null })
  else if (foe.traits!.deck) sim.wants.push({ kind: 'ante', foe: foe.name, deck: foe.traits!.deck, strength: foe.traits!.strength, life: foe.traits!.life })
}

/**
 * Ends a meeting. A mob that was beaten is no more. One that wasn't makes off, card and all, and a guard stays where it
 * is. A meeting with nothing to play for counts as won.
 */
export function dismiss(sim: Sim, won = true) {
  if (!sim.encounter) return
  const foe = sim.encounter.foe
  sim.encounter = null
  sim.shield = SHIELD
  sim.away = true
  if (won) kill(sim, foe)
  else if (foe.traits!.behavior !== 'guard') {
    foe.mood = 'bolt'
    foe.timer = 6
    foe.nerve = -1
    sim.happen('bolt', foe)
  }
}

import { type Actor, type Encounter, MEETING, SHIELD } from './types.ts'
import { kill } from './blow.ts'
import { slipAway } from './pursuit.ts'
import { stop } from './walk.ts'
import type { Sim } from '../sim.ts'

// Two who meet.

export function meet(sim: Sim, foe: Actor, how: Encounter['how']) {
  for (const s of sim.systems) if (s.met?.(sim, foe, how)) return
  stop(sim)
  sim.player.vx = sim.player.vy = 0
  sim.encounter = { foe, how, left: MEETING }
  if (how === 'loot') sim.wants.push({ kind: 'found', rarity: foe.traits!.loot - 1, place: null })
  else if (foe.traits!.deck) sim.wants.push({ kind: 'ante', foe: foe.name, deck: foe.traits!.deck, strength: foe.traits!.strength, life: foe.traits!.life, ...(foe.post && { place: foe.post }) })
}

/** Someone is beaten, and is no more, unless they are of those who stay. */
function fall(sim: Sim, foe: Actor) { if (!sim.systems.some(s => s.fell?.(sim, foe))) kill(sim, foe) }

/**
 * Ends a meeting. A mob that was beaten is no more. One that wasn't makes off, card and all, and a guard stays where it
 * is. A meeting with nothing to play for counts as won.
 */
export function dismiss(sim: Sim, won = true) {
  if (!sim.encounter) {
    // A duel gone on with in another sitting: whom it was with is only known if they were one of a kind.
    if (won && sim.against) { const foe = [...sim.mobs, ...sim.actors].find(a => a.post === sim.against); if (foe) fall(sim, foe) }
    sim.against = null
    return
  }
  const { foe, how } = sim.encounter
  sim.encounter = null
  sim.shield = SHIELD + sim.kit.calm
  sim.away = true
  slipAway(sim, foe)
  if (won) fall(sim, foe)
  else if (foe.traits!.behavior !== 'guard') {
    foe.mood = 'bolt'
    foe.timer = 6
    foe.nerve = -1
    sim.happen('bolt', foe)
  }
  for (const s of sim.systems) s.parted?.(sim, foe, how, won)
}

/**
 * A duel was skipped, by whoever is working on the game: nobody won it, and nobody hears of it but the first minutes, which wait for theirs. Whoever
 * roams is gone, as after one, and so is whoever is in the way in a dungeon. Those who are one of a kind stand where they stood: to be rid of them is to win.
 */
export function skip(sim: Sim) {
  const post = sim.against, foe = sim.encounter?.foe ?? (post ? [...sim.mobs, ...sim.actors].find(a => a.post === post) : undefined)
  sim.encounter = null
  sim.against = null
  sim.shield = SHIELD + sim.kit.calm
  sim.away = true
  if (!foe || sim.systems.some(s => s.skipped?.(sim, foe))) return
  if (!foe.post && foe.traits?.behavior !== 'guard' || sim.area.deep && foe.post && !foe.post.endsWith('/boss') && !foe.post.startsWith('guardian/')) kill(sim, foe)
}

/** A game is taken up again with no duel on. If the player had been up against somebody, it was over without them seeing it end, and last says how the latest one went; or it never came to a duel. The dungeons see to theirs (systems/deep.ts). */
export function settle(sim: Sim, last: { post: string | null; won: boolean | null } | null) {
  if (sim.against && !sim.area.deep) dismiss(sim, last?.post === sim.against && last.won === true)
}

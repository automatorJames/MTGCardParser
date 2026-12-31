import { beastOf } from '../art/bestiary.ts'
import { COUSIN } from '../world/first/cast.ts'
import { KEEPS } from '../world/guardians/keeps.ts'
import { LODGERS } from '../world/guardians/lodgers.ts'
import { PASSES } from '../world/guardians/passes.ts'
import { ROSTER } from '../world/mobs.ts'
import type { Actor } from '../world/sim/types.ts'
import { AMBUSHERS, COURIERS, GUARDS } from '../world/waylayers.ts'
import type { System } from '../world/systems/system.ts'
import type { Face } from './figure.ts'

// Who it is that sits across. The world says whom the player has met, and that is remembered for as long as the browser is, so that
// one who comes back to a duel finds the same face over it. Anyone else is known by the name the duel gives them.

const KEY = 'overworld.across'
interface Seated extends Face { name: string }

/** Says who is about to sit down: for whoever begins a duel with someone who isn't met in the world. */
export function seat(one: Seated) {
  try { localStorage.setItem(KEY, JSON.stringify({ name: one.name, look: one.look, region: one.region, variant: one.variant })) } catch { /* Then they are known by name, or not. */ }
}
const seated = (): Seated | null => { try { return JSON.parse(localStorage.getItem(KEY) ?? 'null') as Seated | null } catch { return null } }

/** Sees who has hold of the player. It is the first to be asked, and lets everyone else answer. */
export const across = (): System => ({ name: 'across', met: (_, foe: Actor) => { if (typeof localStorage !== 'undefined') seat(foe) } })

const plain = (name: string) => name.replace(/^The /, '').split(', ')[0].toLowerCase()
const GUARDIANS = new Map([...PASSES, ...KEEPS, ...LODGERS].map(g => [plain(g.name), g.look]))
const LOOKS = new Map([...ROSTER, ...GUARDS, ...AMBUSHERS, ...COURIERS].map(k => [plain(k.name), k.look]))

/** The face for a duel with someone of that name. One of the townsfolk does for whoever nobody knows. */
export function faceOf(name: string): Face & { mute: boolean } {
  const key = plain(name), last = seated(), guardian = GUARDIANS.get(key), mute = guardian !== undefined
  if (last && plain(last.name) === key) return { look: last.look, region: last.region, variant: last.variant, mute }
  if (name === COUSIN.name) return { look: COUSIN.look, region: 0, variant: 0, mute }
  const look = guardian ?? LOOKS.get(key)
  if (look && beastOf(look)) return { look, region: 0, variant: 0, mute }
  let n = 0
  for (const c of name) n = (n * 31 + c.charCodeAt(0)) % 9973
  return { look: 'villager', region: n % 5, variant: n % 97, mute }
}

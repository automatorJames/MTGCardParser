import type { Site } from '../area.ts'
import { hasStore, makeStores, planName, storeOf } from '../shops/stores.ts'
import { wayInto } from '../dungeons/index.ts'
import type { Sim } from '../sim.ts'
import { PAINTINGS } from '../paintings/canvas.ts'
import { moat } from '../paintings/moat.ts'
import { orb } from '../paintings/orb.ts'
import { stasis } from '../paintings/stasis.ts'
import { cardShop } from './cardshop.ts'
import { cottage } from './cottage.ts'
import { deep } from './deep.ts'
import { den } from './den.ts'
import { chapel, duelhall, study } from './homes.ts'
import { inn } from './inn.ts'
import { hall } from './hall.ts'
import { gallery } from './gallery.ts'
import { ownShop } from './ownshop.ts'
import type { Plan } from './plan.ts'
import { grotto, hollow, moonpool } from './nooks.ts'
import { nookOf } from '../nooks/lay.ts'
import { isSmithy, smithy } from './smithy.ts'

// Every inside there is, one to a line, and which door leads to which. A new one is a file beside this one, its line in
// PLANS, a line in LEADS that sends some doors to it, and its looks in render/insides.

const PLANS = (): Plan[] => [
  cottage,
  cardShop,
  den,
  smithy,
  ...makeStores(),
  inn,
  duelhall,
  study,
  chapel,
  hall,
  gallery,
  moat,
  stasis,
  orb,
  deep,
  ownShop,
  moonpool,
  grotto,
  hollow,
]

/** Which plan is behind a door, or down a hole, going by its town, its land and its number: asked in this order, and the first to give a name is right. sim.town is the town the door is in, or null. */
type Lead = (door: Site, sim: Sim) => string | false
const LEADS: Lead[] = [
  door => door.kind === 'door' && door.name === 'The Gallery' && 'gallery',
  door => door.piece === 'painting' && PAINTINGS[door.which!].plan,
  (door, sim) => !!wayInto(sim, door) && 'deep',
  door => door.kind === 'dungeon' && 'den',
  (door, sim) => door.kind === 'door' && door.id === 0 && !!sim.town && hasStore(door.region) && planName(door.region, storeOf(sim.world, sim.town).way),
  door => door.kind === 'keep' && 'great hall',
  door => door.kind === 'door' && door.id === 0 && 'card shop',
  door => isSmithy(door) && 'smithy',
  (door, sim) => door.kind === 'door' && !!sim.town && (['', 'inn', 'duelists hall', 'study', 'smithy', 'chapel'][door.id] ?? false),
  door => door.kind === 'shopfront' && 'own shop',
  door => door.kind === 'nook' && `nook ${nookOf(door).key}`,
  () => 'cottage',
]

let known: Map<string, Plan> | null = null
export function planOf(name: string): Plan {
  known ??= new Map(PLANS().map(p => [p.name, p]))
  const plan = known.get(name)
  if (!plan) throw new Error(`There is no plan called ${name}.`)
  return plan
}
export function leadsTo(sim: Sim, door: Site): Plan {
  for (const lead of LEADS) { const name = lead(door, sim); if (name) return planOf(name) }
  return planOf('cottage')
}

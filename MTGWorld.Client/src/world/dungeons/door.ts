import type { Site } from '../area.ts'
import type { Sim } from '../sim.ts'
import { goInside } from '../sim/places.ts'
import type { Deeps } from '../systems/deep.ts'
import { wayInto } from './index.ts'

/** What one does at the door of a dungeon, a castle or a keep. The dragon's den one walks straight into; before the others one reads first what is known of them (ui/screens/deep.tsx), which then calls goInside. */
export function descend(sim: Sim, site: Site) {
  // Whoever takes up a game in one of them is in there already.
  if (!wayInto(sim, site) || !sim.system<Deeps>('deep').under) { goInside(sim, site); return }
  sim.wants.push({ kind: 'open', screen: 'deep-door', with: site })
}

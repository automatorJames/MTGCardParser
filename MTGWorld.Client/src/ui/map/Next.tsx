import { usePlayer } from '../../cards/world.ts'
import { nextGoal } from '../../world/guardians/next.ts'
import type { Sim } from '../../world/sim.ts'
import { partOf } from '../guardian/cards.ts'

/** Where the next set is to be had, in a line, for whoever looks at the map. */
export function Next({ sim, onFind }: { sim: Sim; onFind: (at: { x: number; y: number }) => void }) {
  const next = nextGoal(sim), goal = partOf(usePlayer())?.goal
  if (!next && !goal) return null
  return (
    <section className="next">
      {next ? <p>To bring out the next set, beat <b>{next.guardian.name}</b>, at <button className="plain" onClick={() => onFind(next.site)}>{next.site.name.replace(/^The /, 'the ')}</button>. Win that duel, and it comes out.</p>
        : <p>The next set comes out once you have done enough great deeds: <b>{goal!.have} of {goal!.of}</b> so far. Beating a new creature, filling a page of your album and doing a bounty all count.</p>}
    </section>
  )
}

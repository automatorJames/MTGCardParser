import { usePlayer } from '../../cards/world.ts'
import { nextGoal } from '../../world/guardians/next.ts'
import type { Sim } from '../../world/sim.ts'
import { partOf } from '../guardian/cards.ts'

/** How far it is to the next set, and which guardian would bring it nearest, for whoever looks at the map. */
export function Next({ sim, onFind }: { sim: Sim; onFind: (at: { x: number; y: number }) => void }) {
  const next = nextGoal(sim), goal = partOf(usePlayer())?.goal
  if (!next && !goal) return null
  return (
    <section className="next">
      {goal ? <p>The next set is <b>{goal.next}</b>, and it is <b>{Math.min(goal.have, goal.of)} of {goal.of}</b> of the way here. New creatures beaten, cards collected, drafts, dungeons and bounties all bring it nearer.</p> : null}
      {next ? <p>{goal && goal.have + 50 >= goal.of ? 'It comes out if you beat' : 'Half of the way is to beat'} <b>{next.guardian.name}</b>, at <button className="plain" onClick={() => onFind(next.site)}>{next.site.name.replace(/^The /, 'the ')}</button>.</p> : null}
    </section>
  )
}

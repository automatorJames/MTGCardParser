import { useEffect, useState } from 'react'
import { world } from '../../cards/world.ts'
import { gearOf, wornBy } from '../../world/gear/goods.ts'
import { GearPicture } from '../gear/parts.tsx'
import type { Deeps } from '../../world/systems/deep.ts'
import './deep.css'
import { Edge } from '../Edge.tsx'
import type { WidgetProps } from '../widgets/index.ts'

/** The dungeon the player is in the middle of, as the server has it (DungeonRunView). */
export interface Run { key: string; life: number; most: number; drunk: boolean; dueling: boolean; /** How often one can still drink from what one wears. */ flasks?: number }

/** The life one has left for everyone still to come, for as long as one is down there. */
export function Life({ player, game }: WidgetProps) {
  const run = (player?.parts?.dungeon as { run: Run | null } | undefined)?.run, well = !!run && run.life >= run.most
  useEffect(() => { game.sim.system<Deeps>('deep').well = well }, [game.sim, well])
  const [busy, setBusy] = useState(false), [trouble, setTrouble] = useState<string | null>(null)
  if (!run || game.sim.area.deep?.key !== run.key) return null
  const full = 1 - run.life / run.most, flask = run.flasks ? wornBy(player).find(k => k && gearOf(k)?.does.flask) : null
  const drink = () => { setBusy(true); setTrouble(null); world.change('/dungeon/flask').then(() => game.sim.happen('drink', game.sim.player), e => setTrouble((e as Error).message)).finally(() => setBusy(false)) }
  return (
    <Edge side="left"><div className="deep-life" role="status" aria-label={`${run.life} of ${run.most} life left`}>
      <svg viewBox="0 0 13 12" className={run.life <= 6 ? 'low' : ''} shapeRendering="crispEdges" aria-hidden="true">
        <defs><clipPath id="deep-heart"><path d="M2 0h3v1h1v1h1v-1h1v-1h3v1h1v1h1v4h-1v1h-1v1h-1v1h-1v1h-1v1h-1v1h-1v-1h-1v-1h-1v-1h-1v-1h-1v-1h-1v-1h-1v-4h1v-1h1z" /></clipPath></defs>
        <g clipPath="url(#deep-heart)"><rect width="13" height="12" fill="#4a3040" /><rect y={full * 12} width="13" height="12" fill="#e8485a" /><rect x="3" y={Math.max(2, full * 12)} width="2" height="2" fill="#ffb8b8" /></g>
      </svg>
      <span><b>{run.life}</b> <small>of {run.most} life, for all duels in here</small></span>
      <span className={`vial${run.drunk ? ' dry' : ''}`}>{run.drunk ? 'fountain drunk' : 'fountain still to come'}</span>
      {flask ? <button className="flask" disabled={busy || well} title={well ? 'You have all your life.' : undefined} onClick={e => { e.currentTarget.blur(); drink() }}><GearPicture of={flask} k={1} />{trouble ?? `Drink from the ${gearOf(flask)!.name}${run.flasks! > 1 ? ` (${run.flasks} times left)` : ''}`}</button> : null}
    </div></Edge>
  )
}

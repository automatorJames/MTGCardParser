import { useEffect, useState } from 'react'
import { percent, sum, tallies } from '../../books/complete.ts'
import { stirred } from '../../books/stir.ts'
import { RARITY } from '../../cards/world.ts'
import { Edge } from '../Edge.tsx'
import { partOf } from '../guardian/cards.ts'
import type { Widget, WidgetProps } from './index.ts'
import './collecting.css'

const FOLDED = 'collecting-folded'

/** The latest set, small over the map: how much of it the player has, by rarity, and how near the next one is. It opens the album there. And it tells the world how things stand with the sets (world/season.ts). */
function Collecting({ game, player }: WidgetProps) {
  const { sim } = game, sets = tallies(player), latest = sets.at(-1), goal = partOf(player)?.goal ?? null
  const [folded, setFolded] = useState(() => localStorage.getItem(FOLDED) === 'yes')
  const fours = sets.map(t => t.four).join(), near = goal ? Math.min(1, goal.have / goal.of) : 0, next = goal?.next ?? null
  useEffect(() => { if (fours) sim.season = { ...sim.season, fours: fours.split(',').map(n => Number(n) / 100), near, next } }, [sim, fours, near, next])
  if (!latest) return null
  const all = percent(sum(latest.have), sum(latest.of)), open = (what: object) => { if (!sim.encounter) sim.wants.push({ kind: 'open', screen: 'book', with: what }) }
  return (
    <Edge side="right"><aside className={`collecting${folded ? ' folded' : ''}`} aria-label="The latest set">
      <button className="fold" aria-expanded={!folded} onClick={e => { e.currentTarget.blur(); localStorage.setItem(FOLDED, folded ? 'no' : 'yes'); setFolded(!folded) }}><i aria-hidden="true" />{latest.name}<span>{all}%</span></button>
      {folded ? null : (
        <>
          <button className="rarities" title={`You have ${sum(latest.have)} of the ${sum(latest.of)} cards of ${latest.name}. Press to see which are missing.`} onClick={e => { e.currentTarget.blur(); open({ part: 'cards', to: latest.key }) }}>
            {latest.of.map((of, r) => <span key={r} className={`of r${r}`}><b>{RARITY[r]}</b><u><i style={{ width: `${(latest.have[r] / Math.max(1, of)) * 100}%` }} /></u><small>{latest.have[r]}/{of}</small></span>)}
          </button>
          {goal ? <button className="coming" title={`What brings ${goal.next} out:\n${stirred(goal, latest.name).open.slice(0, 6).map(w => `${w.text}: ${w.worth}`).join('\n')}`} onClick={e => { e.currentTarget.blur(); open({ part: 'cards', to: 'contents' }) }}>
            <span>Next set: {goal.next}</span><u><i style={{ width: `${near * 100}%` }} /></u>
          </button> : null}
        </>
      )}
    </aside></Edge>
  )
}
export const collecting: Widget = { name: 'collecting', component: Collecting }

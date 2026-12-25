import { useEffect } from 'react'
import { COLOR_ACCENT } from '../../art/palette.ts'
import { type Player, world } from '../../cards/world.ts'
import type { Sim } from '../../world/sim.ts'
import { guideOf } from '../../world/systems/guide.ts'
import { type Agreed, linksOf, MOST_LINKS } from '../../world/systems/links.ts'
import { realm, VEIL } from '../../world/systems/territories.ts'
import { tidingsOf } from '../../world/systems/tidings.ts'
import type { Widget, WidgetProps } from './index.ts'
import { Edge } from '../Edge.tsx'
import './tidings.css'

/** What is told as it happens, and at dawn; the dark in which the land changes; and the friends one has, with who is in trouble. */
export const tidings: Widget = { name: 'tidings', component: Tidings }

function Tidings({ game, player }: WidgetProps) {
  const { sim } = game, { telling } = tidingsOf(sim), { veil } = realm(sim), { towns, threat } = linksOf(sim), theirs = player?.parts?.links
  // Whenever either side has something new, the two are made to agree.
  useEffect(() => { if (player && theirs) agree(sim, player) }, [sim, player, theirs, threat])
  const left = threat && threat.due - sim.day, color = (c: number | null) => ({ '--c': c === null ? '#a48b5f' : COLOR_ACCENT[c] }) as React.CSSProperties
  return (
    <>
      <div className={`veil${veil && veil.since < VEIL.open - 0.7 ? ' shut' : ''}`} style={{ ...color(veil?.color ?? null), transitionDuration: `${VEIL.shut - 0.1}s` }}>{veil && <p>{veil.text}</p>}</div>
      {telling && !veil && (
        <Edge side="top"><div className="tidings news" role="status" key={telling.pieces[0].text}>
          {telling.dawn !== null && <h2>Dawn of day {telling.dawn + 1}</h2>}
          {telling.pieces.slice(-4).map(p => <p key={p.text} style={color(p.color)}>{p.text}</p>)}
        </div></Edge>
      )}
      {(towns.size > 0 || threat) && (
        <Edge side="right"><button className="links" onClick={e => { e.currentTarget.blur(); game.onWant({ kind: 'open', screen: threat ? 'letter' : 'map' }) }}>
          {towns.size > 0 && <span className="friends" role="img" aria-label={`${towns.size} towns are friends`}>{'\u2665'.repeat(Math.min(MOST_LINKS, towns.size))}</span>}
          {threat && <span className={`trouble${guideOf(sim).has(threat.key) ? '' : ' unread'}`}>{guideOf(sim).has(threat.key) ? '' : 'A letter! '}{sim.world.sites.find(s => s.id === threat.town)?.name} in trouble: {left} {left === 1 ? 'day' : 'days'}</span>}
        </button></Edge>
      )}
    </>
  )
}

/** Whether the server is just being told something. */
let telling = false

/** The server says which towns are friends, and whether a threat was beaten; the simulation, who is at which gate and when it is too late. */
function agree(sim: Sim, player: Player) {
  const links = linksOf(sim), theirs = player.parts.links as Agreed, { threat } = links
  links.agree(sim, theirs)
  if (telling) return
  const town = threat && sim.world.sites.find(s => s.id === threat.town)
  const news = threat && town && theirs.threat?.key !== threat.key ? () => world.change('/links/threat', 'PUT', { key: threat.key, town: town.id, name: town.name, foe: threat.name, rival: threat.deck })
    : !threat && theirs.threat && !theirs.threat.done && !sim.beaten.has(theirs.threat.key) ? () => world.change('/links/threat', 'DELETE') : null
  if (!news) return
  telling = true
  // If it can't be told now, it is when there is something new next.
  news().catch(() => {}).finally(() => { telling = false })
}

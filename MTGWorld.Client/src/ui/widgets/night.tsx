import type { Night } from '../../world/systems/night.ts'
import { TOLL } from '../../world/robbers/gates.ts'
import { ROOM_COSTS } from '../../world/rooms/inn.ts'
import type { WidgetProps } from './index.ts'
import { Edge } from '../Edge.tsx'
import '../screens/night.css'

// The night at the edge of the screen: the player's hearts, while they matter, and a word on the first evening.

const HEART = ['.##.##.', '#######', '#######', '.#####.', '..###..', '...#...']
const Heart = ({ full }: { full: boolean }) => (
  <svg viewBox="-1 -1 9 8" className={full ? undefined : 'lost'}>
    {HEART.flatMap((row, y) => [...row].map((c, x) => c === '#' && <rect key={`o${x}/${y}`} x={x - 0.75} y={y - 0.75} width={2.5} height={2.5} fill="#1d1426" />))}
    {HEART.flatMap((row, y) => [...row].map((c, x) => c === '#' && <rect key={`${x}/${y}`} x={x} y={y} width={1.02} height={1.02} fill={!full ? '#4a3b56' : (x === 1 || x === 2) && y === 1 ? '#ffd0c8' : y > 3 ? '#c02a48' : '#ef4a5c'} />))}
  </svg>
)

export function hearts({ game }: WidgetProps) {
  const { sim } = game, night = sim.system<Night>('night')
  if ((night.over || sim.area !== sim.world) && night.hearts === night.most) return null
  const stung = sim.time - night.stung < 0.5
  return <Edge side="left"><div className={`hearts${stung ? ' stung' : ''}`} role="status" aria-label={`${night.hearts} of ${night.most} hearts`}>{Array.from({ length: night.most }, (_, i) => <Heart key={i} full={i < night.hearts} />)}</div></Edge>
}

export function evening({ game }: WidgetProps) {
  const night = game.sim.system<Night>('night')
  if (night.letter !== 'shown' || game.sim.area.deep) return null
  return (
    <Edge side="left"><aside className="evening news" role="status">
      <h2>Evening is coming</h2>
      <p>After dark the creatures sleep, and robbers walk the wild ground. They don’t duel. They fight, and what touches you takes a few coins or a card, and runs. Catch it and you have it all back.</p>
      <p>They only take what you carry, and <b>never a card of your deck</b>.</p>
      <p>The night is short. If you are in a town, a bed at its inn is {ROOM_COSTS} coins. If you come to one after dark, the watch at the gate lets you in until morning, some for nothing and some for {TOLL} coins.</p>
      <p>Not every town does. Where you see <b>no lanterns</b>, the gate is shut until sunrise. Where they are lit, no robber sets foot.</p>
      <button onClick={e => { e.currentTarget.blur(); night.letter = 'read' }}>Got it</button>
    </aside></Edge>
  )
}

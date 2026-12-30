import { useEffect, useState } from 'react'
import { world } from '../../cards/world.ts'
import { cameBy, type Goods, gearOf, type OwnedGear, ownedGear, wornBy } from '../../world/gear/goods.ts'
import { gearOn } from '../../world/systems/gear.ts'
import { Edge } from '../Edge.tsx'
import { Doing, GearPicture } from '../gear/parts.tsx'
import type { Widget, WidgetProps } from './index.ts'

/** How many seconds it is shown for, and how many into a game one is told of what one had from the start. */
const SHOWN = 16, TOLD = 12

/** The pieces each game had when this page last looked, so that one that has just come is known for new. */
const seen = new Map<number, Set<string>>()

function NewGear({ game, player }: WidgetProps) {
  const [got, setGot] = useState<{ g: Goods; o: OwnedGear } | null>(null), mine = gearOn(game.sim), worn = wornBy(player), free = worn.indexOf(null)
  // What is worn does its work on the way about the world as well.
  useEffect(() => { if (player) gearOn(game.sim).wear(game.sim, wornBy(player)) }, [player, game])
  useEffect(() => {
    if (!player) return
    const had = seen.get(player.id), all = ownedGear(player)
    seen.set(player.id, new Set(all.map(o => o.key)))
    const o = had && all.find(o => !had.has(o.key) && o.how !== 'bought' && o.how !== 'starter'), g = o && gearOf(o.key)
    if (!g) return
    setGot({ g, o })
    game.sim.happen('newgear', game.sim.player)
  }, [player, game])
  const first = !mine.shownFirst && game.sim.time > TOLD ? ownedGear(player).find(o => o.how === 'starter') : undefined
  useEffect(() => { const g = first && gearOf(first.key); if (g) { mine.shownFirst = true; setGot({ g, o: first }) } }, [first, mine])
  useEffect(() => { if (!got) return; const t = setTimeout(() => setGot(null), SHOWN * 1000); return () => clearTimeout(t) }, [got])
  if (!got) return null
  const { g, o } = got, on = worn.includes(g.key)
  const equip = () => { void world.change('/gear/wear', 'POST', { slots: worn.map((k, i) => (i === free ? g.key : k)) }).then(() => game.sim.happen('equip', game.sim.player), e => game.onSay((e as Error).message)); setGot(null) }
  return (
    <Edge side="right"><div className={`new-gear news t${g.tier}`} role="status">
      <GearPicture of={g.key} k={3} />
      <b>{g.name}</b>
      <p>{o.how === 'starter' ? 'You are wearing this from the start.' : cameBy(o)}</p>
      <Doing of={g} />
      <div className="row">{!on && free >= 0 ? <button className="go" onClick={equip}>Equip</button> : null}<button onClick={() => setGot(null)}>{on ? 'Good' : 'Later'}</button></div>
      {!on && free < 0 ? <small>Both your slots are taken. Press Equipment at the top to change.</small> : null}
    </div></Edge>
  )
}

/** Shows a piece of equipment that has been found or won, and offers to put it on. */
export const newGear: Widget = { name: 'new gear', component: NewGear }

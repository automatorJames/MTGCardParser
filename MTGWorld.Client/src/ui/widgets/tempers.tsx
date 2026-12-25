import { memo, useEffect, useState } from 'react'
import { TEMPERS, type TemperName } from '../../art/tempers.ts'
import { temperOf } from '../../cards/copies/Temper.tsx'
import { urlOf } from '../../cards/copies/Worn.tsx'
import { load, save } from '../../cards/state.ts'
import type { Game } from '../../game.ts'
import { Edge } from '../Edge.tsx'
import type { Widget } from './index.ts'
import '../swag/swag.css'

// The first time in a game that a sore loser or somebody sharp-eyed comes near, a note says what the sign over them means.

/** How near they are as it is told, in tiles, and for how long it stays, in milliseconds. */
const NEAR = 8, STAYS = 12000

const Note = memo(function Note({ name, foe }: { name: TemperName; foe: string }) {
  const { icon, word, say } = TEMPERS[name]
  return <Edge side="left"><div className="grudge meant news" role="status"><div><h3><img src={urlOf(name, () => icon)} alt="" />{word}</h3><p>{say(`The ${foe}`)}</p></div></div></Edge>
})

function Tempers({ game: { sim }, known }: { game: Game; known: boolean }) {
  const [told, setTold] = useState(() => load<TemperName[]>('tempers') ?? []), [note, setNote] = useState<{ name: TemperName; foe: string } | null>(null)
  const near = known && !note && !sim.encounter && told.length < 2 ? sim.actors.find(a => { const t = a.mood === 'hidden' ? null : temperOf(a.traits?.deck); return t && !told.includes(t) && Math.hypot(a.x - sim.player.x, a.y - sim.player.y) < NEAR }) : undefined
  useEffect(() => {
    if (!near) return
    const name = temperOf(near.traits!.deck)!, all = [...told, name]
    setNote({ name, foe: near.name.replace(/^The /, '') }); setTold(all); save('tempers', all)
  }, [near]) // eslint-disable-line react-hooks/exhaustive-deps
  useEffect(() => { if (!note) return; const t = setTimeout(() => setNote(null), STAYS); return () => clearTimeout(t) }, [note])
  return note ? <Note {...note} /> : null
}

export const tempersTold: Widget = { name: 'tempers', component: ({ game, player }) => <Tempers game={game} known={!!player} /> }

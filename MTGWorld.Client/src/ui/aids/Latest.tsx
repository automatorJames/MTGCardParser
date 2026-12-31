import { useState } from 'react'
import { usePlayer } from '../../cards/world.ts'
import type { Game } from '../../game.ts'
import { SET_NAMES } from '../../world/mobs.ts'
import { turn } from '../guardian/Herald.tsx'

/** Which set is the latest that is out, to be put forward or back (debug mode). */
export default function Latest({ game }: { game: Game }) {
  const player = usePlayer(), [busy, setBusy] = useState(false), [trouble, setTrouble] = useState<string | null>(null)
  const pick = (set: number) => { setBusy(true); setTrouble(null); turn(game, set).catch(e => setTrouble((e as Error).message)).finally(() => setBusy(false)) }
  if (!player) return null
  return (
    <>
      <label className="pick" title="The creatures on the roads, the shops, the packs and all else follow at once. You keep all your cards."><span style={{ whiteSpace: 'nowrap' }}>Latest set</span>
        <select value={player.released} disabled={busy} style={{ minWidth: 0 }} onChange={e => pick(Number(e.target.value))}>{SET_NAMES.map((name, i) => <option key={name} value={i}>{i + 1}. {name}</option>)}</select>
      </label>
      {trouble && <p>{trouble}</p>}
    </>
  )
}

import { useEffect, useState } from 'react'
import { DuelView, hubConnection, pictures, SignalRTransport } from '@duel/duel'
import { Across } from '../foe/Across.tsx'
import { Judged } from '../ui/judge/Judge.tsx'
import { seated } from '../ui/swag/seated.ts'
import { pixels } from './PixelCard.tsx'
import type { Duel } from './world.ts'

// Everything on the table is drawn as it is in the binder.
pictures.art = pixels
pictures.scans = false

/** A duel being played: the duel client's own screen, on the match the game's server keeps. */
export default function Table({ duel, onOver, exit = 'Back to the road' }: { duel: Pick<Duel, 'match'> & Partial<Duel>; onOver: () => void; exit?: string }) {
  const [transport, setTransport] = useState<SignalRTransport | null>(null), [error, setError] = useState<string | null>(null)
  useEffect(() => {
    let here = true, clear = () => {}
    hubConnection().then(c => { if (!here) return; const t = new SignalRTransport(c, duel.match, 0); clear = seated(duel, t); setTransport(t) }, () => { if (here) setError('The game\u2019s server isn\u2019t answering.') })
    return () => { here = false; clear() }
  }, [duel.match])
  return (
    <div className="duel-ui at-table">
      {transport ? <DuelView transport={transport} seat={0} staked onExit={onOver} exitLabel={exit} beside={duel.foe ? <Across name={duel.foe} life={duel.them?.life} yours={duel.you?.life} /> : null} />
        : <div className="duel loading">{error ? <div className="modal"><div className="modal-title">{error}</div><p>The duel is kept. Go on with this game from the menu to take it up again.</p></div> : 'Shuffling\u2026'}</div>}
      {/* In a draft nobody plays with cards of their own, so the judge has no business there. */}
      {transport && duel.id !== undefined ? <Judged id={duel.id} onOver={onOver} /> : null}
    </div>
  )
}

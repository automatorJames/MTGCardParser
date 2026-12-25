import { useEffect, useState } from 'react'
import { DuelView, hubConnection, pictures, SignalRTransport } from '@duel/duel'
import { pixels } from './PixelCard.tsx'
import type { Duel } from './world.ts'

// Everything on the table is drawn as it is in the binder.
pictures.art = pixels
pictures.scans = false

/** A duel being played: the duel client's own screen, on the match the game's server keeps. */
export default function Table({ duel, onOver, exit = 'Back to the road' }: { duel: Pick<Duel, 'match'>; onOver: () => void; exit?: string }) {
  const [transport, setTransport] = useState<SignalRTransport | null>(null), [error, setError] = useState<string | null>(null)
  useEffect(() => {
    let here = true
    hubConnection().then(c => { if (here) setTransport(new SignalRTransport(c, duel.match, 0)) }, () => { if (here) setError('The game\u2019s server isn\u2019t answering.') })
    return () => { here = false }
  }, [duel.match])
  return (
    <div className="duel-ui at-table">
      {transport ? <DuelView transport={transport} seat={0} staked onExit={onOver} exitLabel={exit} />
        : <div className="duel loading">{error ? <div className="modal"><div className="modal-title">{error}</div><p>The duel is kept. Go on with this game from the menu to take it up again.</p></div> : 'Shuffling\u2026'}</div>}
    </div>
  )
}

import { useEffect, useRef, useState, useSyncExternalStore } from 'react'
import { DuelView, hubConnection, pictures, SignalRTransport } from '@duel/duel'
import { Across } from '../foe/Across.tsx'
import { DuelTools } from '../ui/aids/Dev.tsx'
import { settings } from '../settings.ts'
import { context } from '../ui/aids/where.ts'
import { Judged } from '../ui/judge/Judge.tsx'
import { seated } from '../ui/swag/seated.ts'
import { type Came, Ending } from './Ending.tsx'
import { pixels } from './PixelCard.tsx'
import type { Duel } from './world.ts'

// Everything on the table is drawn as it is in the binder.
pictures.art = pixels
pictures.scans = false

/** The duel as it was told, and the card then picked out of three, if one was (Pay). */
export type Told = Came & { take?: { pick: number; name: string } } | undefined

/** A duel being played: the duel client's own screen, on the match the game's server keeps. onOver hears what became of the ante, if that has been told here. */
export default function Table({ duel, onOver, exit = 'Back to the road' }: { duel: Pick<Duel, 'match'> & Partial<Duel>; onOver: (told?: Told) => void; exit?: string }) {
  const [transport, setTransport] = useState<SignalRTransport | null>(null), [error, setError] = useState<string | null>(null), ended = useRef<Told>(undefined)
  useEffect(() => {
    let here = true, clear = () => {}
    hubConnection().then(c => { if (!here) return; const t = new SignalRTransport(c, duel.match, 0); clear = seated(duel, t); setTransport(t) }, () => { if (here) setError('The game\u2019s server isn\u2019t answering.') })
    return () => { here = false; clear() }
  }, [duel.match])
  const { debug } = useSyncExternalStore(settings.subscribe, settings.get)
  // Cards that were revealed are hidden again as the debug mode is switched off.
  useEffect(() => (debug && transport ? () => { if (!settings.get().debug) void transport.setRevealAll(false).catch(() => {}) } : undefined), [debug, transport])
  return (
    <div className="duel-ui at-table">
      {transport ? <DuelView transport={transport} seat={0} staked peek={debug} tools={<DuelTools duel={duel} transport={transport} />} reportExtra={() => ({ game: context('duel') })} onExit={() => onOver(ended.current)} exitLabel={exit}
          ending={duel.id !== undefined ? look => <Ending duel={duel as Duel} exit={exit} onTold={came => { ended.current = came }} onLook={look} onLeave={take => onOver(ended.current && { ...ended.current, take })} /> : undefined} beside={duel.foe ? <Across name={duel.foe} life={duel.them?.life} yours={duel.you?.life} /> : null} />
        : <div className="duel loading">{error ? <div className="modal"><div className="modal-title">{error}</div><p>The duel is kept. Go on with this game from the menu to take it up again.</p></div> : 'Shuffling\u2026'}</div>}
      {/* In a draft nobody plays with cards of their own, so the judge has no business there. */}
      {transport && duel.id !== undefined ? <Judged id={duel.id} onOver={() => onOver()} /> : null}
    </div>
  )
}

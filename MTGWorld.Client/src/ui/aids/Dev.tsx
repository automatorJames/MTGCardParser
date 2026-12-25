import { useState, useSyncExternalStore } from 'react'
import type { DuelTransport } from '@duel/duel'
import type { Duel } from '../../cards/world.ts'
import { settings } from '../../settings.ts'
import { skip } from './skipping.ts'
import './aids.css'

// Buttons for whoever is working on the game, each there only once it has been asked for among the settings.

export function Skip({ duel }: { duel: Pick<Duel, 'id'> }) {
  const { skip: wanted } = useSyncExternalStore(settings.subscribe, settings.get), [failed, setFailed] = useState<string | null>(null)
  return wanted ? <button className="dev-skip" title={failed ?? 'For developers: there was no duel. Nothing is won or lost'} onClick={() => void skip(duel.id).catch(e => setFailed((e as Error).message))}>{failed ?? 'Skip'}</button> : null
}

/** At the table: win or lose at once, by the way duels end anyway, or skip it where there is an ante. */
export function DuelTools({ duel, transport }: { duel: Partial<Duel>; transport: DuelTransport }) {
  const { decide, skip: skips } = useSyncExternalStore(settings.subscribe, settings.get)
  if (!decide && (!skips || duel.id === undefined)) return null
  return (
    <div className="dev-tools">
      {decide ? <button title="For developers: they concede" onClick={() => void transport.endAs?.(true)}>Win</button> : null}
      {decide ? <button title="For developers: you concede" onClick={() => void transport.endAs?.(false)}>Lose</button> : null}
      {duel.id !== undefined ? <Skip duel={{ id: duel.id }} /> : null}
    </div>
  )
}

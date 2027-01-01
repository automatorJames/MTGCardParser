import { lazy, Suspense, useCallback, useEffect, useState } from 'react'
import { useEscape } from '../../cards/hooks.ts'
import { world } from '../../cards/world.ts'
import { type DraftView, hall } from '../../draft/api.ts'
import { records } from '../../draft/records.ts'
import { Choose } from './Choose.tsx'
import { roomNoises } from './noises.ts'
import { Records } from './Records.tsx'
import './room.css'

const Draft = lazy(() => import('../draft/Draft.tsx'))

/** The draft room of the menu: a draft of any set there is, in no game, and the records of every draft there has been, in games too. */
export default function Room({ onHush, onClose }: { onHush: (on: boolean) => void; onClose: () => void }) {
  const [tab, setTab] = useState<'draft' | 'records'>('draft'), [trouble, setTrouble] = useState<string | null>(null), [going, setGoing] = useState<DraftView | null | undefined>(undefined)
  const [drafting, setDrafting] = useState(false), [watching, setWatching] = useState(false), [game, setGame] = useState<ReturnType<typeof roomNoises> | null>(null)
  useEffect(() => { const g = roomNoises(onHush); setGame(g); return () => { g.dispose(); onHush(false) } }, [onHush])
  /** What there is to go on with. One that is over was seen to its end, and its door is shut. */
  const look = useCallback(async () => { let v = await hall.current(); if (v?.phase === 'over') v = await hall.leave(); setGoing(v); return v }, [])
  useEffect(() => {
    let live = true
    void records.practice().then(id => (live ? world.open(id).then(look) : null)).catch(e => { if (live) setTrouble((e as Error).message) })
    return () => { live = false; world.close() }
  }, [look])
  useEscape(() => { if (!drafting && !watching) onClose() })
  const back = () => { setDrafting(false); void look().catch(e => setTrouble((e as Error).message)) }
  if (drafting && game) return <div className="draft-room"><Suspense fallback={<div className="sheet"><p className="trouble">Pulling up a chair…</p></div>}><Draft game={game} onClose={back} open={back} say={() => {}} /></Suspense></div>
  return (
    <div className="draft-room">
      <div className={`sheet room${watching ? ' watching' : ''}`} role="dialog" aria-label="Booster drafts">
        <header>
          <h2>Booster drafts</h2>
          <div className="tabs" role="tablist">
            {([['draft', 'Draft a set'], ['records', 'Records']] as const).map(([key, label]) => <button key={key} role="tab" aria-selected={tab === key} className="tab" onClick={() => setTab(key)}>{label}</button>)}
          </div>
          <span className="grow" />
          <button className="close" onClick={onClose}>Back to the menu</button>
        </header>
        {trouble ? <p className="trouble" role="alert">{trouble}</p> : going === undefined ? <p className="trouble">Setting up the table…</p>
          : tab === 'records' ? <Records onWatch={on => { setWatching(on); onHush(on) }} />
          : <Choose going={going} onGo={() => setDrafting(true)} onLeft={() => void look().catch(e => setTrouble((e as Error).message))} />}
      </div>
    </div>
  )
}

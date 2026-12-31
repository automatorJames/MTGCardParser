import { useCallback, useEffect, useState } from 'react'
import { useAsk } from '../ask'

interface SavedMatch { id: string; savedUtc: string; game: number; bestOf: number; seat: number; seats: { name: string; deck: string }[] }

interface OpenMatch { id: string; phase: string; here: boolean; seats: { index: number; name: string; human: boolean; archetype: string }[] }

/** The matches still being played that nobody is at (the page closed, or lost its place): the way back to them. */
function OpenMatches({ onBack }: { onBack: (matchId: string, seat: number) => void }) {
  const [open, setOpen] = useState<OpenMatch[]>([])
  useEffect(() => {
    const load = () => { fetch('/api/matches').then((x) => (x.ok ? x.json() : [])).then((all: OpenMatch[]) => setOpen(all.filter((m) => !m.here && (m.phase === 'playing' || m.phase === 'sideboarding') && m.seats.some((s) => s.human)))).catch(() => {}) }
    load()
    const timer = setInterval(load, 5000)
    return () => clearInterval(timer)
  }, [])
  if (open.length === 0) return null
  return (
    <div className="saved-matches">
      <h3>Match in progress</h3>
      {open.map((m) => (
        <div key={m.id} className="saved-match">
          <span>{m.seats.map((s) => `${s.name} (${s.archetype})`).join(' vs ')} <span className="hint">it ends when nobody is at it for ten minutes</span></span>
          <button className="link" onClick={() => onBack(m.id, m.seats.find((s) => s.human)!.index)}>Go back to it</button>
        </div>
      ))}
    </div>
  )
}

/** The matches still open, then those saved. */
export function SavedMatches({ onContinue }: { onContinue: (matchId: string, seat: number) => void }) {
  return <><OpenMatches onBack={onContinue} /><KeptMatches onContinue={onContinue} /></>
}

/** The matches left with "Save and leave", to go on with or delete; nothing when there are none. */
function KeptMatches({ onContinue }: { onContinue: (matchId: string, seat: number) => void }) {
  const [saved, setSaved] = useState<SavedMatch[]>([])
  const { ask, asking } = useAsk()
  const [error, setError] = useState<string | null>(null)
  const load = useCallback(() => {
    fetch('/api/saved-matches').then((x) => (x.ok ? x.json() : [])).then(setSaved).catch(() => {})
  }, [])
  useEffect(load, [load])
  if (saved.length === 0) return null
  const go = async (m: SavedMatch) => {
    const answer = await fetch(`/api/saved-matches/${m.id}/continue`, { method: 'POST' })
    if (answer.ok) return onContinue(m.id, Math.max(0, m.seat))
    setError(`It can't be continued${answer.status === 404 ? ': it is no longer there' : `: ${await answer.text()}`}`)
    load()
  }
  const remove = async (m: SavedMatch) => {
    if (!await ask({ title: 'Delete this saved match?', text: m.seats.map((s) => `${s.name} (${s.deck})`).join(' vs '), yes: 'Delete it', no: 'Keep it', grave: true })) return
    await fetch(`/api/saved-matches/${m.id}`, { method: 'DELETE' })
    load()
  }
  return (
    <div className="saved-matches">
      {asking}
      <h3>Saved matches</h3>
      {saved.map((m) => (
        <div key={m.id} className="saved-match">
          <span>{m.seats.map((s) => `${s.name} (${s.deck})`).join(' vs ')}{m.bestOf > 1 ? `, game ${m.game}` : ''} <span className="hint">{new Date(m.savedUtc).toLocaleString()}</span></span>
          <button className="link" onClick={() => void go(m)}>Continue</button>
          <button className="link" onClick={() => void remove(m)}>Delete</button>
        </div>
      ))}
      {error ? <div className="error-text">{error}</div> : null}
    </div>
  )
}

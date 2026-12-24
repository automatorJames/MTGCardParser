import { useCallback, useEffect, useState } from 'react'

interface SavedMatch { id: string; savedUtc: string; game: number; bestOf: number; seat: number; seats: { name: string; deck: string }[] }

/** The matches left with "Save and leave", to go on with or delete; nothing when there are none. */
export function SavedMatches({ onContinue }: { onContinue: (matchId: string, seat: number) => void }) {
  const [saved, setSaved] = useState<SavedMatch[]>([])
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
    if (!window.confirm('Delete this saved match?')) return
    await fetch(`/api/saved-matches/${m.id}`, { method: 'DELETE' })
    load()
  }
  return (
    <div className="saved-matches">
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

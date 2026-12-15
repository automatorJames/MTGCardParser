import { useEffect, useState } from 'react'
import { readList, type ImportResult, type UnknownLine } from './api'
import { total, type DeckEntry } from './deck'

interface ImportDialogProps {
  onImport: (main: DeckEntry[], sideboard: DeckEntry[], replace: boolean) => void
  onClose: () => void
}

/**
 * Pasting a decklist, however it's written: the server reads it as you type and shows what it found, and for each
 * line it couldn't place, the names it might mean (click one to use it) — or leave it out.
 */
export function ImportDialog({ onImport, onClose }: ImportDialogProps) {
  const [text, setText] = useState('')
  const [result, setResult] = useState<ImportResult | null>(null)
  const [error, setError] = useState<string | null>(null)
  // Unknown lines the player resolved by picking a suggestion: line number → name.
  const [picked, setPicked] = useState<Record<number, string>>({})

  useEffect(() => {
    if (!text.trim()) {
      setResult(null)
      return
    }
    const timer = window.setTimeout(() => {
      readList(text).then((r) => { setResult(r); setError(null); setPicked({}) }).catch((e) => setError(String(e)))
    }, 250)
    return () => window.clearTimeout(timer)
  }, [text])

  const resolved = (side: boolean): DeckEntry[] =>
    (result?.unknown ?? []).filter((u) => u.sideboard === side && picked[u.line]).map((u) => ({ name: picked[u.line], count: u.count }))
  const main = [...(result?.main ?? []), ...resolved(false)]
  const sideboard = [...(result?.sideboard ?? []), ...resolved(true)]
  const left = (result?.unknown ?? []).filter((u) => !picked[u.line])

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div className="modal import-dialog" onClick={(e) => e.stopPropagation()}>
        <div className="modal-title">Import a decklist</div>
        <p className="hint">Paste a list in any common form: "4 Lightning Bolt", "4x Bolt", "Bolt x4", MTGO or Arena exports, bullets, set codes, "Sideboard" sections.</p>
        <div className="import-columns">
          <textarea autoFocus rows={18} value={text} onChange={(e) => setText(e.target.value)} placeholder={'4 Lightning Bolt\n4x Goblin Guide (ZEN) 126\n- Monastery Swiftspear x4\n20 Mountain\n\nSideboard\n2 Smash to Smithereens'} />
          <div className="import-result">
            {error ? <div className="error-text">{error}</div> : null}
            {result ? (
              <>
                <div><b>{total(main)}</b> main deck, <b>{total(sideboard)}</b> sideboard</div>
                {result.notes.map((n) => <div key={n} className="hint">{n}</div>)}
                {left.length > 0 ? <div className="problems-title">Not recognized ({left.length})</div> : <div className="ok-note">Every line was recognized</div>}
                {left.map((u) => <Unknown key={u.line} line={u} onPick={(name) => setPicked((p) => ({ ...p, [u.line]: name }))} />)}
                {Object.keys(picked).length > 0 ? <div className="hint">{Object.keys(picked).length} fixed by hand</div> : null}
              </>
            ) : <div className="hint">What the list holds will show here.</div>}
          </div>
        </div>
        <div className="modal-buttons">
          <button onClick={onClose}>Cancel</button>
          <button disabled={!result || main.length + sideboard.length === 0} onClick={() => onImport(main, sideboard, false)} title="Add these cards to the deck being built">Add to deck</button>
          <button className="primary" disabled={!result || main.length + sideboard.length === 0} onClick={() => onImport(main, sideboard, true)}>Replace deck</button>
        </div>
      </div>
    </div>
  )
}

function Unknown({ line, onPick }: { line: UnknownLine; onPick: (name: string) => void }) {
  return (
    <div className="unknown-line">
      <div><span className="hint">line {line.line}{line.sideboard ? ' (sideboard)' : ''}:</span> {line.text}</div>
      {line.suggestions.length > 0 ? (
        <div className="suggestions">Did you mean {line.suggestions.map((s) => <button key={s} className="chip" onClick={() => onPick(s)}>{s}</button>)}</div>
      ) : <div className="hint">No close match; it will be left out.</div>}
    </div>
  )
}

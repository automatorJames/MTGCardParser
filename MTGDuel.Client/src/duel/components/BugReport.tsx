import { useState } from 'react'
import { useDuel, useDuelActions } from '../store'

const CATEGORIES = [
  { key: 'rules', label: 'Rules: the game did something wrong' },
  { key: 'missing', label: "Missing: I couldn't do something I should be able to" },
  { key: 'interface', label: 'Interface: the screen showed or asked something wrong' },
  { key: 'bot', label: 'Bot: it played badly or oddly' },
  { key: 'crash', label: 'Crash or freeze' },
  { key: 'other', label: 'Other' },
]

/**
 * Filing a bug from the duel screen (debug matches). The server saves it with the game exactly as it is now — the
 * whole state, the position in the log, a copy of the log — so it can be replayed to this moment. What the screen
 * knows (the card under the pointer, what's selected, the prompt) goes with it.
 */
export function BugReportDialog({ onClose }: { onClose: (saved?: string) => void }) {
  const actions = useDuelActions()
  const ui = useDuel((s) => s.ui)
  const prompt = useDuel((s) => s.prompt)
  const view = useDuel((s) => s.view)
  const [title, setTitle] = useState('')
  const [description, setDescription] = useState('')
  const [category, setCategory] = useState('rules')
  const [sending, setSending] = useState(false)
  const [error, setError] = useState<string | null>(null)
  // Captured when the dialog opened: the hover and selection are what the player was looking at.
  const [context] = useState(() => ({
    hover: ui.hover,
    hoveredName: ui.hover?.object != null ? view?.objects.find((o) => o.id === ui.hover!.object)?.name ?? null : ui.hover?.cardName ?? null,
    selected: ui.selected,
    attackers: ui.attackers,
    blocks: ui.blocks,
    prompt: prompt ? { seq: prompt.seq, kind: prompt.kind, text: (prompt as { text?: string }).text ?? null } : null,
    turn: view?.turn,
    step: view?.step,
    viewport: { width: window.innerWidth, height: window.innerHeight },
    userAgent: navigator.userAgent,
    localTime: new Date().toString(),
  }))

  const send = async () => {
    setSending(true)
    setError(null)
    try {
      const saved = await actions.transport.reportBug({ title, description, category, client: context })
      onClose(saved.file)
    } catch (e) {
      setError(e instanceof Error ? e.message.replace(/^.*HubException: /, '') : String(e))
      setSending(false)
    }
  }

  return (
    <div className="modal-backdrop" onClick={() => onClose()}>
      <div className="modal bug-report" onClick={(e) => e.stopPropagation()} onKeyDown={(e) => e.stopPropagation()}>
        <div className="modal-title">Report a bug</div>
        <div className="hint">Saved with the game exactly as it is now{context.hoveredName ? `, and the card you were pointing at (${context.hoveredName})` : ''}.</div>
        <select value={category} onChange={(e) => setCategory(e.target.value)}>
          {CATEGORIES.map((c) => <option key={c.key} value={c.key}>{c.label}</option>)}
        </select>
        <input autoFocus placeholder="In a few words" value={title} onChange={(e) => setTitle(e.target.value)} />
        <textarea rows={7} placeholder="What happened, and what you expected instead" value={description} onChange={(e) => setDescription(e.target.value)}
          onKeyDown={(e) => { if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) void send() }} />
        {error ? <div className="error-text">{error}</div> : null}
        <div className="modal-buttons">
          <button onClick={() => onClose()}>Cancel</button>
          <button className="primary" disabled={sending || (!title.trim() && !description.trim())} onClick={() => void send()} title="Ctrl+Enter">{sending ? 'Saving…' : 'Save report'}</button>
        </div>
      </div>
    </div>
  )
}

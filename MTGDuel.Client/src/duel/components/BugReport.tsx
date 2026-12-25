import { useEffect, useState } from 'react'
import { useDuel, useDuelActions } from '../store'
import { REPORT_KINDS, reportKindLabel, type Kind, type ReportKind, WORLD_KIND } from '../reportKinds'
import type { BugReportInput, BugReportSaved } from '../types'

/** A report filed earlier, as the server lists it. */
interface PastReport {
  file: string; title: string; category: string; description: string | null; createdUtc: string
  status: ReportStatus; resolution: string | null; updatedUtc: string | null; reopenNote: string | null
  /** Who filed it, when not a player: "ai-audit" for the game auditor. */
  source?: string | null
}

type ReportStatus = 'open' | 'reopened' | 'addressed' | 'notabug'

/** The statuses, as the dialog names them: open and reopened are the player's to work; addressed and not a bug are closed. */
const STATUS_LABELS: Record<ReportStatus, string> = { open: 'Open', reopened: 'Reopened', addressed: 'Addressed', notabug: 'Not a bug' }
const closed = (status: ReportStatus) => status === 'addressed' || status === 'notabug'
const statusLabel = (status: string) => STATUS_LABELS[status as ReportStatus] ?? status

/** What the past reports list shows: every report, the open and reopened ones, or those of one status. */
type StatusFilter = 'all' | 'unresolved' | ReportStatus
const PAST_FILTER = 'mtgduel.reportFilter'

const when = (utc: string) => new Date(utc).toLocaleString([], { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' })

/**
 * Filing a bug from the duel screen (debug matches). The server saves it with the game exactly as it is now — the
 * whole state, the position in the log, a copy of the log — so it can be replayed to this moment. What the screen
 * knows (the card under the pointer, what's selected, the prompt) goes with it, and in a larger game's duel what that game adds.
 */
export function BugReportDialog({ onClose, extra }: { onClose: (saved?: string) => void; extra?: () => object }) {
  const actions = useDuelActions()
  const ui = useDuel((s) => s.ui)
  const prompt = useDuel((s) => s.prompt)
  const view = useDuel((s) => s.view)
  const larger = useDuel((s) => !!s.status?.aids)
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
    ...extra?.(),
  }))
  return <ReportDialog onClose={onClose} context={context} send={(report) => actions.transport.reportBug(report)} kinds={larger ? [...REPORT_KINDS, WORLD_KIND] : REPORT_KINDS} past={!larger}
    hint={`Saved with the game exactly as it is now${context.hoveredName ? `, and the card you were pointing at (${context.hoveredName})` : ''}.`} />
}

/** The dialog itself, for a larger game to put up outside a duel as well: what goes with the report, how it is sent, and which kinds there are. past: whether earlier reports can be looked at and changed. */
export function ReportDialog({ onClose, context, send: file, kinds, past: listing = false, hint }: {
  onClose: (saved?: string) => void; context: object; send: (report: BugReportInput) => Promise<BugReportSaved>; kinds: readonly Kind[]; past?: boolean; hint: string
}) {
  const [title, setTitle] = useState('')
  const [description, setDescription] = useState('')
  // No kind is preselected: the player chooses, so reports aren't misfiled by default.
  const [category, setCategory] = useState<ReportKind | null>(null)
  const kind = kinds.find((k) => k.key === category)
  const [sending, setSending] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [opened, setOpened] = useState<PastReport | null>(null)
  const [editing, setEditing] = useState(false)
  // In the edit: the status the report will have (a closed one defaults to reopened) and the note reopening may carry.
  const [status, setStatus] = useState<ReportStatus>('open')
  const [note, setNote] = useState('')
  const edit = () => {
    if (!opened) return
    setEditing(true)
    setStatus(closed(opened.status) ? 'reopened' : opened.status)
    setNote(opened.status === 'reopened' ? opened.reopenNote ?? '' : '')
  }
  // Reopened is offered for a closed report (or one already reopened); open isn't, for those (reopened says more).
  const statusChoices = (Object.keys(STATUS_LABELS) as ReportStatus[]).filter((x) =>
    !opened ? false : x === 'reopened' ? closed(opened.status) || opened.status === 'reopened' : x === 'open' ? !closed(opened.status) && opened.status !== 'reopened' : true)
  // Cancel with words written asks first; clicking outside does nothing.
  const [confirming, setConfirming] = useState(false)
  const dirty = (!opened || editing) && !!(title.trim() || description.trim())
  const cancel = () => (dirty ? setConfirming(true) : onClose())

  // Reports filed before: a table under "Past reports"; one picked fills the dialog read-only, ✎ makes it editable, and
  // saving an addressed one opens it again.
  const [past, setPast] = useState<PastReport[] | null>(null)
  const [showPast, setShowPast] = useState(false)
  // The list is filtered by status (kept in this browser); words typed search every report, whatever its status.
  const [statusFilter, setStatusFilter] = useState<StatusFilter>(() => (localStorage.getItem(PAST_FILTER) as StatusFilter | null) ?? 'all')
  const [query, setQuery] = useState('')
  const words = query.trim().toLowerCase().split(/\s+/).filter(Boolean)
  const listed = (past ?? []).filter((x) => words.length > 0
    ? words.every((w) => [x.title, x.description, x.resolution, x.reopenNote, x.category].some((f) => f?.toLowerCase().includes(w)))
    : statusFilter === 'all' || (statusFilter === 'unresolved' ? !closed(x.status) : x.status === statusFilter))
  const readOnly = !!opened && !editing
  useEffect(() => {
    if (showPast && past === null) fetch('/api/reports').then((x) => x.json()).then(setPast).catch(() => setPast([]))
  }, [showPast, past])
  const open = (report: PastReport) => {
    setOpened(report); setEditing(false); setShowPast(false); setError(null)
    setTitle(report.title ?? ''); setDescription(report.description ?? '')
    setCategory([...REPORT_KINDS, WORLD_KIND].find((k) => k.key === report.category)?.key ?? null)
  }
  const fresh = () => { setOpened(null); setEditing(false); setTitle(''); setDescription(''); setCategory(null); setError(null) }
  const saveEdit = async () => {
    if (!opened || !category) return
    setSending(true)
    setError(null)
    try {
      const response = await fetch(`/api/reports/${encodeURIComponent(opened.file)}`, {
        method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ title, description, category, status, note: status === 'reopened' ? note : null }),
      })
      if (!response.ok) throw new Error(await response.text())
      const saved = (await response.json()) as PastReport
      setOpened(saved); setEditing(false); setPast(null)
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e))
    } finally {
      setSending(false)
    }
  }

  const send = async () => {
    if (opened) { await saveEdit(); return }
    if (!category) {
      setError('Choose what kind of report this is.')
      return
    }
    setSending(true)
    setError(null)
    try {
      const saved = await file({ title, description, category, client: context })
      onClose(saved.file)
    } catch (e) {
      setError(e instanceof Error ? e.message.replace(/^.*HubException: /, '') : String(e))
      setSending(false)
    }
  }

  return (
    // A pane down the left edge, the whole height of the screen, the board left in view beside it.
    <div className="report-dock">
      <div className="modal bug-report" onClick={(e) => e.stopPropagation()}
        onKeyDown={(e) => {
          e.stopPropagation()
          if (e.key === 'Escape') { e.preventDefault(); cancel(); return }
          // Alt+1/2/3 picks a kind from anywhere in the dialog.
          const picked = e.altKey && !readOnly ? kinds.find((k) => k.keyHint === e.key) : undefined
          if (picked) { e.preventDefault(); setCategory(picked.key); setError(null) }
        }}>
        <div className="modal-title report-title">
          <span className="report-heading">
            {opened ? opened.title || '(untitled)' : 'Report an issue'}
          </span>
          {opened ? <button className="report-new" onClick={fresh}>New report</button> : null}
          {listing ? <button className={`report-past-toggle${showPast ? ' open' : ''}`} onClick={() => setShowPast(!showPast)}>Past reports ▾</button> : null}
        </div>
        {showPast ? (
          <>
          <div className="report-past-filter">
            <select value={statusFilter} aria-label="Show reports with status" disabled={words.length > 0}
              onChange={(e) => { const f = e.target.value as StatusFilter; setStatusFilter(f); localStorage.setItem(PAST_FILTER, f) }}>
              <option value="all">All statuses</option>
              <option value="unresolved">Open or reopened</option>
              {(Object.keys(STATUS_LABELS) as ReportStatus[]).map((x) => <option key={x} value={x}>{STATUS_LABELS[x]}</option>)}
            </select>
            <input type="search" placeholder="Search all reports" value={query} onChange={(e) => setQuery(e.target.value)} aria-label="Search all reports"
              onKeyDown={(e) => { if (e.key === 'Escape' && query) { e.stopPropagation(); setQuery('') } }} />
            {past ? <span className="hint">{listed.length} of {past.length}</span> : null}
          </div>
          <div className="report-past">
            {past === null ? <div className="hint">Loading…</div> : past.length === 0 ? <div className="hint">No reports yet.</div> : listed.length === 0 ? <div className="hint">No report matches.</div> : (
              <table>
                <thead><tr><th>Filed</th><th>Kind</th><th>Title</th><th>Status</th></tr></thead>
                <tbody>
                  {listed.map((x) => (
                    <tr key={x.file} className={opened?.file === x.file ? 'chosen' : ''} onClick={() => open(x)} title={x.resolution ?? undefined}>
                      <td>{when(x.createdUtc)}</td>
                      <td>{reportKindLabel(x.category)}</td>
                      <td>{x.source ? <span className="report-source" title="Filed by the game auditor (an AI reading saved games), not a player">AI</span> : null}{x.title}</td>
                      <td className={`report-status ${x.status}`}>{statusLabel(x.status)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </div>
          </>
        ) : null}
        {opened ? (
          <div className="hint report-opened">
            Filed {when(opened.createdUtc)}{opened.updatedUtc ? `, edited ${when(opened.updatedUtc)}` : ''} · <span className={`report-status ${opened.status}`}>{statusLabel(opened.status)}</span>
            {opened.resolution ? <> — {opened.resolution}</> : null}
            {opened.status === 'reopened' && opened.reopenNote ? <> — “{opened.reopenNote}”</> : null}
            {readOnly ? <button className="report-edit" title="Edit this report" onClick={edit}>✎ Edit</button> : null}
          </div>
        ) : (
          <div className="hint">{hint}</div>
        )}
        <div className="report-kinds" role="radiogroup" aria-label="Kind of report" style={kinds.length % 2 === 0 ? { gridTemplateColumns: '1fr 1fr' } : undefined}>
          {kinds.map((k) => (
            <button key={k.key} type="button" role="radio" aria-checked={category === k.key} title={`Alt+${k.keyHint}`} disabled={readOnly}
              className={`report-kind${category === k.key ? ' chosen' : ''}`} onClick={() => { setCategory(k.key); setError(null) }}>
              <span className="report-kind-label">{k.label}</span>
              <span className="report-kind-hint">{k.hint}</span>
            </button>
          ))}
        </div>
        <input autoFocus placeholder="In a few words" readOnly={readOnly} value={title} onChange={(e) => setTitle(e.target.value)} />
        <textarea rows={7} className="report-description" readOnly={readOnly} placeholder={kind?.placeholder ?? 'What happened, and what you expected instead'} value={description} onChange={(e) => setDescription(e.target.value)}
          onKeyDown={(e) => { if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) void send() }} />
        {editing && opened ? (
          <div className="report-status-edit">
            <div className="report-status-choices" role="radiogroup" aria-label="Status">
              <span>Status</span>
              {statusChoices.map((x) => (
                <button key={x} type="button" role="radio" aria-checked={status === x} className={`report-status-choice ${x}${status === x ? ' chosen' : ''}`} onClick={() => setStatus(x)}>
                  {STATUS_LABELS[x]}
                </button>
              ))}
            </div>
            {status === 'reopened' ? (
              <textarea rows={2} className="report-reopen-note" placeholder="Why it isn't addressed (optional)" value={note} onChange={(e) => setNote(e.target.value)} />
            ) : null}
          </div>
        ) : null}
        {error ? <div className="error-text">{error}</div> : null}
        {confirming ? (
          <div className="discard-confirm">
            Discard this report?
            <button onClick={() => onClose()}>Discard</button>
            <button className="primary" autoFocus onClick={() => setConfirming(false)}>Keep editing</button>
          </div>
        ) : null}
        <div className="modal-buttons">
          <button onClick={cancel}>{readOnly ? 'Close' : 'Cancel'}</button>
          {readOnly ? null : (
            <button className="primary" disabled={sending || !category || (!title.trim() && !description.trim())} onClick={() => void send()} title="Ctrl+Enter">
              {sending ? 'Saving' : opened ? 'Save changes' : 'Save report'}
            </button>
          )}
        </div>
      </div>
    </div>
  )
}

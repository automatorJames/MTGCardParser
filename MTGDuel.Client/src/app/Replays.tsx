import { useEffect, useMemo, useState } from 'react'
import { DuelView } from '../duel'
import { ReplayTransport, type ReplayFrame } from '../duel/replay'
import { reportKindLabel } from '../duel/reportKinds'

interface LogFile { name: string; length: number; modified: string }
interface Report { file: string; title: string; category: string; matchId: string; gameNumber: number; turn: number; createdUtc: string }

/**
 * Saved games and bug reports: pick one to step through, from either seat, optionally with every hidden card shown.
 * A report opens at the moment it was filed (its copy of the log ends there).
 */
export function ReplayBrowser({ file, onOpen, onExit }: { file?: string; onOpen: (file: string) => void; onExit: () => void }) {
  const [files, setFiles] = useState<LogFile[]>([])
  const [reports, setReports] = useState<Report[]>([])
  useEffect(() => {
    fetch('/api/logs').then((x) => x.json()).then(setFiles).catch(() => {})
    fetch('/api/reports').then((x) => x.json()).then(setReports).catch(() => {})
  }, [])
  if (file) return <ReplayViewer file={file} onExit={() => { window.location.hash = '#/replays' }} />
  return (
    <div className="setup replays">
      <h1>Saved games</h1>
      <button className="link" onClick={onExit}>← Back to setup</button>
      <table className="replay-list">
        <thead><tr><th>Game</th><th>Size</th><th>Saved</th></tr></thead>
        <tbody>
          {files.map((f) => (
            <tr key={f.name} onClick={() => onOpen(f.name)}>
              <td>{f.name}</td><td>{Math.round(f.length / 1024)} KB</td><td>{new Date(f.modified).toLocaleString()}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {files.length === 0 ? <p className="hint">No games saved yet.</p> : null}
      {reports.length > 0 ? (
        <>
          <h1>Bug reports</h1>
          <table className="replay-list">
            <thead><tr><th>Report</th><th>Kind</th><th>Game</th><th>Filed</th></tr></thead>
            <tbody>
              {reports.map((r) => (
                <tr key={r.file} onClick={() => onOpen(r.file.replace(/\.json$/, '.log.jsonl'))} title={r.file}>
                  <td>{r.title}</td><td>{reportKindLabel(r.category)}</td><td>{r.matchId} game {r.gameNumber}, turn {r.turn}</td><td>{new Date(r.createdUtc).toLocaleString()}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      ) : null}
    </div>
  )
}

function ReplayViewer({ file, onExit }: { file: string; onExit: () => void }) {
  const [seat, setSeat] = useState(0)
  const [reveal, setReveal] = useState(true)
  const [frames, setFrames] = useState<ReplayFrame[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [at, setAt] = useState(0)
  useEffect(() => {
    setFrames(null)
    fetch(`/api/replays/${encodeURIComponent(file)}?seat=${seat}&reveal=${reveal}`)
      .then(async (x) => (x.ok ? x.json() : Promise.reject(await x.text())))
      // A bug report's log ends where it was filed: open there.
      .then((f: ReplayFrame[]) => { setFrames(f); setAt(file.endsWith('.log.jsonl') ? Math.max(0, f.length - 1) : 0) })
      .catch((e) => setError(String(e)))
  }, [file, seat, reveal])
  const transport = useMemo(() => (frames ? new ReplayTransport(frames) : null), [frames])
  useEffect(() => { transport?.seek(at) }, [transport, at])
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (!frames) return
      if (e.key === 'ArrowRight') setAt((x) => Math.min(frames.length - 1, x + 1))
      if (e.key === 'ArrowLeft') setAt((x) => Math.max(0, x - 1))
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [frames])

  if (error) return <div className="duel loading">{error} <button onClick={onExit}>Back</button></div>
  if (!transport || !frames) return <div className="duel loading">Replaying {file}…</div>
  const frame = frames[at]
  return (
    <div className="replay">
      <div className="replay-bar">
        <button onClick={onExit}>←</button>
        <button onClick={() => setAt(0)}>⏮</button>
        <button onClick={() => setAt(Math.max(0, at - 1))}>◀</button>
        <input type="range" min={0} max={frames.length - 1} value={at} onChange={(e) => setAt(Number(e.target.value))} />
        <button onClick={() => setAt(Math.min(frames.length - 1, at + 1))}>▶</button>
        <button onClick={() => setAt(frames.length - 1)}>⏭</button>
        <span className="replay-pos">{at + 1}/{frames.length} · turn {frame.view.turn} · {frame.description}</span>
        <label>Seat <select value={seat} onChange={(e) => setSeat(Number(e.target.value))}><option value={0}>0</option><option value={1}>1</option></select></label>
        <label><input type="checkbox" checked={reveal} onChange={(e) => setReveal(e.target.checked)} /> Reveal all</label>
      </div>
      <DuelView transport={transport} seat={seat} />
    </div>
  )
}

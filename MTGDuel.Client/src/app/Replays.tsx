import { useEffect, useState } from 'react'
import { ReplayView, type ReplayFrame } from '../duel'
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
  const load = async (seat: number, reveal: boolean): Promise<ReplayFrame[]> => {
    const answer = await fetch(`/api/replays/${encodeURIComponent(file)}?seat=${seat}&reveal=${reveal}`)
    if (!answer.ok) throw new Error(await answer.text())
    return answer.json() as Promise<ReplayFrame[]>
  }
  // A bug report's log ends where it was filed: open there.
  return <ReplayView game={file} load={load} onExit={onExit} seats revealed atEnd={file.endsWith('.log.jsonl')} />
}

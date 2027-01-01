import { useEffect, useMemo, useRef, useState, type ReactNode } from 'react'
import { CardSlot } from './components/Board'
import { DuelView } from './DuelView'
import { ReplayTransport, type ReplayFrame } from './replay'
import { useDuel } from './store'

/** How long a frame is shown while the game plays by itself, in ms, by the speeds there are. */
const PACE = { Slow: 1800, Normal: 900, Fast: 350 } as const

/** What the opponent holds, in a row over the table. */
function OtherHand() {
  const view = useDuel((s) => s.view)
  const other = view?.players.find((p) => p.id !== view.viewer)
  if (!view || !other) return null
  const cards = other.hand.map((id) => view.objects.find((o) => o.id === id)).filter((o) => !!o)
  return (
    <div className="replay-hand" aria-label={`The hand of ${other.name}`}>
      <span>{other.name} holds{cards.length ? '' : ' nothing'}</span>
      {cards.map((o) => <CardSlot key={o.id} object={o} width={84} />)}
    </div>
  )
}

interface ReplayViewProps {
  /** Which game it is: another is fetched when this changes. */
  game: string | number
  /** Fetches the game as a seat saw it, or with every card open. */
  load: (seat: number, reveal: boolean) => Promise<ReplayFrame[]>
  onExit: () => void
  exitLabel?: string
  /** What stands in the bar before the place in the game. */
  title?: ReactNode
  /** Whether it can be seen from the other seat as well. */
  seats?: boolean
  revealed?: boolean
  atEnd?: boolean
}

/** A saved game to step through: with the buttons, the slider or the arrow keys, or by itself. */
export function ReplayView({ game, load, onExit, exitLabel, title, seats, revealed = false, atEnd }: ReplayViewProps) {
  const [seat, setSeat] = useState(0)
  const [reveal, setReveal] = useState(revealed)
  const [frames, setFrames] = useState<ReplayFrame[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [at, setAt] = useState(0)
  const [pace, setPace] = useState<keyof typeof PACE>('Normal')
  const [playing, setPlaying] = useState(false)
  const loading = useRef(load), place = useRef<number | null>(null)
  loading.current = load
  useEffect(() => {
    let live = true
    setFrames(null)
    setError(null)
    loading.current(seat, reveal).then((f) => {
      if (!live) return
      setFrames(f)
      // Seen from elsewhere, it stays about where it was: there are other frames then.
      setAt(Math.round((f.length - 1) * (place.current ?? (atEnd ? 1 : 0))))
    }, (e) => { if (live) setError(e instanceof Error ? e.message : String(e)) })
    return () => { live = false }
  }, [game, seat, reveal, atEnd])
  const transport = useMemo(() => (frames?.length ? new ReplayTransport(frames) : null), [frames])
  const last = (frames?.length ?? 1) - 1
  useEffect(() => { transport?.seek(at); if (frames) place.current = last > 0 ? at / last : 0 }, [transport, frames, at, last])
  useEffect(() => {
    if (!playing || !frames) return
    if (at >= last) { setPlaying(false); return }
    const t = window.setTimeout(() => setAt((x) => Math.min(last, x + 1)), PACE[pace])
    return () => window.clearTimeout(t)
  }, [playing, frames, at, last, pace])
  const go = (to: number) => { setPlaying(false); setAt(Math.max(0, Math.min(last, to))) }
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (!frames) return
      if (e.key === 'ArrowRight') { e.preventDefault(); setPlaying(false); setAt((x) => Math.min(last, x + 1)) }
      if (e.key === 'ArrowLeft') { e.preventDefault(); setPlaying(false); setAt((x) => Math.max(0, x - 1)) }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [frames, last])

  if (error) return <div className="duel loading"><div className="modal"><div className="modal-title">{error}</div><button className="primary" onClick={onExit}>{exitLabel ?? 'Back'}</button></div></div>
  if (!transport || !frames) return <div className="duel loading">Setting the game up again…</div>
  const frame = frames[Math.min(at, last)]
  return (
    <div className="replay">
      <div className="replay-bar">
        <button onClick={onExit}>← {exitLabel ?? 'Back'}</button>
        {title}
        <button onClick={() => go(0)} title="To the beginning" aria-label="To the beginning">⏮</button>
        <button onClick={() => go(at - 1)} disabled={at === 0} title="Back (left arrow)" aria-label="Back">◀</button>
        <button className="replay-play" onClick={() => { if (at >= last) setAt(0); setPlaying((x) => !x) }}>{playing ? 'Pause' : 'Play'}</button>
        <button onClick={() => go(at + 1)} disabled={at >= last} title="On (right arrow)" aria-label="On">▶</button>
        <button onClick={() => go(last)} title="To the end" aria-label="To the end">⏭</button>
        <input type="range" aria-label="Place in the game" min={0} max={last} value={at} onChange={(e) => go(Number(e.target.value))} />
        <select aria-label="Speed" value={pace} onChange={(e) => setPace(e.target.value as keyof typeof PACE)}>{Object.keys(PACE).map((x) => <option key={x}>{x}</option>)}</select>
        <span className="replay-pos">{at + 1}/{last + 1} · turn {frame.view.turn} · {frame.description}</span>
        {seats ? <label>Seat <select value={seat} onChange={(e) => setSeat(Number(e.target.value))}><option value={0}>0</option><option value={1}>1</option></select></label> : null}
        <label><input type="checkbox" checked={reveal} onChange={(e) => setReveal(e.target.checked)} /> Show both hands</label>
      </div>
      <DuelView transport={transport} seat={seat} beside={reveal ? <OtherHand /> : null} />
    </div>
  )
}

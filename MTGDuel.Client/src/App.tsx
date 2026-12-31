import { useEffect, useState } from 'react'
import { DuelView, hubConnection, SignalRTransport, WatchTransport, type DuelTransport } from './duel'
import { SetupScreen } from './app/SetupScreen'
import { ReplayBrowser } from './app/Replays'
import { PlaytestDashboard } from './app/Playtest'
import { DeckBuilder } from './decks/DeckBuilder'
import { useAsk } from './ask'

type Route = { page: 'setup' } | { page: 'match'; id: string; seat: number; watch?: boolean } | { page: 'replays'; file?: string } | { page: 'decks'; id?: string } | { page: 'playtest' }

function parse(hash: string): Route {
  const match = hash.match(/^#\/(match|watch)\/([^/]+)\/(\d+)/)
  if (match) return { page: 'match', id: match[2], seat: Number(match[3]), watch: match[1] === 'watch' }
  if (hash.startsWith('#/playtest')) return { page: 'playtest' }
  const replay = hash.match(/^#\/replays(?:\/(.+))?/)
  if (replay) return { page: 'replays', file: replay[1] ? decodeURIComponent(replay[1]) : undefined }
  const decks = hash.match(/^#\/decks(?:\/(.+))?/)
  if (decks) return { page: 'decks', id: decks[1] ? decodeURIComponent(decks[1]) : undefined }
  return { page: 'setup' }
}

/** The shell around the duel: setup, the match itself (#/match/id/seat survives a reload), saved games, and the deck builder. */
export default function App() {
  const [route, setRoute] = useState<Route>(() => parse(window.location.hash))
  useEffect(() => {
    const onHash = () => setRoute(parse(window.location.hash))
    window.addEventListener('hashchange', onHash)
    return () => window.removeEventListener('hashchange', onHash)
  }, [])
  const go = (hash: string) => { window.location.hash = hash }

  switch (route.page) {
    case 'match':
      return <LiveMatch key={`${route.id}/${route.seat}/${route.watch}`} id={route.id} seat={route.seat} watch={route.watch} onExit={() => go(route.watch ? '#/playtest' : '')} />
    case 'playtest':
      return <PlaytestDashboard onExit={() => go('')} onWatch={(id) => go(`#/watch/${id}/0`)} />
    case 'decks':
      return <DeckBuilder deckId={route.id} onOpen={(id) => go(id ? `#/decks/${encodeURIComponent(id)}` : '#/decks')} onExit={() => go('')} />
    case 'replays':
      return <ReplayBrowser file={route.file} onOpen={(f) => go(`#/replays/${encodeURIComponent(f)}`)} onExit={() => go('')} />
    default:
      return <SetupScreen onStart={(id, seat) => go(`#/match/${id}/${seat}`)} onReplays={() => go('#/replays')} onDecks={(id) => go(id ? `#/decks/${encodeURIComponent(id)}` : '#/decks')} onPlaytest={() => go('#/playtest')} />
  }
}

/** A match played from this page, or (watch) one seat of it followed without playing: an AI playtest from the dashboard. */
function LiveMatch({ id, seat, watch, onExit }: { id: string; seat: number; watch?: boolean; onExit: () => void }) {
  const [transport, setTransport] = useState<DuelTransport | null>(null)
  const [error, setError] = useState<string | null>(null)
  const { ask, asking } = useAsk()
  useEffect(() => {
    hubConnection().then((c) => setTransport(watch ? new WatchTransport(c, id, seat) : new SignalRTransport(c, id, seat))).catch((e) => setError(String(e)))
  }, [id, seat, watch])
  if (error) return <div className="duel loading">{error}</div>
  if (!transport) return <div className="duel loading">Connecting…</div>
  // (A match that's over has nothing to save: it's just left.)
  const save = async () => {
    try {
      if (!(await transport.saveAndLeave!())) await transport.leave()
      onExit()
    } catch (e) {
      void ask({ title: "The match couldn't be saved", text: e instanceof Error ? e.message : String(e), yes: 'Go on playing' })
    }
  }
  return <>
    <DuelView transport={transport} seat={seat} onExit={() => { void transport.leave().catch(() => {}); onExit() }} onSave={watch ? undefined : () => void save()} />
    {asking}
  </>
}

import { useEffect, useState } from 'react'
import { DuelView, hubConnection, SignalRTransport, type DuelTransport } from './duel'
import { SetupScreen } from './app/SetupScreen'
import { ReplayBrowser } from './app/Replays'
import { DeckBuilder } from './decks/DeckBuilder'

type Route = { page: 'setup' } | { page: 'match'; id: string; seat: number } | { page: 'replays'; file?: string } | { page: 'decks'; id?: string }

function parse(hash: string): Route {
  const match = hash.match(/^#\/match\/([^/]+)\/(\d+)/)
  if (match) return { page: 'match', id: match[1], seat: Number(match[2]) }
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
      return <LiveMatch key={`${route.id}/${route.seat}`} id={route.id} seat={route.seat} onExit={() => go('')} />
    case 'decks':
      return <DeckBuilder deckId={route.id} onOpen={(id) => go(id ? `#/decks/${encodeURIComponent(id)}` : '#/decks')} onExit={() => go('')} />
    case 'replays':
      return <ReplayBrowser file={route.file} onOpen={(f) => go(`#/replays/${encodeURIComponent(f)}`)} onExit={() => go('')} />
    default:
      return <SetupScreen onStart={(id, seat) => go(`#/match/${id}/${seat}`)} onReplays={() => go('#/replays')} onDecks={(id) => go(id ? `#/decks/${encodeURIComponent(id)}` : '#/decks')} />
  }
}

function LiveMatch({ id, seat, onExit }: { id: string; seat: number; onExit: () => void }) {
  const [transport, setTransport] = useState<DuelTransport | null>(null)
  const [error, setError] = useState<string | null>(null)
  useEffect(() => {
    hubConnection().then((c) => setTransport(new SignalRTransport(c, id, seat))).catch((e) => setError(String(e)))
  }, [id, seat])
  if (error) return <div className="duel loading">{error}</div>
  if (!transport) return <div className="duel loading">Connecting…</div>
  return <DuelView transport={transport} seat={seat} onExit={() => { void transport.leave().catch(() => {}); onExit() }} />
}

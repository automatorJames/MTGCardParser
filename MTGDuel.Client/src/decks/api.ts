import type { Deck, DeckEntry } from './deck'

// The server's saved decks and list reader (MTGDuel.Server/Decks: UserDecks.cs, DeckText.cs).

/** `set`: the one set all its cards were printed in (reprints count), if any. `format`: what it was built for (an imported net deck's). */
export interface DeckSummary { id: string; name: string; mainCount: number; sideboardCount: number; colors: string[]; modifiedUtc: string; problems: string[]; set?: string | null; setName?: string | null; format?: string | null; tags?: string[] | null }

/**
 * Whether the deck lists show the decks the agents' bot playtests draw from (tagged `bot-playtest`, as imported net decks
 * are): off, the server leaves them out of the list (and doesn't check them). Kept for the next visit.
 */
const BOT_DECKS = 'mtgduel.showBotDecks'
export const savedShowBotDecks = () => localStorage.getItem(BOT_DECKS) === 'true'
export const saveShowBotDecks = (show: boolean) => localStorage.setItem(BOT_DECKS, String(show))

interface SavedDeck { id: string; name: string; main: DeckEntry[]; sideboard: DeckEntry[]; notes: string }

export interface UnknownLine { line: number; text: string; name: string; count: number; sideboard: boolean; suggestions: string[] }
export interface ImportResult { main: DeckEntry[]; sideboard: DeckEntry[]; unknown: UnknownLine[]; notes: string[] }

async function json<T>(response: Response): Promise<T> {
  if (!response.ok) {
    const body = await response.json().catch(() => null) as { error?: string } | null
    throw new Error(body?.error ?? `${response.status} ${response.statusText}`)
  }
  return response.json() as Promise<T>
}

/** The saved decks; the bot playtests' too when `bots`. */
export const listDecks = (bots = false) => fetch(`/api/mydecks${bots ? '?bots=true' : ''}`).then((x) => json<DeckSummary[]>(x))

export async function getDeck(id: string): Promise<{ deck: Deck; problems: string[] }> {
  const { deck, problems } = await json<{ deck: SavedDeck; problems: string[] }>(await fetch(`/api/mydecks/${encodeURIComponent(id)}`))
  return { deck: { id: deck.id, name: deck.name, main: deck.main, sideboard: deck.sideboard, notes: deck.notes ?? '' }, problems }
}

/** Saves a deck (new, or under its id, renamed if its name changed); returns it with its new id. */
export async function saveDeck(deck: Deck): Promise<{ deck: Deck; problems: string[] }> {
  const body = JSON.stringify({ name: deck.name, main: deck.main, sideboard: deck.sideboard, notes: deck.notes })
  const response = await fetch(deck.id ? `/api/mydecks/${encodeURIComponent(deck.id)}` : '/api/mydecks', {
    method: deck.id ? 'PUT' : 'POST',
    headers: { 'Content-Type': 'application/json' },
    body,
  })
  const saved = await json<{ deck: SavedDeck; problems: string[] }>(response)
  return { deck: { ...deck, id: saved.deck.id, name: saved.deck.name }, problems: saved.problems }
}

export async function deleteDeck(id: string) {
  const response = await fetch(`/api/mydecks/${encodeURIComponent(id)}`, { method: 'DELETE' })
  if (!response.ok && response.status !== 404) throw new Error(`${response.status} ${response.statusText}`)
}

export const readList = (text: string) =>
  fetch('/api/import', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ text }) }).then((x) => json<ImportResult>(x))

import type { Deck, DeckEntry } from './deck'

// The server's saved decks and list reader (MTGDuel.Server/Decks: UserDecks.cs, DeckText.cs).

/** `set`: the one set all its cards were printed in (reprints count), if any. `format`: what it was built for (an imported net deck's). */
export interface DeckSummary { id: string; name: string; mainCount: number; sideboardCount: number; colors: string[]; modifiedUtc: string; problems: string[]; set?: string | null; setName?: string | null; format?: string | null; tags?: string[] | null }

/**
 * Which saved decks a list shows: the player's own playtesting decks (every deck not tagged for the bot playtests), the
 * decks the agents' bot playtests draw from (tagged `bot-playtest`, as imported net decks are), or all of them.
 */
export type DeckGroup = 'human' | 'bot' | 'all'
export const DECK_GROUPS: { group: DeckGroup; label: string }[] = [
  { group: 'human', label: 'Human playtesting' },
  { group: 'bot', label: 'Bot playtesting' },
  { group: 'all', label: 'All decks' },
]
const DECK_GROUP = 'mtgduel.deckGroup'
export const isBotDeck = (d: DeckSummary) => d.tags?.includes('bot-playtest') ?? false
export const inGroup = (group: DeckGroup) => (d: DeckSummary) => group === 'all' || (group === 'bot') === isBotDeck(d)
/** The group last chosen (on the setup screen or in the deck builder), kept for the next visit. */
export const savedDeckGroup = (): DeckGroup => {
  const saved = localStorage.getItem(DECK_GROUP)
  return saved === 'bot' || saved === 'all' ? saved : 'human'
}
export const saveDeckGroup = (group: DeckGroup) => localStorage.setItem(DECK_GROUP, group)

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

export const listDecks = () => fetch('/api/mydecks').then((x) => json<DeckSummary[]>(x))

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

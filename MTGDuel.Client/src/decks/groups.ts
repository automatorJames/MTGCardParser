// Deck groups: a named set of saved decks the setup screen can be narrowed to (MTGDuel.Server/Decks/DeckGroups.cs).

export interface DeckGroup { id: string; name: string; deckIds: string[] }

/** What a filter looks at. */
export interface Filtered { name: string; setName?: string | null; tags?: string[] | null }

/** Whether a deck answers to a filter: every word of it somewhere in the deck's name, set or tags ("dsk curated", "pauper red"); a word after a minus nowhere. */
export function matches(deck: Filtered, filter: string): boolean {
  const text = [deck.name, deck.setName ?? '', ...(deck.tags ?? [])].join(' ').toLowerCase()
  return filter.toLowerCase().split(/\s+/).filter((w) => w && w !== '-')
    .every((w) => w.startsWith('-') ? !text.includes(w.slice(1)) : text.includes(w))
}

/** The decks of a group, or all of them with none. */
export function inGroup<T extends { id: string }>(decks: T[], group: DeckGroup | null | undefined): T[] {
  if (!group) return decks
  const ids = new Set(group.deckIds)
  return decks.filter((d) => ids.has(d.id))
}

async function json<T>(response: Response): Promise<T> {
  if (!response.ok) {
    const body = await response.json().catch(() => null) as { error?: string } | null
    throw new Error(body?.error ?? `${response.status} ${response.statusText}`)
  }
  return response.json() as Promise<T>
}

export const listGroups = () => fetch('/api/deckgroups').then((x) => json<DeckGroup[]>(x))

export const saveGroup = (group: { id: string | null; name: string; deckIds: string[] }) =>
  fetch(group.id ? `/api/deckgroups/${encodeURIComponent(group.id)}` : '/api/deckgroups', {
    method: group.id ? 'PUT' : 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ name: group.name, deckIds: group.deckIds }),
  }).then((x) => json<DeckGroup>(x))

export async function deleteGroup(id: string) {
  const response = await fetch(`/api/deckgroups/${encodeURIComponent(id)}`, { method: 'DELETE' })
  if (!response.ok && response.status !== 404) throw new Error(`${response.status} ${response.statusText}`)
}

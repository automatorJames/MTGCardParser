// The game log's lines in parts, for colouring: pure, so the tests can run it without the store.

const ZONE_WORDS = ['the battlefield', 'battlefield', 'a graveyard', 'graveyard', 'exile', 'exiled', 'hand', 'library', 'the stack']

/** The line cut into plain text and named parts: "you", "opponent", "card", "zone", "amount". */
export function logParts(text: string, cards: string[], opponents: string[]): { text: string; kind?: string }[] {
  const escape = (s: string) => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
  const named = [...cards.map((x) => [x, 'card']), ...opponents.map((x) => [x, 'opponent']), ['You', 'you'], ...ZONE_WORDS.map((x) => [x, 'zone'])] as [string, string][]
  named.sort((a, b) => b[0].length - a[0].length)
  const kindOf = new Map(named.map(([t, k]) => [t, k]))
  // Names whole (not inside another word); amounts as "3 damage", "2 life", a life total "(14)".
  const pattern = new RegExp(`(${[...named.map(([t]) => `\\b${escape(t)}\\b`), '\\d+ (?:damage|life)', '\\(-?\\d+\\)'].join('|')})`, 'g')
  const parts: { text: string; kind?: string }[] = []
  let at = 0
  for (const m of text.matchAll(pattern)) {
    if (m.index! > at) parts.push({ text: text.slice(at, m.index) })
    parts.push({ text: m[0], kind: kindOf.get(m[0]) ?? 'amount' })
    at = m.index! + m[0].length
  }
  if (at < text.length) parts.push({ text: text.slice(at) })
  return parts
}

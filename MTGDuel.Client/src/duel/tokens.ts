// Token art: Scryfall's token printings, one for each kind of token (tokens.json, written by tools/sync_card_art.py).

/** One kind of token as Scryfall prints it: its colors as letters, its power and toughness as printed, its art under /assets. */
export interface TokenArt { colors: string[]; power?: string | null; toughness?: string | null; typeLine?: string; set?: string; number?: string; art: string }

export type TokenIndex = Record<string, TokenArt[]>

const LETTER: Record<string, string> = { White: 'W', Blue: 'U', Black: 'B', Red: 'R', Green: 'G' }

/**
 * The art for a token: of the kinds printed under its name, the one whose colors, then power and toughness, match it
 * best (a 1/1 white Spirit, not the 4/4 black one); null when Scryfall has no token of that name.
 */
export function tokenArtFor(index: TokenIndex, token: { name?: string | null; colors?: string[] | null; basePower?: number | null; baseToughness?: number | null }) {
  const kinds = token.name ? index[token.name] : undefined
  if (!kinds?.length) return null
  const colors = [...(token.colors ?? []).map((x) => LETTER[x] ?? x)].sort().join('')
  const score = (k: TokenArt) =>
    ([...k.colors].sort().join('') === colors ? 4 : 0)
    + (token.basePower != null && k.power === String(token.basePower) ? 2 : 0)
    + (token.baseToughness != null && k.toughness === String(token.baseToughness) ? 2 : 0)
  let best = kinds[0]
  for (const k of kinds) if (score(k) > score(best)) best = k
  return best.art
}

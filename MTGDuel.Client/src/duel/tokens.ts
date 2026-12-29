// Token art: Scryfall's token printings, one for each kind of token (tokens.json, written by tools/sync_card_art.py).

/** One kind of token as Scryfall prints it: its colors as letters, its power and toughness as printed, its art under /assets, and the rules texts tokens like it are printed with, the newest first. */
export interface TokenArt { colors: string[]; power?: string | null; toughness?: string | null; typeLine?: string; set?: string; number?: string; art: string; texts?: string[] }

export type TokenIndex = Record<string, TokenArt[]>

const LETTER: Record<string, string> = { White: 'W', Blue: 'U', Black: 'B', Red: 'R', Green: 'G' }

/**
 * The art for a token: of the kinds printed under its name, the one whose colors, then power and toughness, match it
 * best (a 1/1 white Spirit, not the 4/4 black one); null when Scryfall has no token of that name.
 */
export function tokenArtFor(index: TokenIndex, token: TokenLike) {
  return kindOf(index, token)?.art ?? null
}

interface TokenLike { name?: string | null; colors?: string[] | null; basePower?: number | null; baseToughness?: number | null; keywords?: string[] | null; tokenAbilities?: number | null }

/**
 * The rules text of a token as it's printed. Of the texts printed on tokens like it (a 1/1 white Spirit with flying, and one
 * without), the one with the keywords it has, then the one with as many abilities; one with no abilities has no text. Null when
 * Scryfall has no token of its name.
 */
export function tokenTextFor(index: TokenIndex, token: TokenLike) {
  const texts = kindOf(index, token)?.texts
  if (!texts?.length) return null
  if (token.tokenAbilities === 0) return ''
  const has = new Set((token.keywords ?? []).map((x) => x.toLowerCase()))
  const score = (text: string) => {
    const plain = text.toLowerCase().replace(/\([^)]*\)/g, '')
    const lines = plain.split('\n').filter((x) => x.trim())
    // What it says it has: a line of nothing but keywords ("flying, vigilance"), not what it gives others.
    const said = new Set(lines.flatMap((x) => x.split(',').map((w) => w.trim())).filter((w) => KEYWORDS.has(w)))
    const wrong = [...said].filter((w) => !has.has(w)).length + [...has].filter((w) => KEYWORDS.has(w) && !said.has(w)).length
    return -4 * wrong - Math.abs(lines.length - (token.tokenAbilities ?? lines.length))
  }
  return texts.reduce((best, x) => (score(x) > score(best) ? x : best))
}

const KEYWORDS = new Set(['flying', 'vigilance', 'trample', 'haste', 'lifelink', 'deathtouch', 'first strike', 'double strike', 'menace', 'reach', 'defender', 'indestructible', 'hexproof', 'flash', 'infect', 'prowess', 'shroud', 'changeling', 'banding', 'decayed'])

function kindOf(index: TokenIndex, token: TokenLike) {
  const kinds = token.name ? index[token.name] : undefined
  if (!kinds?.length) return null
  const colors = [...(token.colors ?? []).map((x) => LETTER[x] ?? x)].sort().join('')
  const score = (k: TokenArt) =>
    ([...k.colors].sort().join('') === colors ? 4 : 0)
    + (token.basePower != null && k.power === String(token.basePower) ? 2 : 0)
    + (token.baseToughness != null && k.toughness === String(token.baseToughness) ? 2 : 0)
  let best = kinds[0]
  for (const k of kinds) if (score(k) > score(best)) best = k
  return best
}

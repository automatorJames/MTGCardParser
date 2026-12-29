import { Fragment, useSyncExternalStore, type ReactNode } from 'react'

// Mana and other symbols ("{2}{W}", "{T}") as Scryfall's SVGs, which the art sync saves with symbols.json mapping
// each symbol to its file. Until that's loaded (or for a symbol it lacks) the symbol shows as text.

let symbols: Record<string, string> | null = null
const listeners = new Set<() => void>()
fetch('/assets/symbols.json')
  .then((x) => (x.ok ? x.json() : {}))
  .catch(() => ({}))
  .then((x: Record<string, string>) => {
    symbols = x
    listeners.forEach((l) => l())
  })

function useSymbols() {
  return useSyncExternalStore(
    (l) => {
      listeners.add(l)
      return () => listeners.delete(l)
    },
    () => symbols,
  )
}

export function ManaSymbol({ symbol }: { symbol: string }) {
  const map = useSymbols()
  // (The engine's own words for mana are in lower case: "{r}".)
  const file = map?.[symbol] ?? map?.[symbol.toUpperCase()]
  return file
    ? <img className="mana-symbol" src={`/assets/${file}`} alt={symbol} draggable={false} />
    : <span className="mana-symbol mana-symbol-text">{symbol.replace(/[{}]/g, '').toUpperCase()}</span>
}

/** A mana cost: "{1}{G}{G}". */
export function ManaCost({ cost }: { cost: string | null | undefined }) {
  if (!cost) return null
  const parts = cost.match(/\{[^}]+\}/g) ?? []
  return (
    <span className="mana-cost">
      {parts.map((s, i) => <ManaSymbol key={i} symbol={s} />)}
    </span>
  )
}

/** Text with symbols in it, reminder text (in parentheses) in italics. */
export function RulesLine({ text }: { text: string }) {
  const out: ReactNode[] = []
  // Split out reminder text first, then symbols within each piece.
  const pieces = text.split(/(\([^)]*\))/g)
  pieces.forEach((piece, i) => {
    if (!piece) return
    const inner = piece.split(/(\{[^}]+\})/g).map((part, j) =>
      /^\{[^}]+\}$/.test(part) ? <ManaSymbol key={j} symbol={part} /> : <Fragment key={j}>{part}</Fragment>)
    out.push(piece.startsWith('(') ? <i key={i} className="reminder">{inner}</i> : <Fragment key={i}>{inner}</Fragment>)
  })
  return <>{out}</>
}

/** A card's rules text: a paragraph a line. */
export function RulesText({ text, flavor }: { text: string; flavor?: string | null }) {
  return (
    <>
      {text.split('\n').filter(Boolean).map((line, i) => <p key={i}><RulesLine text={line} /></p>)}
      {flavor ? <p className="flavor">{flavor}</p> : null}
    </>
  )
}

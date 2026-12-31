import { useState } from 'react'
import { beside, useBothButtons } from '@duel/duel/bothButtons'
import { Mark } from './Copies.tsx'
import { type Laid, laid, PixelCard } from './PixelCard.tsx'
import type { Copy } from './world.ts'

/** The card at a place on a screen: under the pointer itself, or under what lies over it, as its mark, its price or its grip in a pile. */
function cardAt(target: Element | null): Laid | undefined {
  const card = target?.closest('.pixel-card') ?? target?.closest('.ware, .shown, .own-wanted, .pane, .deck-card')?.querySelector('.pixel-card')
  return card ? laid.get(card) : undefined
}

/** A card held with both buttons, as large as in a duel (its bothButtons.ts), wherever one lies on the screen this is on: that very copy, with all it has been through. */
export function Huge() {
  const [at, setAt] = useState<{ card: Laid; x: number; y: number } | null>(null)
  useBothButtons<Laid>(target => { const card = cardAt(target); return card ? { key: `${card.card.name}/${card.copy?.id ?? ''}`, card } : null }, setAt)
  if (!at) return null
  const height = Math.min(innerHeight * 0.84, 900), width = height * 63 / 88, { card, copy, offered } = at.card, of = copy as Partial<Copy> | undefined
  return <div className="huge shown" style={beside(at.x, at.y, width, height)}><PixelCard card={card} width={width} copy={copy} offered={offered} />{of?.grade ? <Mark of={of as Copy} /> : null}</div>
}

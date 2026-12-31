import { type CSSProperties, memo } from 'react'
import { Card } from '@duel/duel/components/Card'
import '@duel/duel/components/card.css'
import type { PoolCard } from '@duel/decks/pool'
import { Law } from '../cup/Law.tsx'
import { type Seen, Worn } from './copies/Worn.tsx'
import { type Offered, Owned } from './Owned.tsx'

/** Where a picture's pixels are, by where the picture is (assets/pixel, made by tools/world/pixel_art.py). */
export const pixels = (art: string): string => art.replace(/^art\//, 'pixel/').replace(/\.jpg$/, '.png')

/** A long name is written smaller, so that all of it is there: what comes after the comma or the colon is what tells one from the next. A letter is about .56 of its height, and a bar 86 hundredths of the card, less its mana. */
const fits = new WeakMap<PoolCard, CSSProperties | undefined>()
function fit(card: PoolCard): CSSProperties | undefined {
  if (!fits.has(card)) {
    const room = 85 - 7.2 * (card.manaCost.split('//')[0].match(/\{/g)?.length ?? 0), size = room / (card.name.split(' // ')[0].length * 3.95)
    fits.set(card, size < 1 ? { '--name': Math.max(0.6, size).toFixed(2) } as CSSProperties : undefined)
  }
  return fits.get(card)
}

/** What lies on a screen, by its element, for whoever wants to look at it more closely (Huge.tsx). */
export interface Laid { card: PoolCard; copy?: Seen; offered?: Offered['offered'] }
export const laid = new WeakMap<Element, Laid>()

/** A card as it is in one's hand in a duel, but with its art as pixels; and, if one says which copy, with all that copy has been through. One that is
 * offered, and isn't the player's yet, says so (offered: the set it is from, or true), and then it shows how many they have of it. */
export const PixelCard = memo(function PixelCard({ card, width, copy, offered, but, had }: { card: PoolCard; width: number; copy?: Seen } & Partial<Offered>) {
  return <div className="pixel-card" ref={at => { if (at) laid.set(at, { card, copy, offered }) }} style={fit(card)}><Card cardName={card.name} width={width} picture={card.art ? `/assets/${pixels(card.art)}` : undefined} over={<>{copy ? <Worn of={copy} name={card.name} /> : null}{offered ? <Owned name={card.name} offered={offered} but={but} had={had} /> : null}<Law name={card.name} /></>} /></div>
})

export { Coins } from './Coins.tsx'

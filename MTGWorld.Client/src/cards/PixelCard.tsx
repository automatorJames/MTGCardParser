import { memo } from 'react'
import { Card } from '@duel/duel/components/Card'
import '@duel/duel/components/card.css'
import type { PoolCard } from '@duel/decks/pool'
import { type Seen, Worn } from './copies/Worn.tsx'

/** Where a picture's pixels are, by where the picture is (assets/pixel, made by tools/world/pixel_art.py). */
export const pixels = (art: string): string => art.replace(/^art\//, 'pixel/').replace(/\.jpg$/, '.png')

/** A card as it is in one's hand in a duel, but with its art as pixels; and, if one says which copy, with all that copy has been through. */
export const PixelCard = memo(function PixelCard({ card, width, copy }: { card: PoolCard; width: number; copy?: Seen }) {
  return <div className="pixel-card"><Card cardName={card.name} width={width} picture={card.art ? `/assets/${pixels(card.art)}` : undefined} over={copy ? <Worn of={copy} name={card.name} /> : undefined} /></div>
})

export const Coins = ({ n }: { n: number }) => <span className="coins"><i aria-hidden="true" />{n.toLocaleString()}</span>

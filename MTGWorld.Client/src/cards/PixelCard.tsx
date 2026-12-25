import { memo } from 'react'
import { Card } from '@duel/duel/components/Card'
import '@duel/duel/components/card.css'
import type { PoolCard } from '@duel/decks/pool'

/** A card as it is in one's hand in a duel, but with its art as pixels (assets/pixel, made by tools/world/pixel_art.py). */
export const PixelCard = memo(function PixelCard({ card, width }: { card: PoolCard; width: number }) {
  return <div className="pixel-card"><Card cardName={card.name} width={width} picture={card.art ? `/assets/${card.art.replace(/^art\//, 'pixel/').replace(/\.jpg$/, '.png')}` : undefined} /></div>
})

export const Coins = ({ n }: { n: number }) => <span className="coins"><i aria-hidden="true" />{n.toLocaleString()}</span>

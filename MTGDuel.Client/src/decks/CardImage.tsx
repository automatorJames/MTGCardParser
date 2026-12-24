import { createContext, memo, useContext, useState, type ComponentType, type MouseEvent, type ReactNode } from 'react'
import { Card } from '../duel/components/Card'
import type { PoolCard } from './pool'
import { printingUrl } from './printings'

/** The pointer over a card: which card, and the printing it's shown in (null for its default art). */
export type OnHover = (card: PoolCard | null, printing?: string | null) => void

interface CardImageProps {
  card: PoolCard
  /** The printing to show ("m10:146"); the card's default art when absent. */
  printing?: string | null
  width: number
  onClick?: (e: MouseEvent) => void
  onContextMenu?: (e: MouseEvent) => void
  onHover?: OnHover
  /** Drawn over the image's corner (the copies in the deck). */
  children?: ReactNode
  dim?: boolean
  title?: string
}

/** How cards are drawn, for a game with a look of its own: whatever is given here instead of the printed scans. */
export const CardFace = createContext<ComponentType<{ card: PoolCard; width: number }> | null>(null)

/** A card as its printed scan, in the printing chosen (our own frame when there's no scan or it fails to load). */
export const CardImage = memo(function CardImage({ card, printing, width, onClick, onContextMenu, onHover, children, dim, title }: CardImageProps) {
  // What failed to load, so a different printing gets its own try.
  const [failed, setFailed] = useState<string | null>(null)
  const chosen = printing ? printingUrl(printing, 'scan') : null
  const fallback = card.scan ? `/assets/${card.scan}` : null
  const src = chosen && failed !== chosen ? chosen : fallback && failed !== fallback ? fallback : null
  const height = Math.round(width * 1.3929)
  const Face = useContext(CardFace)
  return (
    <div
      className={`deck-card ${dim ? 'dim' : ''}`}
      style={{ width, height }}
      onClick={onClick}
      onContextMenu={onContextMenu}
      onMouseEnter={onHover ? () => onHover(card, printing ?? null) : undefined}
      onMouseLeave={onHover ? () => onHover(null) : undefined}
      title={title}
    >
      {Face ? <Face card={card} width={width} /> : src
        ? <img src={src} alt={card.name} loading="lazy" draggable={false} onError={() => setFailed(src)} />
        : <Card cardName={card.name} width={width} />}
      {children}
    </div>
  )
})

import { memo, useState, type MouseEvent, type ReactNode } from 'react'
import { Card } from '../duel'
import type { PoolCard } from './pool'

interface CardImageProps {
  card: PoolCard
  width: number
  onClick?: (e: MouseEvent) => void
  onContextMenu?: (e: MouseEvent) => void
  onHover?: (card: PoolCard | null) => void
  /** Drawn over the image's corner (the copies in the deck). */
  children?: ReactNode
  dim?: boolean
  title?: string
}

/** A card as its printed scan (our own frame when there's no scan or it fails to load). */
export const CardImage = memo(function CardImage({ card, width, onClick, onContextMenu, onHover, children, dim, title }: CardImageProps) {
  const [failed, setFailed] = useState(false)
  const height = Math.round(width * 1.3929)
  return (
    <div
      className={`deck-card ${dim ? 'dim' : ''}`}
      style={{ width, height }}
      onClick={onClick}
      onContextMenu={onContextMenu}
      onMouseEnter={onHover ? () => onHover(card) : undefined}
      onMouseLeave={onHover ? () => onHover(null) : undefined}
      title={title}
    >
      {card.scan && !failed
        ? <img src={`/assets/${card.scan}`} alt={card.name} loading="lazy" draggable={false} onError={() => setFailed(true)} />
        : <Card cardName={card.name} width={width} />}
      {children}
    </div>
  )
})

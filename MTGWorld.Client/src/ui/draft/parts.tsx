import { type CSSProperties, memo, type ReactNode, useMemo, useState } from 'react'
import type { Pool, PoolCard } from '@duel/decks/pool'
import { beside, useBothButtons } from '@duel/duel/bothButtons'
import { paintCharacter, SPRITE_H, SPRITE_W, type View } from '../../art/characters.ts'
import { PixelCard } from '../../cards/PixelCard.tsx'
import { current } from '../../cards/world.ts'
import type { PackCard } from '../../draft/api.ts'
import { drafter } from '../../draft/cast.ts'
import type { Laid } from '../../draft/piles.ts'

const faces = new Map<string, string>()
/** Someone at the table, as they are painted in the world; without a name, the player. */
export function faceOf(name: string | null, view: View = 'front', step = 0): string {
  const key = `${name}/${view}/${step}/${name ? '' : `${current()?.color}/${current()?.figure}`}`
  let url = faces.get(key)
  if (!url) {
    const d = name ? drafter(name) : null
    faces.set(key, (url = (d ? paintCharacter('villager', d.region, view, step, false, false, d.variant) : paintCharacter('hero', current()?.color ?? 4, view, step, false, false, current()?.figure)).outline().canvas().toDataURL()))
  }
  return url
}

export function Face({ name, view, scale = 4, flip, step, bust }: { name: string | null; view?: View; scale?: number; flip?: boolean; step?: number; /** Head and shoulders only. */ bust?: boolean }) {
  return <span className="face-of" style={{ width: SPRITE_W * scale, height: (bust ? 17 : SPRITE_H) * scale }}><img src={faceOf(name, view, step)} alt="" draggable={false} style={{ width: SPRITE_W * scale, height: SPRITE_H * scale, transform: flip ? 'scaleX(-1)' : undefined }} /></span>
}

/** A card of a pack or of the pool, with what its pile goes by. */
export interface Tile extends Laid { card: PoolCard; foil: boolean; rarity: number; /** Where it is one to choose, and not the player's yet, the set it is from. */ set?: string }
/** The cards as tiles, by their places. One the card pool doesn't know is left out, which there shouldn't be. */
export const tiles = (cards: readonly PackCard[], pool: Pool | null, offered = false): Tile[] => (pool ? cards.flatMap((c, at) => { const card = pool.byName.get(c.name); return card ? [{ at, name: c.name, card, foil: c.foil, rarity: c.rarity, set: offered ? c.set : undefined, colors: card.colors, types: card.types, manaValue: card.manaValue }] : [] }) : [])
export const useTiles = (cards: readonly PackCard[], pool: Pool | null, offered = false): Tile[] => useMemo(() => tiles(cards, pool, offered), [cards, pool, offered])

export type Look = (tile: Tile | null, x?: number) => void
export interface Looked { tile: Tile; x: number }

/** The card pointed at, large, on whichever side the pointer isn't. */
export const Large = ({ at, width = Math.min(350, innerHeight * 0.42) }: { at: Looked | null; width?: number }) => at ? <div className={`large ${at.x > innerWidth / 2 ? 'west' : 'east'}`}><PixelCard card={at.tile.card} width={width} offered={at.tile.set} />{at.tile.foil ? <span className="foil" /> : null}</div> : null

/** A card held with both buttons, as large as in a duel (its bothButtons.ts), wherever one lies here. */
export function Huge({ pool }: { pool: Pool | null }) {
  const [at, setAt] = useState<{ card: PoolCard; x: number; y: number } | null>(null)
  useBothButtons<PoolCard>(target => { const name = target?.closest<HTMLElement>('.draft [data-card]')?.dataset.card, card = name && pool?.byName.get(name); return card ? { key: card.name, card } : null }, setAt)
  if (!at) return null
  const height = Math.min(innerHeight * 0.84, 900), width = height * 63 / 88
  return <div className="huge" style={beside(at.x, at.y, width, height)}><PixelCard card={at.card} width={width} /></div>
}

/** One card, that says when it is pointed at. */
export const OneCard = memo(function OneCard({ tile, width, onClick, onLook, className = '', style, children }: { tile: Tile; width: number; onClick?: (t: Tile) => void; onLook: Look; className?: string; style?: CSSProperties; children?: ReactNode }) {
  return (
    <button className={`one ware ${className}`} style={{ ...style, width }} onClick={onClick ? () => onClick(tile) : undefined} onPointerEnter={e => onLook(tile, e.clientX)} onPointerLeave={() => onLook(null)} aria-label={tile.name} data-card={tile.name}>
      <PixelCard card={tile.card} width={width} offered={tile.set} />{tile.foil ? <span className="foil" /> : null}{children}
    </button>
  )
})

/** Piles side by side, each card showing its head from under the next. A pile too long for the height goes on beside itself; only when there is no more room for that do they close up. */
export function Piles({ piles, width, high, across, gap = 10, onClick, onLook, mark, heads }: { piles: { key: string | number; cards: Tile[] }[]; width: number; high: number; /** How wide they may be all together. */ across: number; gap?: number; onClick?: (t: Tile) => void; onLook: Look; mark?: (t: Tile) => string; heads?: (key: string | number, cards: Tile[]) => ReactNode }) {
  const tall = width * 88 / 63, head = heads ? 24 : 0, room = high - head - tall
  let step = width * 0.142 + 3
  const fits = () => 1 + Math.max(0, Math.floor(room / step))
  const wide = () => piles.reduce((n, p) => n + Math.max(1, Math.ceil(p.cards.length / fits())), 0)
  while (step > 3 && wide() > piles.length && wide() * (width + gap) > across) step--
  const most = fits(), columns = piles.flatMap(p => Array.from({ length: Math.max(1, Math.ceil(p.cards.length / most)) }, (_, i) => ({ key: `${p.key}/${i}`, of: i ? null : p, cards: p.cards.slice(i * most, (i + 1) * most) })))
  return (
    <div className="piles" style={{ height: high, gap }}>
      {columns.map(p => (
        <div key={p.key} className="pile" style={{ width, height: high }}>
          {heads ? <span className="pile-head">{p.of ? heads(p.of.key, p.of.cards) : null}</span> : null}
          {p.cards.map((t, i) => <OneCard key={t.at} tile={t} width={width} onClick={onClick} onLook={onLook} className={mark?.(t)} style={{ top: head + i * step }} />)}
        </div>
      ))}
    </div>
  )
}

import { memo, useLayoutEffect, useRef, useState, type ReactNode } from 'react'
import { useCard } from '@duel/duel/cards'
import type { PoolCard } from '@duel/decks/pool'
import { RARITY } from './world.ts'

// A card as the game shows it: a frame of blocks, and its art as pixels (assets/pixel, made by tools/world/pixel_art.py).

const PIPS: Record<string, string> = { W: '#f6edc4', U: '#6db3ea', B: '#8d8196', R: '#f0805c', G: '#6fc27a', C: '#cfd3d8', S: '#c8e8f4' }

/** One mana symbol, or another of the symbols in a card's text, as a block. */
function Pip({ of }: { of: string }) {
  const parts = of.split('/'), dyed = parts.filter(p => PIPS[p]), plain = PIPS[of]
  const paint = plain ?? (dyed.length > 1 ? `linear-gradient(135deg, ${PIPS[dyed[0]]} 50%, ${PIPS[dyed[1]]} 50%)` : dyed.length ? PIPS[dyed[0]] : '#d6cfc6')
  return <i className="pip" style={{ background: paint }} aria-label={of}>{of === 'T' ? '\u21b7' : of === 'Q' ? '\u21b6' : dyed.length > 1 ? '' : parts[0]}</i>
}

export function Pips({ cost }: { cost: string }) {
  return <span className="pips-row">{(cost.match(/\{[^}]+\}/g) ?? []).map((s, i) => <Pip key={i} of={s.slice(1, -1)} />)}</span>
}

const withPips = (text: string): ReactNode[] => text.split(/(\{[^}]+\})/g).map((t, i) => (/^\{[^}]+\}$/.test(t) ? <Pip key={i} of={t.slice(1, -1)} /> : t))

export function frameOf(card: Pick<PoolCard, 'types' | 'colors'>): string {
  if (card.types.includes('Land') && !card.colors.length) return 'land'
  if (card.colors.length > 1) return 'gold'
  return card.colors.length ? card.colors[0].toLowerCase() : 'grey'
}

interface Props { card: PoolCard; width: number; /** 0 to 3, where the game holds it to be another than the printing shown has. */ rarity?: number }

export const PixelCard = memo(function PixelCard({ card, width, rarity }: Props) {
  const entry = useCard(card.name), face = entry?.faces[0]
  // The odd card has no pixels yet: then it is shown as it is.
  const [plain, setPlain] = useState(false)
  const art = card.art && (plain ? `/assets/${card.art}` : `/assets/${card.art.replace(/^art\//, 'pixel/').replace(/\.jpg$/, '.png')}`)
  const box = useRef<HTMLDivElement>(null), text = face?.oracleText ?? '', stats = face?.power != null ? `${face.power}/${face.toughness}` : face?.loyalty ?? null
  useLayoutEffect(() => {
    const el = box.current
    if (!el) return
    let fit = 1
    el.style.setProperty('--fit', '1')
    while (el.scrollHeight > el.clientHeight + 1 && fit > 0.5) el.style.setProperty('--fit', String((fit -= 0.07)))
  }, [text, width, stats])
  const basic = card.types.includes('Basic') ? card.identity[0] ?? 'C' : null
  return (
    <div className={`pc pc-${frameOf(card)}`} style={{ width, height: Math.round(width * 1.3929), fontSize: width / 20 }}>
      <div className="pc-name"><span>{face?.name ?? card.faces[0] ?? card.name}</span><Pips cost={card.manaCost} /></div>
      <div className="pc-art">{art ? <img src={art} alt="" loading="lazy" draggable={false} onError={() => setPlain(true)} /> : null}</div>
      <div className="pc-type"><span>{face?.typeLine ?? card.typeLine}</span><b className={`gem gem-${rarity ?? Math.max(0, RARITY.indexOf(card.rarity as 'common'))}`} title={RARITY[rarity ?? 0]} /></div>
      <div className="pc-text" ref={box}>{basic ? <Pip of={basic} /> : text.split('\n').map((line, i, all) => <p key={i}>{withPips(line)}{stats && i === all.length - 1 ? <span className="pc-room" /> : null}</p>)}</div>
      {stats ? <div className="pc-stats">{stats}</div> : null}
    </div>
  )
})

export const Coins = ({ n }: { n: number }) => <span className="coins"><i aria-hidden="true" />{n.toLocaleString()}</span>

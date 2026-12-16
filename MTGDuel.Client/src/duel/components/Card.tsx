import { memo, useLayoutEffect, useRef, type MouseEvent } from 'react'
import { artOf, faceOf, useCard } from '../cards'
import type { CardEntry, CardFace, ObjectView } from '../types'
import { ManaCost, RulesText } from './Symbols'

export type Highlight = 'playable' | 'mana' | 'candidate' | 'selected' | 'attacker' | 'blocker' | 'pending' | null

interface CardProps {
  /** A game object, or (for previews and decklists) just a card name. */
  object?: ObjectView
  cardName?: string
  width: number
  highlight?: Highlight
  onClick?: (e: MouseEvent) => void
  onHover?: (on: boolean) => void
  /** Leave out the text box (tiny cards in a list). */
  compact?: boolean
}

/**
 * A card drawn in our own frame: name and mana cost, the art crop, the type line, the Oracle text (shrunk to fit),
 * and the live power/toughness or loyalty, marked when changed. Characteristics come from the game where it has
 * them (an animated land is a creature here), text and art from the catalog.
 */
export const Card = memo(function Card({ object, cardName, width, highlight, onClick, onHover, compact }: CardProps) {
  const name = object?.cardName ?? object?.name ?? cardName
  const entry = useCard(object?.hidden ? null : name)
  const face = faceOf(entry, object?.name ?? cardName, object?.backFace)
  const events = {
    onClick,
    onMouseEnter: onHover ? () => onHover(true) : undefined,
    onMouseLeave: onHover ? () => onHover(false) : undefined,
  }
  const classes = ['card', highlight ? `hl-${highlight}` : '', object?.tapped ? 'tapped' : '', object?.sick ? 'sick' : '', object?.attacking ? 'attacking' : '', object?.blocking?.length ? 'blocking' : ''].filter(Boolean).join(' ')

  if (object?.hidden && !object.faceDown) {
    return <div className={`${classes} card-back`} style={{ width, ['--w' as string]: `${width}px` }} {...events}><div className="card-back-inner" /></div>
  }
  if (object?.faceDown && object.hidden) {
    return (
      <div className={`${classes} frame-colorless face-down`} style={{ width, ['--w' as string]: `${width}px` }} {...events}>
        <div className="card-back-inner" />
        <Stats object={object} face={undefined} />
      </div>
    )
  }

  const colors = object?.colors ?? face?.colors?.map(letterToColor) ?? []
  const types = object?.types ?? []
  const typeLine = liveTypeLine(object, face) ?? face?.typeLine ?? ''
  const frame = frameOf(colors, types.length > 0 ? types : typesOf(face?.typeLine))
  return (
    <div className={`${classes} ${frame}`} style={{ width, ['--w' as string]: `${width}px` }} {...events}>
      <div className="card-inner">
        <div className="card-name-bar">
          <span className="card-name">{face?.name ?? object?.name ?? cardName}</span>
          <ManaCost cost={face?.manaCost ?? (types.includes('Land') ? '' : object?.manaCost)} />
        </div>
        <Art entry={entry} face={face} token={object?.token} printing={object?.printing} />
        <div className="card-type-bar">
          <span className="card-type">{typeLine}</span>
          {entry ? <span className={`card-rarity rarity-${entry.rarity}`}>{(object?.printing?.split(':')[0] ?? entry.set).toUpperCase()}</span> : null}
        </div>
        {compact ? null : <TextBox face={face} object={object} />}
        <Stats object={object} face={face} />
      </div>
      {object ? <Badges object={object} /> : null}
    </div>
  )
})

function Art({ entry, face, token, printing }: { entry: CardEntry | null | undefined; face: CardFace | undefined; token?: boolean; printing?: string | null }) {
  const src = artOf(entry, face, printing)
  return (
    <div className="card-art">
      {src ? <img src={src} alt="" draggable={false} loading="lazy" onError={(e) => { e.currentTarget.style.visibility = 'hidden' }} /> : <div className={`card-art-empty ${token ? 'token' : ''}`}>{token ? 'Token' : ''}</div>}
    </div>
  )
}

function TextBox({ face, object }: { face: CardFace | undefined; object?: ObjectView }) {
  const box = useRef<HTMLDivElement>(null)
  // Tokens and cards the catalog lacks show their keywords instead of Oracle text.
  const text = face?.oracleText ?? (object?.keywords?.length ? object.keywords.join(', ') : '')
  useLayoutEffect(() => {
    const el = box.current
    if (!el) return
    let scale = 1
    el.style.setProperty('--fit', '1')
    while (el.scrollHeight > el.clientHeight + 1 && scale > 0.45) {
      scale -= 0.06
      el.style.setProperty('--fit', String(scale))
    }
  }, [text, face?.flavorText])
  return (
    <div className="card-text" ref={box}>
      <RulesText text={text} flavor={face?.flavorText} />
    </div>
  )
}

function Stats({ object, face }: { object?: ObjectView; face: CardFace | undefined }) {
  if (object?.loyalty != null && object.types?.includes('Planeswalker')) {
    return <div className="card-loyalty">{object.loyalty}</div>
  }
  const isCreature = object?.types ? object.types.includes('Creature') : face?.power != null
  if (!isCreature) return null
  const power = object?.power ?? face?.power
  const toughness = object?.toughness ?? face?.toughness
  if (power == null && toughness == null) return null
  const toughnessLeft = typeof toughness === 'number' && object?.damage ? toughness - object.damage : toughness
  const mark = (now: unknown, base: unknown) => typeof now === 'number' && typeof base === 'number' ? (now > base ? 'up' : now < base ? 'down' : '') : ''
  return (
    <div className="card-pt">
      <span className={mark(object?.power, object?.basePower)}>{power}</span>/
      <span className={object?.damage ? 'down' : mark(object?.toughness, object?.baseToughness)}>{toughnessLeft}</span>
    </div>
  )
}

function Badges({ object }: { object: ObjectView }) {
  const counters = Object.entries(object.counters ?? {}).filter(([kind, n]) => n !== 0 && kind !== 'Loyalty')
  return (
    <>
      {counters.length > 0 ? (
        <div className="card-counters">
          {counters.map(([kind, n]) => <span key={kind} className={`counter counter-${kind.replace(/[^A-Za-z0-9]/g, '')}`} title={`${n} ${kind}`}>{counterLabel(kind, n)}</span>)}
        </div>
      ) : null}
      {object.damage ? <div className="card-damage" title={`${object.damage} damage`}>{object.damage}</div> : null}
      {object.skipped?.length ? <div className="card-skipped" title={`The engine skipped: ${object.skipped.join(', ')}`}>!</div> : null}
      {object.sick ? <div className="card-sick" title="Summoning sick">z</div> : null}
    </>
  )
}

function counterLabel(kind: string, n: number) {
  if (kind === 'P1P1' || kind === '+1/+1') return `+${n}/+${n}`
  if (kind === 'M1M1' || kind === '-1/-1') return `-${n}/-${n}`
  return `${n} ${kind}`
}

const letterToColor = (x: string) => ({ W: 'White', U: 'Blue', B: 'Black', R: 'Red', G: 'Green' })[x] ?? x

function typesOf(typeLine: string | undefined) {
  const left = (typeLine ?? '').split(' // ')[0].split('—')[0]
  return ['Land', 'Creature', 'Artifact', 'Enchantment', 'Planeswalker', 'Instant', 'Sorcery', 'Battle'].filter((x) => left.includes(x))
}

/** The type line from the game's live types, when they differ from what's printed (an animated land, a stolen type). */
function liveTypeLine(object: ObjectView | undefined, face: CardFace | undefined) {
  if (!object?.types?.length || object.zone !== 'Battlefield') return face ? undefined : object ? build(object) : undefined
  const printed = typesOf(face?.typeLine)
  const same = printed.length === object.types.filter((x) => x !== 'Tribal' && x !== 'Kindred').length && printed.every((x) => object.types!.includes(x))
  return same && face ? undefined : build(object)

  function build(o: ObjectView) {
    const left = [...(o.supertypes ?? []), ...(o.types ?? [])].join(' ')
    return o.subtypes?.length ? `${left} — ${o.subtypes.join(' ')}` : left
  }
}

function frameOf(colors: string[], types: string[]) {
  if (types.includes('Land')) return 'frame-land'
  if (colors.length > 1) return 'frame-gold'
  if (colors.length === 1) return `frame-${colors[0].toLowerCase()}`
  if (types.includes('Artifact')) return 'frame-artifact'
  return 'frame-colorless'
}

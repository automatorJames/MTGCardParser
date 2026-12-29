import { memo, useLayoutEffect, useRef, type MouseEvent, type ReactNode } from 'react'
import { artOf, faceOf, pictures, scanOf, useCard, useTokenArt, useTokenText } from '../cards'
import type { CardEntry, CardFace, ObjectView } from '../types'
import { ManaCost, ManaSymbol, RulesText } from './Symbols'
import { buffLabel, gainedKeywords } from '../keywords'

export type Highlight = 'playable' | 'mana' | 'candidate' | 'selected' | 'attacker' | 'blocker' | 'pending' | 'source' | 'dim' | null

interface CardProps {
  /** A game object, or (for previews and decklists) just a card name. */
  object?: ObjectView
  cardName?: string
  width: number
  highlight?: Highlight
  /** What the player is asked comes from this card: tagged "this", whatever else is marked on it (it may be a candidate itself). */
  asking?: boolean
  onClick?: (e: MouseEvent) => void
  onHover?: (on: boolean) => void
  /** Leave out the text box (tiny cards in a list). */
  compact?: boolean
  /** A picture (a URL) to show in place of the card's own art. */
  picture?: string
  /** Something to lay over it. What the game has to say of its objects (pictures.over) goes there otherwise. */
  over?: ReactNode
}

/**
 * A card drawn in our own frame: name and mana cost, the art crop, the type line, the Oracle text (shrunk to fit),
 * and the live power/toughness or loyalty, marked when changed. Characteristics come from the game where it has
 * them (an animated land is a creature here), text and art from the catalog.
 */
export const Card = memo(function Card({ object, cardName, width, highlight, asking, onClick, onHover, compact, picture, over }: CardProps) {
  const tag = asking || highlight === 'source' ? <div className="card-source-tag">this</div> : null
  const name = object?.cardName ?? object?.name ?? cardName
  const entry = useCard(object?.hidden ? null : name)
  // A token has no catalog entry: its art is the Scryfall token of its name that matches it best.
  const tokenArt = useTokenArt(object?.token && !object.hidden ? object : null)
  // (And its text, as printed on it: Cragflame's.)
  const tokenText = useTokenText(object?.token && !object.hidden ? object : null)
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
  // A Room lies sideways, its scan turned a quarter clockwise so both doors read (the first on the left), a lock on each
  // door still locked.
  const roomScan = object?.doors && !object.hidden && object.zone === 'Battlefield' ? scanOf(entry, faceOf(entry), object.printing) : undefined
  if (object?.doors && roomScan) {
    const height = Math.round(width * 1.395)
    return (
      <div className={`${classes} room-card`} style={{ width: height, height: width, ['--w' as string]: `${width}px` }} {...events}>
        <img className="room-scan" src={roomScan} alt={name ?? ''} draggable={false} style={{ width, height }} />
        {object.doors.map((open, i) => (
          <div key={i} className={`room-door ${i === 0 ? 'first' : 'second'}${open ? ' unlocked' : ''}`}
            title={open ? 'This door is unlocked' : 'This door is locked'}>
            {open ? null : <span className="room-lock">🔒</span>}
          </div>
        ))}
        <Badges object={object} />
        {tag}
      </div>
    )
  }
  if (object?.faceDown && object.hidden) {
    return (
      <div className={`${classes} frame-colorless face-down`} style={{ width, ['--w' as string]: `${width}px` }} {...events}>
        <div className="card-back-inner" />
        <Stats object={object} face={undefined} />
        <Gained object={object} face={undefined} />
        <Badges object={object} />
        {object.sick ? <Sick /> : null}
        {tag}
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
        <Art picture={picture} entry={entry} face={face} token={object?.token} tokenArt={tokenArt} printing={object?.printing} sick={!!object?.sick && object.zone === 'Battlefield'} />
        <div className="card-type-bar">
          <span className="card-type">{typeLine}</span>
          {entry ? <span className={`card-rarity rarity-${entry.rarity}`}>{(object?.printing?.split(':')[0] ?? entry.set).toUpperCase()}</span> : null}
        </div>
        {compact ? null : <TextBox face={face} object={object} tokenText={tokenText} />}
        <Stats object={object} face={face} />
      </div>
      {over ?? (object ? pictures.over?.(object) : null)}
      {object ? <Badges object={object} /> : null}
      {object && !compact ? <Gained object={object} face={face} tokenText={tokenText} /> : null}
      {object?.limits?.length && !compact ? (
        <div className="card-limits" title={object.limits.join(', ')}>
          {object.limits.map((x) => <span key={x} className="limit">{x}</span>)}
        </div>
      ) : null}
      {tag}
    </div>
  )
})

function Art({ picture, entry, face, token, tokenArt, printing, sick }: { picture?: string; entry: CardEntry | null | undefined; face: CardFace | undefined; token?: boolean; tokenArt?: string | null; printing?: string | null; sick?: boolean }) {
  const src = picture ?? artOf(entry, face, printing) ?? tokenArt
  return (
    <div className="card-art">
      {src ? <img src={src} alt="" draggable={false} loading="lazy" onError={(e) => { e.currentTarget.style.visibility = 'hidden' }} /> : <div className={`card-art-empty ${token ? 'token' : ''}`}>{token ? 'Token' : ''}</div>}
      {sick ? <Sick /> : null}
    </div>
  )
}

/** Summoning sickness: a spiral over the middle of the art (MTGO's mark), large enough to read at a glance. */
function Sick() {
  // An Archimedean spiral, three turns out from the centre.
  const points: string[] = []
  for (let i = 0; i <= 180; i++) {
    const a = (i / 180) * Math.PI * 6
    const r = 2 + (i / 180) * 44
    points.push(`${(50 + r * Math.cos(a)).toFixed(1)},${(50 + r * Math.sin(a)).toFixed(1)}`)
  }
  return (
    <svg className="card-sick" viewBox="0 0 100 100" aria-label="Summoning sick">
      <title>Summoning sick</title>
      <polyline className="card-sick-under" points={points.join(' ')} />
      <polyline className="card-sick-line" points={points.join(' ')} />
    </svg>
  )
}

function TextBox({ face, object, tokenText }: { face: CardFace | undefined; object?: ObjectView; tokenText?: string | null }) {
  const box = useRef<HTMLDivElement>(null)
  // Tokens no printing is known of, and cards the catalog lacks, show their keywords instead of Oracle text.
  const text = face?.oracleText ?? tokenText ?? (object?.keywords?.length ? object.keywords.join(', ') : '')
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
  const pip = basicPip(face)
  // A permanent that lost all its abilities (Unable to Scream) is as good as vanilla: its text is greyed out.
  const lost = object?.lostAbilities ? ' lost-abilities' : ''
  if (pip) return <div className={`card-text card-text-pip${lost}`}><ManaSymbol symbol={pip} /></div>
  return (
    <div className={`card-text${lost}${(object?.types ? object.types.includes('Creature') : face?.power != null) ? ' over-pt' : ''}`} ref={box} title={lost ? 'It has lost all its abilities' : undefined}>
      <RulesText text={text} flavor={face?.flavorText} />
    </div>
  )
}

/** A basic land whose whole text is its mana ability ("({T}: Add {G}.)") shows that mana's symbol instead. */
function basicPip(face: Pick<CardFace, 'typeLine' | 'oracleText'> | undefined): string | null {
  if (!face?.typeLine?.startsWith('Basic') || !face.typeLine.includes('Land')) return null
  return /^\(?\{T\}: Add (\{[WUBRGC]\})\.\)?$/.exec(face.oracleText?.trim() ?? '')?.[1] ?? null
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
  const counters = Object.entries(object.counters ?? {}).filter(([kind, n]) => n !== 0 && kind.toLowerCase() !== 'loyalty')
  const buffs = object.buffs ?? []
  return (
    <>
      {counters.length + buffs.length > 0 || object.copier ? (
        <div className="card-counters">
          {object.copier ? <span className="card-copier" title={`${object.copier}, as a copy of ${object.name}`}>Copy: {object.copier}</span> : null}
          {buffs.map((b, i) => (
            <span key={`buff${i}`} className={`counter buff buff-${b.kind}`} title={`${buffLabel(b)} from ${b.from ?? 'an effect'}${b.kind === 'turn' ? ', for a while' : ''}`}>
              {buffLabel(b)}{b.from ? <em>{b.from}</em> : null}
            </span>
          ))}
          {counters.map(([kind, n]) => <span key={kind} className={`counter counter-${kind.replace(/[^A-Za-z0-9]/g, '')}`} title={`${n} ${kind}`}>{counterLabel(kind, n)}</span>)}
        </div>
      ) : null}
      {object.damage ? <div className="card-damage" title={`${object.damage} damage`}>{object.damage}</div> : null}
      {object.skipped?.length ? <div className="card-skipped" title={`The engine skipped: ${object.skipped.join(', ')}`}>!</div> : null}
    </>
  )
}

/**
 * The keywords a permanent has that its printed text doesn't give it (indestructible from Hardened Escort, flying from
 * an aura): marked on the card, as its changed power and toughness are. A face-down one has none of what is printed on it.
 */
function Gained({ object, face, tokenText }: { object: ObjectView; face: CardFace | undefined; tokenText?: string | null }) {
  const gained = gainedKeywords(object.keywords, object.faceDown ? '' : face?.oracleText ?? tokenText ?? undefined, object.zone)
  // The ability words whose condition holds now: delirium with four card types in the graveyard.
  const active = object.active ?? []
  if (gained.length + active.length === 0) return null
  return (
    <div className="card-gained" title={[...active.map((w) => `${w}: its condition is met`), ...(gained.length ? [`Has now: ${gained.join(', ')}`] : [])].join('\n')}>
      {active.map((w) => <span key={w} className="gained active">{w} active</span>)}
      {gained.map((k) => <span key={k} className="gained">{k}</span>)}
    </div>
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

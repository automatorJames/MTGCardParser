import { cardTypes, graveyardCount } from '../graveyard'
import { pointedAt, raised } from '../pointed'
import { useEffect, useLayoutEffect, useMemo, useRef, useState, type MouseEvent } from 'react'
import { sameTarget, useDuel, useDuelActions, type UiState, shown } from '../store'
import type { MayPlayView, ObjectView, PlayerView, PromptView } from '../types'
import { type Dress, pictures } from '../cards'
import { Card, type Highlight } from './Card'
import { makeRoom } from '../align'
import { useBlockPreview } from '../useBlockPreview'
import { sideOf } from '../sides'

/** How a card should look given the prompt: something to click, a candidate, picked, attacking or blocking. */
export function highlightOf(object: ObjectView, prompt: PromptView | null, ui: UiState): Highlight {
  if (!prompt) return null
  switch (prompt.kind) {
    case 'action':
      // An option pointed at: its card alone stays lit.
      if (ui.focus != null && object.id !== ui.focus) return 'dim'
      // Tapping for mana is always there for an untapped land; only other things to do light a card up.
      // (A spell one land short isn't lit: a click on it plays the land and casts it, a convenience only.)
      if (prompt.actions?.some((x) => x.object === object.id && !x.disabled && !x.viaLand && x.kind !== 'pass' && x.kind !== 'mana' && x.kind !== 'untap')) return 'playable'
      // A land tapped by hand can be clicked again to untap it.
      return prompt.actions?.some((x) => x.object === object.id && (x.kind === 'mana' || x.kind === 'untap')) ? 'mana' : null
    case 'targets':
    case 'bottom':
      if (ui.selected.some((x) => sameTarget(x, { object: object.id }))) return 'selected'
      if (prompt.candidates?.some((x) => x.object === object.id)) return 'candidate'
      // The card the choice is for ("another target creature": it can't choose itself) is marked as such, not lit as an
      // attacker might be; everything else steps back so what can be chosen stands out.
      if (object.id === prompt.source) return 'source'
      return prompt.kind === 'targets' ? 'dim' : null
    case 'attackers':
      if (ui.attacker === object.id) return 'pending'
      if (ui.attackers.includes(object.id)) return 'attacker'
      // A planeswalker or battle the waiting attacker could attack; one already attacked stays marked.
      if (ui.attacker !== null && prompt.defenders?.some((x) => x.object === object.id)) return 'candidate'
      if (Object.values(ui.attackAt).some((x) => x.object === object.id)) return 'selected'
      return prompt.attackers?.includes(object.id) ? 'candidate' : null
    case 'blockers':
      if (ui.blocker === object.id) return 'pending'
      if (ui.blocks.some((x) => x.blocker === object.id)) return 'blocker'
      if (ui.blocker !== null && prompt.blocks?.some((x) => x.blocker === ui.blocker && x.attacker === object.id)) return 'candidate'
      return prompt.blocks?.some((x) => x.blocker === object.id) ? 'candidate' : null
    case 'divide':
      if (object.id === prompt.source) return 'source'
      return prompt.shares?.some((x) => x.object === object.id) ? 'candidate' : null
    default:
      return null
  }
}

/** A card on the table or in hand, wired to the prompt: click to act, hover to preview. */
export function CardSlot({ object, width }: { object: ObjectView; width: number }) {
  const prompt = useDuel((s) => s.prompt)
  const ui = useDuel((s) => s.ui)
  const actions = useDuelActions()
  const logLine = useDuel((s) => s.logLine)
  const entered = useDuel((s) => object.zone === 'Battlefield' && s.entered.includes(object.id))
  // A hovered log line that targets: only what targets and what's targeted stay lit.
  const aside = !!logLine?.targets?.length && !(logLine.objects ?? []).includes(object.id) && !logLine.targets.some((t) => t.object === object.id)
  const highlight = aside ? 'dim' : highlightOf(object, prompt, ui)
  // Declaring blockers: the damage this creature (or the planeswalker attacked: the loyalty it would lose) would take as the blocks stand, lethal in red.
  const taking = useBlockPreview()?.damage.get(object.id)
  const walker = object.loyalty != null && !!object.types?.includes('Planeswalker')
  const dies = taking != null && taking >= (walker ? object.loyalty ?? 0 : object.types?.includes('Creature') ? Math.max(0, (object.toughness ?? 0) - (object.damage ?? 0)) : Infinity)
  const onClick = (e: MouseEvent) => {
    e.stopPropagation()
    actions.clickObject(object, { x: e.clientX, y: e.clientY })
  }
  const onHover = (on: boolean) => actions.hover(on ? { object: object.id } : null)
  // A tapped card turns sideways, and a Room lies sideways, so its slot is as wide as the card is tall.
  const height = Math.round(width * 1.395)
  const wide = sideways(object)
  return (
    <div
      className={`card-slot ${object.tapped && !isRoom(object) ? 'tapped' : ''} ${entered ? 'entered' : ''}`}
      data-oid={object.id}
      style={{ width: wide ? height : width, height: wide ? width : height }}
    >
      <Card object={object} width={width} highlight={highlight} asking={prompt?.source === object.id} onClick={onClick} onHover={onHover} />
      {taking ? <div className={`damage-preview${dies ? ' lethal' : ''}`} title={walker ? (dies ? 'It would lose all its loyalty' : `It would be left with ${(object.loyalty ?? 0) - taking} loyalty`) : dies ? 'Would be destroyed' : 'Damage it would take'}>{walker ? `−${taking}` : taking}</div> : null}
    </div>
  )
}

/**
 * Permanents in MTGO's two rows: lands at the back, everything else in front; attachments ride on their host, and so
 * do the cards a permanent exiled until it leaves (from <paramref name="all"/>, dimmed: they're in exile).
 */
/** A Room the player can see, drawn lying sideways with its two doors. */
const isRoom = (o: ObjectView) => !!o.doors && !o.hidden
/** Whether a card takes a sideways slot: tapped, or a Room. */
const sideways = (o: ObjectView) => o.tapped || isRoom(o)

function rows(objects: ObjectView[], all: ObjectView[], mayPlay: MayPlayView[]) {
  const attached = new Map<number, ObjectView[]>()
  const loose: ObjectView[] = []
  for (const o of objects) {
    if (o.attachedTo != null && objects.some((x) => x.id === o.attachedTo)) attached.set(o.attachedTo, [...(attached.get(o.attachedTo) ?? []), o])
    else loose.push(o)
  }
  for (const o of objects)
    for (const id of o.holding ?? []) {
      const held = all.find((x) => x.id === id && x.zone === 'Exile')
      if (held) attached.set(o.id, [held, ...(attached.get(o.id) ?? [])])
    }
  // The cards a permanent exiled that may be played (Painter's Studio's two) ride under it, to be played from there.
  for (const m of mayPlay)
    if (m.source != null && objects.some((x) => x.id === m.source) && !attached.get(m.source)?.some((x) => x.id === m.card)) {
      const card = all.find((x) => x.id === m.card && x.zone === 'Exile')
      if (card) attached.set(m.source, [card, ...(attached.get(m.source) ?? [])])
    }
  const isCreature = (o: ObjectView) => o.types?.includes('Creature') || (o.faceDown && o.hidden)
  const isLand = (o: ObjectView) => o.types?.includes('Land') && !isCreature(o)
  // Creatures first, then the other permanents (apart from them: see Row's split), each in the order they arrived.
  const creatures = loose.filter(isCreature)
  const front = [...creatures, ...loose.filter((o) => !isLand(o) && !isCreature(o))]
  return { lands: loose.filter(isLand), front, creatures: creatures.length, attached }
}

/**
 * Lands with the same name, nothing on them, in one pile, tapped or not: a land that taps stays in its pile, turned
 * sideways behind the untapped ones (the tapped first, each in the order it arrived), so tapping doesn't shift the row.
 */
function pile(lands: ObjectView[], attached: Map<number, ObjectView[]>) {
  const groups: ObjectView[][] = []
  for (const land of lands) {
    const plain = !land.counters && !attached.has(land.id)
    const group = plain ? groups.find((g) => g[0].cardName === land.cardName && !g[0].counters && !attached.has(g[0].id)) : undefined
    if (group) group.push(land)
    else groups.push([land])
  }
  return groups.map((g) => [...g.filter((x) => x.tapped), ...g.filter((x) => !x.tapped)])
}

/** A pile's own key, the same however its lands are tapped: its name and its first land to arrive. */
const pileKey = (group: ObjectView[]) => `${group[0].cardName}-${Math.min(...group.map((x) => x.id))}`

/** How far a pile reaches past its last card: a tapped land behind is wider than the untapped ones over it. */
function overhang(group: ObjectView[], width: number) {
  const reach = (o: ObjectView, i: number) => i * PILE_STEP + (sideways(o) ? width * TALL : width)
  return Math.max(0, Math.max(...group.map(reach)) - reach(group[group.length - 1], group.length - 1))
}

const TALL = 1.395
const GAP = 8
const PILE_STEP = 14
const ATTACH_STEP = 12
/** The space between the creatures and the other permanents in the front row. */
const SPLIT = 40

function groupsOf(objects: ObjectView[], attached: Map<number, ObjectView[]>, piles: boolean) {
  return piles ? pile(objects, attached) : objects.map((x) => [x])
}

/** A row's width as a + b * cardWidth, so the card width that fits the table can be solved for. */
function rowWidth(groups: ObjectView[][], attached: Map<number, ObjectView[]>, split = 0) {
  let a = Math.max(0, groups.length - 1) * GAP + (split > 0 && split < groups.length ? SPLIT : 0)
  let b = 0
  for (const group of groups) {
    b += group.some(sideways) ? TALL : 1
    a += (group.length - 1) * PILE_STEP + (attached.get(group[0].id)?.length ?? 0) * ATTACH_STEP
  }
  return { a, b }
}

/** A row of cards; with <paramref name="split"/>, the groups from that one on stand apart from those before (creatures, then the rest). */
function Row({ groups, attached, width, split = 0, playable }: { groups: ObjectView[][]; attached: Map<number, ObjectView[]>; width: number; split?: number; playable: Map<number, string | null> }) {
  return (
    <div className="bf-row">
      {groups.map((group, g) => (
        <div key={pileKey(group)} className={`bf-group${g === split && split > 0 ? ' bf-split' : ''}`} style={{ marginRight: overhang(group, width), marginLeft: g === split && split > 0 ? SPLIT : undefined }}>
          {group.map((o, i) => (
            // Each card starts a step to the right of the one behind it, whatever their widths.
            <div key={o.id} className="bf-host" style={{ marginLeft: i === 0 ? 0 : -(sideways(group[i - 1]) ? width * TALL : width) + PILE_STEP }}>
              {(attached.get(o.id) ?? []).map((a, j) => (
                <div key={a.id} className={`bf-attachment${a.zone === 'Battlefield' ? '' : playable.has(a.id) ? ' bf-may-play' : ' bf-held'}`}
                  title={a.zone === 'Battlefield' ? undefined : playable.has(a.id) ? `Exiled by ${o.name ?? 'this'}: may be played${playable.get(a.id) ? ` (${playable.get(a.id)!.toLowerCase()})` : ''}` : `Exiled by ${o.name ?? 'this'} until it leaves the battlefield`}
                  style={{ marginBottom: -width * 1.15, marginLeft: (j + 1) * ATTACH_STEP }}>
                  <CardSlot object={a} width={width} />
                </div>
              ))}
              <CardSlot object={o} width={width} />
            </div>
          ))}
        </div>
      ))}
    </div>
  )
}

/**
 * A player's graveyard and exile, side by side in the left pane: the opponent's at the top under their panel, yours at
 * the bottom over yours, sharing the space the prompt leaves as decisions change.
 */
export function ZonePiles({ player, top }: { player: PlayerView; top?: boolean }) {
  const box = useRef<HTMLDivElement>(null)
  const [room, setRoom] = useState(180)
  useEffect(() => {
    if (!box.current) return
    const observer = new ResizeObserver(([entry]) => setRoom(Math.max(0, entry.contentRect.height - 18)))
    observer.observe(box.current)
    return () => observer.disconnect()
  }, [])
  const width = Math.max(36, Math.min(114, Math.floor(room / (TALL + 0.2))))
  return (
    <div ref={box} className={`rail-room rail-graveyards${top ? ' top' : ''}`}>
      <GraveyardPile player={player} zone="Graveyard" width={width} room={room} />
      <GraveyardPile player={player} zone="Exile" width={width} room={room} />
    </div>
  )
}

/**
 * A graveyard or exile always in sight in the left pane: a straight stack, the card put there last whole at the near edge
 * and each one before it showing its name bar above it (closer together when there are many). A card the prompt offers
 * is clicked as on the battlefield (a flashback, a target, a card that may be played from exile); a click anywhere else
 * opens the zone.
 */
function GraveyardPile({ player, zone, width, room }: { player: PlayerView; zone: 'Graveyard' | 'Exile'; width: number; room: number }) {
  const view = useDuel(shown)
  const prompt = useDuel((s) => s.prompt)
  const ui = useDuel((s) => s.ui)
  const actions = useDuelActions()
  const logLine = useDuel((s) => s.logLine)
  const stackHover = useDuel((s) => s.stackHover)
  const held = (zone === 'Graveyard' ? player.graveyard : player.exile).map((id) => view?.objects.find((o) => o.id === id)).filter((x): x is ObjectView => !!x)
  // What an arrow points at in here comes to the top, the rest dimmed: under another card it looked as if that were the target.
  const pointed = new Set(pointedAt(view?.stack, stackHover, logLine).map((t) => t.object).filter((id): id is number => held.some((o) => o.id === id)))
  const cards = raised(held, pointed)
  const height = Math.round(width * TALL)
  // A name bar's worth of each card behind, less when that wouldn't fit.
  const bar = Math.max(12, Math.round(height * 0.11))
  const step = cards.length > 1 ? Math.max(0, Math.min(bar, (room - height) / (cards.length - 1))) : 0
  const open = () => actions.openZone({ player: player.id, zone })
  const label = zone === 'Graveyard' ? 'Graveyard' : 'Exile'
  return (
    <div className="bf-graveyard" style={{ width }} onClick={open} title={`${player.name} · ${label} (${cards.length})${zone === 'Graveyard' && cards.length > 0 ? `\nCard types: ${cardTypes(cards).join(', ')}` : ''}`}>
      <div className="bf-graveyard-label">{label}</div>
      <div className="bf-graveyard-stack">
        {cards.length === 0 ? <div className="bf-graveyard-empty" style={{ height }}>{label}</div> : cards.map((o, i) => {
          const highlight = highlightOf(o, prompt, ui)
          const live = highlight !== null && highlight !== 'dim' && highlight !== 'source'
          return (
            <div key={o.id} className={`bf-graveyard-card${pointed.size > 0 && !pointed.has(o.id) && !live ? ' unpointed' : ''}`} style={{ marginTop: i === 0 ? 0 : step - height, zIndex: i }} data-oid={o.id}
              data-strip={i < cards.length - 1 ? step : undefined}>
              <Card object={o} width={width} highlight={live ? highlight : null}
                onClick={(e) => { if (!live) return; e.stopPropagation(); actions.clickObject(o, { x: e.clientX, y: e.clientY }) }}
                onHover={(on) => actions.hover(on ? { object: o.id } : null)} />
            </div>
          )
        })}
        {zone === 'Graveyard' ? cards.length > 0 && <div className="bf-graveyard-count">{graveyardCount(cards)}</div> : cards.length > 1 && <div className="bf-graveyard-count">{cards.length}</div>}
      </div>
    </div>
  )
}

/** What a player brought to the table, under their cards: a playmat, and their library with whatever stands beside it. */
function Spread({ dress, cards }: { dress: Dress; cards: number }) {
  const picture = (url: string) => ({ backgroundImage: `url(${url})` })
  return (
    <>
      {dress.mat ? <div className="bf-mat" style={picture(dress.mat)} /> : null}
      <div className="bf-spread" aria-hidden="true">
        {dress.die ? <i className="bf-die" style={picture(dress.die)} /> : null}
        {dress.box ? <i className="bf-box" style={picture(dress.box)} /> : null}
        {dress.back ? <span className="bf-library">{Array.from({ length: Math.min(6, Math.ceil(cards / 8)) }, (_, i) => <i key={i} style={{ ...picture(dress.back!), left: -i, top: -i * 2 }} />)}<b>{cards}</b></span> : null}
      </div>
    </>
  )
}

/** One player's half of the table, in two centred rows. The opponent's is mirrored: their lands at the far edge. */
export function Battlefield({ player, mirrored }: { player: number; mirrored: boolean }) {
  const objects = useDuel((s) => shown(s)?.objects)
  const priority = useDuel((s) => { const v = shown(s); return !!v && !v.over && v.priorityPlayer === player })
  // What this side shows: its permanents, with whatever is attached to them, whoever controls that (an opponent's aura
  // on one of them lies under it here, as on MTGO); what's attached to the other side's permanents goes there.
  const mine = useMemo(() => sideOf(objects ?? [], player), [objects, player])
  const players = useDuel((s) => shown(s)?.players)
  const mayPlay = useMemo(() => (players ?? []).flatMap((p) => p.mayPlay ?? []), [players])
  const playable = useMemo(() => new Map(mayPlay.map((m) => [m.card, m.until])), [mayPlay])
  const { lands, front, creatures, attached } = rows(mine, objects ?? [], mayPlay)
  // This player's cards in exile they may play that no permanent of theirs holds: in the corner of their half.
  const loose = (players?.find((p) => p.id === player)?.mayPlay ?? [])
    .filter((m) => m.source == null || !mine.some((x) => x.id === m.source))
    .map((m) => ({ m, card: objects?.find((o) => o.id === m.card) }))
    .filter((x): x is { m: MayPlayView; card: ObjectView } => !!x.card)
  const cardSize = useDuel((s) => s.prefs.cardSize)
  const box = useRef<HTMLDivElement>(null)
  const [size, setSize] = useState({ width: 1000, height: 400 })
  useEffect(() => {
    const el = box.current
    if (!el) return
    const observer = new ResizeObserver(([entry]) => setSize({ width: entry.contentRect.width, height: entry.contentRect.height }))
    observer.observe(el)
    return () => observer.disconnect()
  }, [])
  const landGroups = groupsOf(lands, attached, true)
  const frontGroups = groupsOf(front, attached, false)
  // As tall as two rows allow, then narrower until the wider row fits across.
  const byHeight = (size.height - 14) / 2 / TALL
  const byWidth = Math.min(...[landGroups, frontGroups].map((g) => {
    const { a, b } = rowWidth(g, attached, g === frontGroups ? creatures : 0)
    return b > 0 ? (size.width - 24 - a) / b : Infinity
  }))
  // As large as the player asks for (the settings' card size), and never larger than fits.
  const width = Math.floor(Math.max(36, Math.min(cardSize, byHeight, byWidth)))
  const actions = useDuelActions()
  useEffect(() => { if (!mirrored) actions.fieldCardWidth(width) }, [actions, mirrored, width])
  const frontRow = <Row groups={frontGroups} attached={attached} width={width} split={creatures} playable={playable} />
  const landRow = <Row groups={landGroups} attached={attached} width={width} playable={playable} />
  const dress = pictures.dress?.(!mirrored)
  return (
    <div className={`battlefield ${mirrored ? 'opponent' : 'mine'} ${priority ? 'has-priority' : ''}${dress ? ' dressed' : ''}`} ref={box} data-pid-zone={player}>
      {dress ? <Spread dress={dress} cards={players?.find((p) => p.id === player)?.libraryCount ?? 0} /> : null}
      {mirrored ? <>{landRow}{frontRow}</> : <>{frontRow}{landRow}</>}
      {loose.length > 0 ? (
        <div className="bf-may-play-corner">
          <div className="bf-may-play-label">Exiled, may be played</div>
          <div className="bf-may-play-cards">
            {loose.map(({ m, card }) => (
              <div key={card.id} className="bf-may-play-card" title={m.until ?? 'May be played'}>
                <CardSlot object={card} width={Math.round(width * 0.8)} />
                {m.until ? <div className="bf-may-play-until">{m.until}</div> : null}
              </div>
            ))}
          </div>
        </div>
      ) : null}
    </div>
  )
}

/**
 * Blockers stand opposite what they block: each blocking creature (declared, or picked while declaring) is moved sideways
 * until it's centred on its attacker, several blockers of one attacker side by side around it, and what lies there makes
 * room (a Glimmer under the creature that moved over it looked gone); the arrows stay. Measured
 * from where the rows put the cards, again whenever the board or the window changes.
 */
export function BlockAlignment() {
  const view = useDuel(shown)
  const pending = useDuel((s) => s.ui.blocks)
  const [size, setSize] = useState(0)
  useEffect(() => {
    const onResize = () => setSize((x) => x + 1)
    window.addEventListener('resize', onResize)
    return () => window.removeEventListener('resize', onResize)
  }, [])
  useLayoutEffect(() => {
    const hosts = (id: number) => document.querySelector<HTMLElement>(`.battlefield [data-oid="${id}"]`)?.closest<HTMLElement>('.bf-host') ?? null
    for (const el of document.querySelectorAll<HTMLElement>('.bf-host[data-aligned]')) {
      el.style.transform = ''
      delete el.dataset.aligned
    }
    // Each attacker with its blockers, in the order they were declared.
    const byAttacker = new Map<number, number[]>()
    const add = (blocker: number, attacker: number) => {
      if ([...byAttacker.values()].some((x) => x.includes(blocker))) return
      byAttacker.set(attacker, [...(byAttacker.get(attacker) ?? []), blocker])
    }
    for (const o of view?.objects ?? []) if (o.zone === 'Battlefield') for (const attacker of o.blocking ?? []) add(o.id, attacker)
    for (const b of pending) add(b.blocker, b.attacker)
    const wanted = new Map<HTMLElement, number>()
    for (const [attacker, blockers] of byAttacker) {
      const target = document.querySelector(`.battlefield [data-oid="${attacker}"]`)?.getBoundingClientRect()
      if (!target) continue
      const els = blockers.map(hosts).filter((x): x is HTMLElement => !!x)
      const widths = els.map((x) => x.getBoundingClientRect().width)
      const total = widths.reduce((a, b) => a + b, 0) + GAP * Math.max(0, els.length - 1)
      let left = target.left + target.width / 2 - total / 2
      els.forEach((el, i) => {
        wanted.set(el, left)
        left += widths[i] + GAP
      })
    }
    const moves: [HTMLElement, number][] = []
    for (const row of new Set([...wanted.keys()].map((el) => el.closest<HTMLElement>('.bf-row')))) {
      if (!row) continue
      // (Lands in a pile lie over each other on purpose: only the blocker among them moves.)
      const piled = [...row.children].some((g) => g.children.length > 1)
      const cards = [...row.querySelectorAll<HTMLElement>('.bf-host')].filter((el) => !piled || wanted.has(el))
      const rects = cards.map((el) => el.getBoundingClientRect())
      const room = row.getBoundingClientRect()
      const at = makeRoom(cards.map((el, i) => ({ left: rects[i].left, width: rects[i].width, wanted: wanted.get(el) })), room.left, room.right, GAP)
      cards.forEach((el, i) => moves.push([el, at[i] - rects[i].left]))
    }
    for (const [el, dx] of moves) {
      if (Math.abs(dx) < 1) continue
      el.style.transform = `translateX(${Math.round(dx)}px)`
      el.dataset.aligned = '1'
    }
  }, [view, pending, size])
  return null
}

/** The hand: cards as tall as the pane (its height is the player's to drag), overlapping when there are too many to fit. */
export function Hand({ player, height }: { player: number; height: number }) {
  const view = useDuel(shown)
  const ids = view?.players.find((p) => p.id === player)?.hand ?? []
  const cards = ids.map((id) => view?.objects.find((o) => o.id === id)).filter((x): x is ObjectView => !!x)
  const box = useRef<HTMLDivElement>(null)
  const [room, setRoom] = useState(1000)
  useEffect(() => {
    const el = box.current
    if (!el) return
    const observer = new ResizeObserver(([entry]) => setRoom(entry.contentRect.width))
    observer.observe(el)
    return () => observer.disconnect()
  }, [])
  const width = Math.max(40, Math.floor((height - 20) / TALL))
  const step = cards.length > 1 ? Math.min(width + 6, (room - width) / (cards.length - 1)) : width
  return (
    <div className="hand" ref={box}>
      {cards.map((o, i) => (
        <div key={o.id} className="hand-card" style={{ marginLeft: i === 0 ? 0 : step - width }}>
          <CardSlot object={o} width={width} />
        </div>
      ))}
    </div>
  )
}

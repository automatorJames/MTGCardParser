import { useEffect, useMemo, useRef, useState, type MouseEvent } from 'react'
import { sameTarget, useDuel, useDuelActions, type UiState, shown } from '../store'
import type { ObjectView, PromptView } from '../types'
import { Card, type Highlight } from './Card'
import { useBlockPreview } from '../useBlockPreview'

/** How a card should look given the prompt: something to click, a candidate, picked, attacking or blocking. */
export function highlightOf(object: ObjectView, prompt: PromptView | null, ui: UiState): Highlight {
  if (!prompt) return null
  switch (prompt.kind) {
    case 'action':
      // An option pointed at: its card alone stays lit.
      if (ui.focus != null && object.id !== ui.focus) return 'dim'
      // Tapping for mana is always there for an untapped land; only other things to do light a card up.
      if (prompt.actions?.some((x) => x.object === object.id && !x.disabled && x.kind !== 'pass' && x.kind !== 'mana' && x.kind !== 'untap')) return 'playable'
      // A land tapped by hand can be clicked again to untap it.
      return prompt.actions?.some((x) => x.object === object.id && (x.kind === 'mana' || x.kind === 'untap')) ? 'mana' : null
    case 'targets':
    case 'bottom':
      if (ui.selected.some((x) => sameTarget(x, { object: object.id }))) return 'selected'
      if (prompt.candidates?.some((x) => x.object === object.id)) return 'candidate'
      // Choosing targets, everything else steps back so what can be chosen stands out; the card being cast stays lit.
      return prompt.kind === 'targets' && object.id !== prompt.source ? 'dim' : null
    case 'attackers':
      if (ui.attackers.includes(object.id)) return 'attacker'
      return prompt.attackers?.includes(object.id) ? 'candidate' : null
    case 'blockers':
      if (ui.blocker === object.id) return 'pending'
      if (ui.blocks.some((x) => x.blocker === object.id)) return 'blocker'
      if (ui.blocker !== null && prompt.blocks?.some((x) => x.blocker === ui.blocker && x.attacker === object.id)) return 'candidate'
      return prompt.blocks?.some((x) => x.blocker === object.id) ? 'candidate' : null
    default:
      return null
  }
}

/** A card on the table or in hand, wired to the prompt: click to act, hover to preview. */
export function CardSlot({ object, width }: { object: ObjectView; width: number }) {
  const prompt = useDuel((s) => s.prompt)
  const ui = useDuel((s) => s.ui)
  const actions = useDuelActions()
  const highlight = highlightOf(object, prompt, ui)
  // Declaring blockers: the damage this creature would take as the blocks stand, lethal in red.
  const taking = useBlockPreview()?.damage.get(object.id)
  const dies = taking != null && taking >= Math.max(0, (object.toughness ?? 0) - (object.damage ?? 0))
  const onClick = (e: MouseEvent) => {
    e.stopPropagation()
    actions.clickObject(object, { x: e.clientX, y: e.clientY })
  }
  const onHover = (on: boolean) => actions.hover(on ? { object: object.id } : null)
  // A tapped card turns sideways, so its slot is as wide as the card is tall.
  const height = Math.round(width * 1.395)
  return (
    <div
      className={`card-slot ${object.tapped ? 'tapped' : ''}`}
      data-oid={object.id}
      style={{ width: object.tapped ? height : width, height: object.tapped ? width : height }}
    >
      <Card object={object} width={width} highlight={highlight} onClick={onClick} onHover={onHover} />
      {taking ? <div className={`damage-preview${dies ? ' lethal' : ''}`} title={dies ? 'Would be destroyed' : 'Damage it would take'}>{taking}</div> : null}
    </div>
  )
}

/** Permanents in MTGO's two rows: lands at the back, everything else in front; attachments ride on their host. */
function rows(objects: ObjectView[]) {
  const attached = new Map<number, ObjectView[]>()
  const loose: ObjectView[] = []
  for (const o of objects) {
    if (o.attachedTo != null && objects.some((x) => x.id === o.attachedTo)) attached.set(o.attachedTo, [...(attached.get(o.attachedTo) ?? []), o])
    else loose.push(o)
  }
  const isCreature = (o: ObjectView) => o.types?.includes('Creature') || (o.faceDown && o.hidden)
  const isLand = (o: ObjectView) => o.types?.includes('Land') && !isCreature(o)
  // Creatures first, then the other permanents, each in the order they arrived.
  const front = [...loose.filter(isCreature), ...loose.filter((o) => !isLand(o) && !isCreature(o))]
  return { lands: loose.filter(isLand), front, attached }
}

/** Lands with the same name and state, nothing on them, in one pile. */
function pile(lands: ObjectView[], attached: Map<number, ObjectView[]>) {
  const groups: ObjectView[][] = []
  for (const land of lands) {
    const plain = !land.counters && !attached.has(land.id)
    const group = plain ? groups.find((g) => g[0].cardName === land.cardName && !!g[0].tapped === !!land.tapped && !g[0].counters && !attached.has(g[0].id)) : undefined
    if (group) group.push(land)
    else groups.push([land])
  }
  return groups
}

const TALL = 1.395
const GAP = 8
const PILE_STEP = 14
const ATTACH_STEP = 12

function groupsOf(objects: ObjectView[], attached: Map<number, ObjectView[]>, piles: boolean) {
  return piles ? pile(objects, attached) : objects.map((x) => [x])
}

/** A row's width as a + b * cardWidth, so the card width that fits the table can be solved for. */
function rowWidth(groups: ObjectView[][], attached: Map<number, ObjectView[]>) {
  let a = Math.max(0, groups.length - 1) * GAP
  let b = 0
  for (const group of groups) {
    b += group[0].tapped ? TALL : 1
    a += (group.length - 1) * PILE_STEP + (attached.get(group[0].id)?.length ?? 0) * ATTACH_STEP
  }
  return { a, b }
}

function Row({ groups, attached, width }: { groups: ObjectView[][]; attached: Map<number, ObjectView[]>; width: number }) {
  return (
    <div className="bf-row">
      {groups.map((group) => (
        <div key={group[0].id} className="bf-group">
          {group.map((o, i) => (
            <div key={o.id} className="bf-host" style={{ marginLeft: i === 0 ? 0 : -(o.tapped ? width * TALL : width) + PILE_STEP }}>
              {(attached.get(o.id) ?? []).map((a, j) => (
                <div key={a.id} className="bf-attachment" style={{ marginBottom: -width * 1.15, marginLeft: (j + 1) * ATTACH_STEP }}>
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

/** One player's half of the table, in two centred rows. The opponent's is mirrored: their lands at the far edge. */
export function Battlefield({ player, mirrored }: { player: number; mirrored: boolean }) {
  const objects = useDuel((s) => shown(s)?.objects)
  const priority = useDuel((s) => { const v = shown(s); return !!v && !v.over && v.priorityPlayer === player })
  const mine = useMemo(() => (objects ?? []).filter((o) => o.zone === 'Battlefield' && o.controller === player && !o.phasedOut), [objects, player])
  const { lands, front, attached } = rows(mine)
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
    const { a, b } = rowWidth(g, attached)
    return b > 0 ? (size.width - 8 - a) / b : Infinity
  }))
  const width = Math.floor(Math.max(36, Math.min(170, byHeight, byWidth)))
  const frontRow = <Row groups={frontGroups} attached={attached} width={width} />
  const landRow = <Row groups={landGroups} attached={attached} width={width} />
  return (
    <div className={`battlefield ${mirrored ? 'opponent' : 'mine'} ${priority ? 'has-priority' : ''}`} ref={box} data-pid-zone={player}>
      {mirrored ? <>{landRow}{frontRow}</> : <>{frontRow}{landRow}</>}
    </div>
  )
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

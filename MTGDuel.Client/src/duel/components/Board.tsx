import { useEffect, useMemo, useRef, useState, type MouseEvent } from 'react'
import { sameTarget, useDuel, useDuelActions, type UiState } from '../store'
import type { ObjectView, PromptView } from '../types'
import { Card, type Highlight } from './Card'

/** How a card should look given the prompt: something to click, a candidate, picked, attacking or blocking. */
export function highlightOf(object: ObjectView, prompt: PromptView | null, ui: UiState): Highlight {
  if (!prompt) return null
  switch (prompt.kind) {
    case 'action':
      return prompt.actions?.some((x) => x.object === object.id && x.kind !== 'pass') ? 'playable' : null
    case 'targets':
    case 'bottom':
      if (ui.selected.some((x) => sameTarget(x, { object: object.id }))) return 'selected'
      return prompt.candidates?.some((x) => x.object === object.id) ? 'candidate' : null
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
    </div>
  )
}

/** Permanents grouped as MTGO lays them out: lands, creatures, everything else; matching untapped plain lands stacked. */
function rows(objects: ObjectView[]) {
  const attached = new Map<number, ObjectView[]>()
  const loose: ObjectView[] = []
  for (const o of objects) {
    if (o.attachedTo != null && objects.some((x) => x.id === o.attachedTo)) attached.set(o.attachedTo, [...(attached.get(o.attachedTo) ?? []), o])
    else loose.push(o)
  }
  const isCreature = (o: ObjectView) => o.types?.includes('Creature') || (o.faceDown && o.hidden)
  const lands = loose.filter((o) => o.types?.includes('Land') && !isCreature(o))
  const creatures = loose.filter(isCreature)
  const others = loose.filter((o) => !lands.includes(o) && !creatures.includes(o))
  return { lands, creatures, others, attached }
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

function Row({ objects, attached, width, piles }: { objects: ObjectView[]; attached: Map<number, ObjectView[]>; width: number; piles?: boolean }) {
  const groups = piles ? pile(objects, attached) : objects.map((x) => [x])
  return (
    <div className="bf-row">
      {groups.map((group) => (
        <div key={group[0].id} className="bf-group">
          {group.map((o, i) => (
            <div key={o.id} className="bf-host" style={{ marginLeft: i === 0 ? 0 : -(o.tapped ? width * 1.395 : width) + 14 }}>
              {(attached.get(o.id) ?? []).map((a, j) => (
                <div key={a.id} className="bf-attachment" style={{ marginBottom: -width * 1.15, marginLeft: (j + 1) * 12 }}>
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

/** One player's half of the table. The opponent's is mirrored: their lands at the far edge, creatures toward the middle. */
export function Battlefield({ player, mirrored }: { player: number; mirrored: boolean }) {
  const objects = useDuel((s) => s.view?.objects)
  const mine = useMemo(() => (objects ?? []).filter((o) => o.zone === 'Battlefield' && o.controller === player && !o.phasedOut), [objects, player])
  const { lands, creatures, others, attached } = rows(mine)
  const box = useRef<HTMLDivElement>(null)
  const [height, setHeight] = useState(400)
  useEffect(() => {
    const el = box.current
    if (!el) return
    const observer = new ResizeObserver(([entry]) => setHeight(entry.contentRect.height))
    observer.observe(el)
    return () => observer.disconnect()
  }, [])
  // Two rows of cards fill the half; a crowded row would shrink further (a later refinement).
  const width = Math.max(60, Math.min(170, Math.floor((height - 24) / 2 / 1.395)))
  const front = <Row objects={creatures} attached={attached} width={width} />
  const back = (
    <div className="bf-back">
      <Row objects={lands} attached={attached} width={width} piles />
      <Row objects={others} attached={attached} width={width} />
    </div>
  )
  return (
    <div className={`battlefield ${mirrored ? 'opponent' : 'mine'}`} ref={box} data-pid-zone={player}>
      {mirrored ? <>{back}{front}</> : <>{front}{back}</>}
    </div>
  )
}

export function Hand({ player }: { player: number }) {
  const view = useDuel((s) => s.view)
  const ids = view?.players.find((p) => p.id === player)?.hand ?? []
  const cards = ids.map((id) => view?.objects.find((o) => o.id === id)).filter((x): x is ObjectView => !!x)
  return (
    <div className="hand">
      {cards.map((o) => <CardSlot key={o.id} object={o} width={150} />)}
    </div>
  )
}

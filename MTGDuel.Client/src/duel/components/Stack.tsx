import { sameTarget, useDuel, useDuelActions, shown } from '../store'
import type { StackItemView } from '../types'
import { Card } from './Card'
import { RulesLine } from './Symbols'

const TALL = 1.395

/** One spell or ability on the stack: the spell's card, or the source's card under a band saying what the ability does. */
function StackCard({ item, width, top }: { item: StackItemView; width: number; top: boolean }) {
  const view = useDuel(shown)
  const actions = useDuelActions()
  const object = item.source != null ? view?.objects.find((o) => o.id === item.source) : undefined
  const mine = item.controller === view?.viewer
  const named = (t: { object?: number | null; player?: number | null }) =>
    t.player != null ? view?.players.find((p) => p.id === t.player)?.name : view?.objects.find((o) => o.id === t.object)?.name ?? 'a card'
  const hover = (on: boolean) => {
    actions.hover(on ? (object ? { object: object.id } : item.cardName ? { cardName: item.cardName } : null) : null)
    actions.hoverStack(on ? item.id : null)
  }
  const ability = item.kind !== 'Spell'
  // As a target: a spell is its card, an ability its place on the stack.
  const prompt = useDuel((s) => s.prompt)
  const selected = useDuel((s) => s.ui.selected)
  const self = ability ? { ability: item.id } : { object: item.source ?? undefined }
  const targeting = prompt?.kind === 'targets'
  const highlight = !targeting ? null
    : selected.some((x) => sameTarget(x, self)) ? 'selected'
    : prompt.candidates?.some((x) => sameTarget(x, self)) ? 'candidate'
    : 'dim'
  const onClick = highlight === 'candidate' || highlight === 'selected' ? () => actions.toggleTarget(self) : undefined
  return (
    <div className={`stack-card ${mine ? 'mine' : 'theirs'} ${top ? 'top' : ''}`} data-sid={item.id} style={{ width }}>
      <Card object={ability ? undefined : object} cardName={ability || !object ? item.cardName ?? item.sourceName ?? undefined : undefined} width={width} onHover={hover} highlight={highlight} onClick={onClick} />
      {ability || item.targets.length || item.x ? (
        <div className="stack-band">
          {ability ? <div className="stack-band-kind">{item.kind === 'Triggered' ? 'Trigger' : 'Ability'}</div> : null}
          {ability && item.text ? <div className="stack-band-text"><RulesLine text={item.text} /></div> : null}
          {item.x ? <div className="stack-band-text">X = {item.x}</div> : null}
          {item.targets.length ? <div className="stack-band-text">→ {item.targets.map(named).join(', ')}</div> : null}
        </div>
      ) : null}
    </div>
  )
}

/**
 * The stack as cards, cascading down from the oldest with the top of the stack in front, laid over the table where
 * the two battlefields meet.
 */
export function StackView({ height }: { height: number }) {
  const stack = useDuel((s) => shown(s)?.stack)
  const fieldWidth = useDuel((s) => s.fieldCardWidth)
  const cardSize = useDuel((s) => s.prefs.cardSize)
  if (!stack?.length) return null
  // Each card under the top shows its name bar; the top card is shown whole. As large as the battlefield's cards, and
  // smaller only where the cascade wouldn't fit the table's height.
  const peek = 30
  const width = Math.floor(Math.max(90, Math.min(fieldWidth || cardSize, (height * 0.95 - 24 - peek * (stack.length - 1)) / TALL)))
  return (
    <div className="stack-view">
      <div className="stack-heading">Stack · {stack.length}</div>
      <div className="stack-cascade">
        {stack.map((item, i) => (
          <div key={item.id} className="stack-slot" style={{ marginTop: i === 0 ? 0 : peek - width * TALL }}>
            <StackCard item={item} width={width} top={i === stack.length - 1} />
          </div>
        ))}
      </div>
    </div>
  )
}

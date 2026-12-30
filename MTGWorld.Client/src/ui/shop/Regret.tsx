import { useEffect, useRef, useState } from 'react'
import './yours.css'
import { usePlayer, world } from '../../cards/world.ts'

/** What the server says can still be undone (Shops/Regret.cs): the last deal in this shop. */
interface Back { shop: number; kind: 'sold' | 'bought' | 'swapped'; name: string; count: number; price: number }
const DID = { sold: 'sale', bought: 'purchase', swapped: 'swap' } as const

const told = (b: Back) => b.kind === 'bought' ? `Changed your mind? I\u2019ll have ${b.count > 1 ? 'them' : 'it'} back, and here are your ${b.price} coins.`
  : b.kind === 'swapped' ? 'Changed your mind? Here is what you gave me. We\u2019ll say no more about it.'
    : `Changed your mind? Here ${b.count > 1 ? 'they all are' : 'it is'}, for just what I paid you.`

/** Undoing the last deal at this counter, by the button or by Ctrl and Z; then the one before it. */
export function Undo({ shop, onBack, onNo }: { shop: number; onBack: (says: string) => Promise<void>; onNo: (says: string) => void }) {
  const last = usePlayer()?.parts.back as Back | null | undefined, back = last?.shop === shop ? last : null, [busy, setBusy] = useState(false), now = useRef(() => {})
  now.current = () => {
    if (!back || busy) return
    setBusy(true)
    world.change(`/shops/${shop}/back`).then(() => onBack(told(back))).catch(e => onNo((e as Error).message)).finally(() => setBusy(false))
  }
  useEffect(() => {
    const f = (e: KeyboardEvent) => {
      if (!(e.ctrlKey || e.metaKey) || e.shiftKey || e.altKey || e.key.toLowerCase() !== 'z') return
      // In a field with something in it the browser undoes what was written.
      if (e.target instanceof HTMLInputElement && e.target.type === 'search' && e.target.value) return
      e.preventDefault()
      now.current()
    }
    addEventListener('keydown', f)
    return () => removeEventListener('keydown', f)
  }, [])
  const what = back ? `${DID[back.kind]} of ${back.count > 1 ? `${back.count} ` : ''}${back.name}` : ''
  return <button className="undo" disabled={!back || busy} title={back ? `Undo the ${what}${back.price ? ` for ${back.price} coins` : ''} (Ctrl+Z)` : 'Nothing to undo here yet (Ctrl+Z)'} onClick={() => now.current()}><b aria-hidden="true">{'\u21b6'}</b><span>Undo{back ? ` ${what}` : ''}</span><kbd>Ctrl+Z</kbd></button>
}

/** What stands in the head of a counter's page: undo, and a lamp that says whether a click buys and sells at once, which it does while Ctrl is held. */
export function Helps({ quick, ...undo }: { quick: boolean | null } & Parameters<typeof Undo>[0]) {
  return (
    <div className="counter-helps">
      <Undo {...undo} />
      {quick === null ? null : <span className={`lamp${quick ? ' on' : ''}`} title="While you hold Ctrl, a click on a card buys or sells it at once"><i aria-hidden="true" />{quick ? 'One click buys and sells' : <><kbd>Ctrl</kbd> One-click trading</>}</span>}
    </div>
  )
}

import { type ReactNode, type SyntheticEvent, useCallback, useEffect, useRef, useState } from 'react'
import { createPortal } from 'react-dom'
import './ask.css'

// The page's own questions and warnings, in place of the browser's boxes, which look like nothing in the game and stop everything else while they stand there.

export interface Question {
  title: string
  text?: string
  /** What is on the button that goes ahead, and on the one that doesn't. With no other there is only something to be told, and one button to be rid of it. */
  yes: string
  no?: string
  /** Whether something is lost by it: then going ahead isn't what Enter does. */
  grave?: boolean
}

interface Open { question: Question; answer: (yes: boolean) => void }

/** Says how to ask something, which gives whether the player went ahead, and what is to be drawn for it, wherever in the page: it lies above all else. */
export function useAsk(): { ask: (question: Question) => Promise<boolean>; asking: ReactNode } {
  const [open, setOpen] = useState<Open | null>(null), last = useRef<Open | null>(null)
  const ask = useCallback((question: Question) => new Promise<boolean>((answer) => {
    // One that is still open when another comes hasn't been agreed to.
    last.current?.answer(false)
    last.current = { question, answer: (yes) => { last.current = null; setOpen(null); answer(yes) } }
    setOpen(last.current)
  }), [])
  // Whoever has gone from the page meanwhile hasn't agreed either.
  useEffect(() => () => last.current?.answer(false), [])
  return { ask, asking: open ? createPortal(<Ask {...open} />, document.body) : null }
}

const stop = (e: SyntheticEvent) => e.stopPropagation()

function Ask({ question: { title, text, yes, no, grave }, answer }: Open) {
  const box = useRef<HTMLDivElement>(null)
  useEffect(() => {
    const before = document.activeElement
    box.current?.querySelector<HTMLButtonElement>('.first')?.focus()
    // No key gets through to what is behind it: the duel would pass priority, and the world walk on.
    const key = (e: KeyboardEvent) => {
      e.stopImmediatePropagation()
      if (e.key === 'Escape') { e.preventDefault(); answer(false); return }
      const buttons = [...box.current?.querySelectorAll('button') ?? []], at = buttons.indexOf(document.activeElement as HTMLButtonElement)
      if (['Tab', 'ArrowLeft', 'ArrowRight'].includes(e.key)) { e.preventDefault(); buttons[(at + 1) % buttons.length]?.focus() }
      else if (e.key !== 'Enter' && e.key !== ' ') e.preventDefault()
      else if (at < 0 || e.repeat) e.preventDefault()
    }
    window.addEventListener('keydown', key, true)
    return () => { window.removeEventListener('keydown', key, true); if (before instanceof HTMLElement) before.focus({ preventScroll: true }) }
  }, [answer])
  return (
    <div className="ask-veil" onClick={(e) => { stop(e); if (e.target === e.currentTarget) answer(false) }} onPointerDown={stop} onPointerUp={stop} onMouseDown={stop} onMouseUp={stop} onDoubleClick={stop} onContextMenu={(e) => { e.preventDefault(); stop(e) }}>
      <div ref={box} className="ask-box" role="alertdialog" aria-modal="true" aria-label={title}>
        <h3>{title}</h3>
        {text ? <p>{text}</p> : null}
        <footer>
          {no ? <button className={grave ? 'first' : ''} onClick={() => answer(false)}>{no}</button> : null}
          <button className={`${grave ? 'grave' : 'go'}${grave && no ? '' : ' first'}`} onClick={() => answer(true)}>{yes}</button>
        </footer>
      </div>
    </div>
  )
}

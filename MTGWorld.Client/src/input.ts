/**
 * The mouse. The player follows the cursor, so there is nothing to hold down: left acts, right jumps, middle dashes.
 * A few keys do the same, for a hand without a middle button.
 */
export class Input {
  private readonly stop = new AbortController()
  /** Where the cursor is over the world, or null while it is elsewhere. */
  pointer: { x: number; y: number } | null = null
  onKey: (code: string) => void = () => {}
  onAct: () => void = () => {}
  onJump: () => void = () => {}
  onDash: () => void = () => {}
  onWheel: (by: number) => void = () => {}

  constructor(on: HTMLElement) {
    const signal = this.stop.signal
    addEventListener('keydown', e => {
      if (e.ctrlKey || e.metaKey || e.altKey) return
      if (e.code === 'Space') e.preventDefault()
      if (!e.repeat) this.onKey(e.code)
    }, { signal })
    const at = (e: MouseEvent) => { this.pointer = { x: e.offsetX, y: e.offsetY } }
    on.addEventListener('pointermove', at, { signal })
    on.addEventListener('pointerleave', () => { this.pointer = null }, { signal })
    addEventListener('blur', () => { this.pointer = null }, { signal })
    // Mouse events rather than pointer events, which leave out a button pressed while another is down.
    on.addEventListener('mousedown', e => {
      // Or the middle button would start the browser scrolling.
      e.preventDefault()
      at(e)
      if (e.button === 0) this.onAct()
      else if (e.button === 1) this.onDash()
      else if (e.button === 2) this.onJump()
    }, { signal })
    on.addEventListener('contextmenu', e => e.preventDefault(), { signal })
    on.addEventListener('auxclick', e => e.preventDefault(), { signal })
    on.addEventListener('wheel', e => { e.preventDefault(); this.onWheel(-Math.sign(e.deltaY)) }, { signal, passive: false })
  }

  dispose() { this.stop.abort() }
}

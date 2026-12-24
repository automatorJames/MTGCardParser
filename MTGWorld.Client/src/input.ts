/** The mouse, which the game gives its meaning to, and the keys. */
export class Input {
  private readonly stop = new AbortController()
  private held = false
  private since = 0
  /** Where the cursor is over the world, or null while it is elsewhere. */
  pointer: { x: number; y: number } | null = null
  /** Everywhere the cursor has been since the game last looked, which it empties: a fast hand passes through more places than there are frames. */
  trail: { x: number; y: number; at: number }[] = []
  /** Whether the game is listening at all. */
  enabled = true
  onKey: (code: string) => void = () => {}
  onLeft: () => void = () => {}
  onRight: () => void = () => {}
  onWheel: (by: number) => void = () => {}

  constructor(on: HTMLElement) {
    const signal = this.stop.signal
    addEventListener('keydown', e => {
      if (!this.enabled || e.ctrlKey || e.metaKey || e.altKey) return
      if (e.code === 'Space') e.preventDefault()
      if (!e.repeat) this.onKey(e.code)
    }, { signal })
    const at = (e: MouseEvent) => { this.pointer = { x: e.offsetX, y: e.offsetY } }
    on.addEventListener('pointermove', e => {
      at(e)
      const left = e.clientX - e.offsetX, top = e.clientY - e.offsetY, all = e.getCoalescedEvents?.() ?? []
      for (const m of all.length ? all : [e]) this.trail.push({ x: m.clientX - left, y: m.clientY - top, at: m.timeStamp / 1000 })
      if (this.trail.length > 400) this.trail.splice(0, 200)
    }, { signal })
    on.addEventListener('pointerleave', () => { this.pointer = null }, { signal })
    addEventListener('blur', () => { this.pointer = null; this.held = false }, { signal })
    addEventListener('mouseup', e => { if (e.button === 0) this.held = false }, { signal })
    // Mouse events rather than pointer events, which leave out a button pressed while another is down.
    on.addEventListener('mousedown', e => {
      // Or the middle button would start the browser scrolling.
      e.preventDefault()
      at(e)
      if (!this.enabled) return
      if (e.button === 0) { this.held = true; this.since = performance.now(); this.onLeft() }
      else if (e.button === 2) this.onRight()
    }, { signal })
    on.addEventListener('contextmenu', e => e.preventDefault(), { signal })
    on.addEventListener('auxclick', e => e.preventDefault(), { signal })
    on.addEventListener('wheel', e => { e.preventDefault(); this.onWheel(-Math.sign(e.deltaY)) }, { signal, passive: false })
  }

  /** The left button has been down long enough to mean "this way" rather than "to there". */
  get leading(): boolean { return this.held && performance.now() - this.since > 220 }

  dispose() { this.stop.abort() }
}

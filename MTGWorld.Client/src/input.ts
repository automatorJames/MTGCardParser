/** What a mouse event calls the button that goes forward. */
const FORWARD = 4

/** The mouse, which the game gives its meaning to, and the keys. */
export class Input {
  private readonly stop = new AbortController()
  private held = false
  private since = 0
  /** Where the cursor is over the world, or null while it is elsewhere. */
  pointer: { x: number; y: number } | null = null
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
    on.addEventListener('pointermove', at, { signal })
    on.addEventListener('pointerleave', () => { if (!this.held) this.pointer = null }, { signal })
    // Whoever is leading goes on doing so with the cursor over a button, or off the edge of the window.
    addEventListener('mousemove', e => { if (this.held) { const o = on.getBoundingClientRect(); this.pointer = { x: e.clientX - o.left, y: e.clientY - o.top } } }, { signal })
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
    // Nor does the map or a button under the cursor keep whoever is leading from striking.
    addEventListener('mousedown', e => { if (this.held && this.enabled && e.button === 2 && e.target !== on) this.onRight() }, { signal })
    // The button at the thumb that goes forward jumps, whatever the cursor is over and whatever else is held, and never takes the browser to another page.
    for (const kind of ['mousedown', 'mouseup', 'auxclick'] as const) addEventListener(kind, e => {
      if (e.button !== FORWARD) return
      e.preventDefault()
      if (kind === 'mousedown' && this.enabled) this.onKey('Space')
    }, { signal, capture: true })
    on.addEventListener('contextmenu', e => e.preventDefault(), { signal })
    on.addEventListener('auxclick', e => e.preventDefault(), { signal })
    on.addEventListener('wheel', e => { e.preventDefault(); this.onWheel(-Math.sign(e.deltaY)) }, { signal, passive: false })
  }

  /** The left button has been down long enough to mean "this way" rather than "to there". */
  get leading(): boolean { return this.held && performance.now() - this.since > 220 }

  dispose() { this.stop.abort() }
}

import { Stick } from './stick.ts'

/** How long the left button is down before it means "this way" rather than "to there", in milliseconds, unless the mouse has moved so far by then, in pixels. */
const HOLD = 220, MOVED = 5

/** The mouse, which the game gives its meaning to, and the keys. */
export class Input {
  private readonly stop = new AbortController()
  private held = false
  private since = 0
  private moved = 0
  private last = { x: 0, y: 0 }
  /** Which way the player is led while the left button is held, and which way a blow is pointed that is struck meanwhile. */
  readonly way = new Stick()
  readonly blade = new Stick()
  /** Whether it is the blow that the mouse is turning just now, and not the player. */
  striking = false
  /** Where the cursor is over the world, or null while it is elsewhere. */
  pointer: { x: number; y: number } | null = null
  /** Whether the player is to go slowly. */
  slow = false
  /** Whether the game is listening at all. */
  enabled = true
  onKey: (code: string) => void = () => {}
  onLeft: () => void = () => {}
  onRight: () => void = () => {}
  onWheel: (by: number) => void = () => {}

  constructor(on: HTMLElement) {
    const signal = this.stop.signal
    const ctrl = (e: KeyboardEvent | MouseEvent) => { this.slow = e.ctrlKey }
    addEventListener('keydown', e => {
      ctrl(e)
      // With Ctrl held one goes slowly, and may want to jump; anything else with it is the browser's.
      if (!this.enabled || e.metaKey || e.altKey || (e.ctrlKey && e.code !== 'Space' && !e.code.startsWith('Shift'))) return
      if (e.code === 'Space') e.preventDefault()
      if (!e.repeat) this.onKey(e.code)
    }, { signal })
    addEventListener('keyup', ctrl, { signal })
    const at = (e: MouseEvent) => { ctrl(e); this.pointer = { x: e.offsetX, y: e.offsetY } }
    on.addEventListener('pointermove', at, { signal })
    on.addEventListener('pointerleave', () => { this.pointer = null }, { signal })
    // Heard wherever the cursor has got to, as the button may be held beyond the edge of the window.
    addEventListener('mousemove', e => {
      const x = e.clientX - this.last.x, y = e.clientY - this.last.y
      this.last = { x: e.clientX, y: e.clientY }
      if (!this.held) return
      this.moved += Math.hypot(x, y)
      ;(this.striking ? this.blade : this.way).move(x, y)
    }, { signal })
    addEventListener('blur', () => { this.pointer = null; this.slow = false; this.release() }, { signal })
    addEventListener('mouseup', e => { if (e.button === 0) this.release() }, { signal })
    // Mouse events rather than pointer events, which leave out a button pressed while another is down.
    on.addEventListener('mousedown', e => {
      // Or the middle button would start the browser scrolling.
      e.preventDefault()
      at(e)
      if (!this.enabled) return
      if (e.button === 0) { this.held = true; this.moved = 0; this.last = { x: e.clientX, y: e.clientY }; this.since = performance.now(); this.onLeft() }
      else if (e.button === 2) this.onRight()
    }, { signal })
    on.addEventListener('contextmenu', e => e.preventDefault(), { signal })
    on.addEventListener('auxclick', e => e.preventDefault(), { signal })
    on.addEventListener('wheel', e => { e.preventDefault(); this.onWheel(-Math.sign(e.deltaY)) }, { signal, passive: false })
  }

  /** Lets go of the player. */
  release() { this.held = false }

  /** The left button is held to say "this way", rather than having been clicked to say "to there". */
  get leading(): boolean { return this.held && (this.moved > MOVED || performance.now() - this.since > HOLD) }

  dispose() { this.stop.abort() }
}

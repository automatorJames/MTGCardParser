import { Compass } from './compass.ts'

/** How long the left button is down before it means "on you go" rather than "to there", in milliseconds. A flick of the mouse says as much at once. */
const HOLD = 180
/** Browsers now and then report a leap that no hand has made. */
const LEAP = 300
/** For how long after that button goes down a flick sets which way to go, and doesn't only turn it. */
const SETS = 350

/** The mouse, which the game gives its meaning to, and the keys. */
export class Input {
  private readonly stop = new AbortController()
  private readonly on: HTMLElement
  private held = false
  private since = 0
  private moved = false
  /** Which way the player is led while the left button is held, and which way a blow is pointed that is struck meanwhile. */
  readonly way = new Compass()
  readonly blade = new Compass()
  /** Whether it is the blow that the mouse is turning just now, and not the player. */
  striking = false
  /** Where the cursor is over the world, or null while it is elsewhere. */
  pointer: { x: number; y: number } | null = null
  /** Whether the player is to go slowly. */
  slow = false
  /** Whether the game is listening at all. */
  enabled = true
  onKey: (code: string) => void = () => {}
  /** The left button has gone down; and it has come up again without leading anywhere. */
  onPress: () => void = () => {}
  onClick: () => void = () => {}
  onRight: () => void = () => {}
  onWheel: (by: number) => void = () => {}

  constructor(on: HTMLElement) {
    this.on = on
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
    const at = (e: MouseEvent) => { ctrl(e); if (!this.locked) this.pointer = { x: e.offsetX, y: e.offsetY } }
    on.addEventListener('pointermove', at, { signal })
    on.addEventListener('pointerleave', () => { if (!this.locked) this.pointer = null }, { signal })
    // Heard wherever the cursor has got to, as it is only how it moves that counts.
    addEventListener('mousemove', e => {
      if (!this.held || Math.hypot(e.movementX, e.movementY) > LEAP) return
      if (performance.now() - this.since > SETS) this.way.settle()
      if ((this.striking ? this.blade : this.way).move(e.movementX, e.movementY)) this.lead()
    }, { signal })
    addEventListener('blur', () => { this.pointer = null; this.slow = false; this.release() }, { signal })
    addEventListener('mouseup', e => {
      if (e.button !== 0 || !this.held) return
      const click = !this.leading
      this.release()
      if (click && this.enabled) this.onClick()
    }, { signal })
    // Mouse events rather than pointer events, which leave out a button pressed while another is down.
    on.addEventListener('mousedown', e => {
      // Or the middle button would start the browser scrolling.
      e.preventDefault()
      at(e)
      if (!this.enabled) return
      if (e.button === 0) { this.held = true; this.moved = false; this.since = performance.now(); this.onPress() }
      else if (e.button === 2) this.onRight()
    }, { signal })
    on.addEventListener('contextmenu', e => e.preventDefault(), { signal })
    on.addEventListener('auxclick', e => e.preventDefault(), { signal })
    on.addEventListener('wheel', e => { e.preventDefault(); this.onWheel(-Math.sign(e.deltaY)) }, { signal, passive: false })
  }

  private get locked(): boolean { return document.pointerLockElement === this.on }

  /** The cursor is put away, so that it can't run into the edge of the screen; it is back where it was when the button is let go. A browser may refuse, and it does nearly as well without. */
  private lead() {
    if (this.moved) return
    this.moved = true
    try { void Promise.resolve(this.on.requestPointerLock?.() as unknown).catch(() => {}) } catch { /* As well without. */ }
  }

  /** Lets go of the player. */
  release() {
    this.held = this.moved = false
    if (this.locked) document.exitPointerLock()
  }

  /** The left button is held to say "this way", rather than having been clicked to say "to there". */
  get leading(): boolean { return this.held && (this.moved || performance.now() - this.since > HOLD) }

  dispose() { this.release(); this.stop.abort() }
}

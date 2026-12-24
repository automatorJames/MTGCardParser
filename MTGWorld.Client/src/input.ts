/** What the player is pushing, in screen terms: x to the right, y up, length up to 1. */
export class Input {
  private readonly down = new Set<string>()
  private readonly stop = new AbortController()
  private held = false
  private since = 0
  private padWas = [false, false, false]
  pointer = { x: 0, y: 0 }
  onKey: (code: string) => void = () => {}
  onClick: (x: number, y: number) => void = () => {}
  /** The right button: a blow aimed at a point of the screen. */
  onStrike: (x: number, y: number) => void = () => {}
  onWheel: (by: number) => void = () => {}

  constructor(on: HTMLElement) {
    const signal = this.stop.signal
    addEventListener('keydown', e => {
      if (e.ctrlKey || e.metaKey || e.altKey) return
      if (/^(Arrow|Space|Tab)/.test(e.code)) e.preventDefault()
      if (!e.repeat) { this.down.add(e.code); this.onKey(e.code) }
    }, { signal })
    addEventListener('keyup', e => this.down.delete(e.code), { signal })
    addEventListener('blur', () => { this.down.clear(); this.held = false }, { signal })
    on.addEventListener('pointerdown', e => {
      if (e.button === 2) this.onStrike(e.offsetX, e.offsetY)
      if (e.button !== 0) return
      this.pointer = { x: e.offsetX, y: e.offsetY }
      this.held = true
      this.since = performance.now()
      on.setPointerCapture(e.pointerId)
    }, { signal })
    on.addEventListener('pointermove', e => { this.pointer = { x: e.offsetX, y: e.offsetY } }, { signal })
    on.addEventListener('pointerup', e => {
      if (this.held && performance.now() - this.since < 220) this.onClick(e.offsetX, e.offsetY)
      this.held = false
    }, { signal })
    on.addEventListener('pointercancel', () => { this.held = false }, { signal })
    on.addEventListener('wheel', e => { e.preventDefault(); this.onWheel(-Math.sign(e.deltaY)) }, { signal, passive: false })
    on.addEventListener('contextmenu', e => e.preventDefault(), { signal })
  }

  /** The mouse button has been down long enough to mean "walk this way" rather than "go there". */
  get dragging() { return this.held && performance.now() - this.since >= 220 }

  axis(): { x: number; y: number } {
    const on = (...codes: string[]) => (codes.some(c => this.down.has(c)) ? 1 : 0)
    let x = on('KeyD', 'ArrowRight') - on('KeyA', 'ArrowLeft')
    let y = on('KeyW', 'ArrowUp') - on('KeyS', 'ArrowDown')
    const pad = navigator.getGamepads?.().find(p => p?.connected)
    if (pad) {
      const px = pad.axes[0] ?? 0, py = -(pad.axes[1] ?? 0)
      if (Math.hypot(px, py) > 0.2) { x = px; y = py }
      // A jumps, X strikes, Y enters.
      ;[[0, 'Space'], [2, 'KeyF'], [3, 'KeyE']].forEach(([button, code], i) => {
        const press = !!pad.buttons[button as number]?.pressed
        if (press && !this.padWas[i]) this.onKey(code as string)
        this.padWas[i] = press
      })
    }
    const l = Math.hypot(x, y)
    return l > 1 ? { x: x / l, y: y / l } : { x, y }
  }

  dispose() { this.stop.abort() }
}

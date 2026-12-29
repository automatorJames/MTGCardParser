import type { DuelEvents, DuelTransport } from './transport'
import type { LogLine, PromptView, SeatView } from './types'

/** A moment of a saved game, as the server replays it for one seat (GET /api/replays/{file}). */
export interface ReplayFrame {
  view: SeatView
  /** Log lines up to this moment. */
  lines: LogLine[]
  /** The decision being made, and a few words on what was answered. */
  prompt: PromptView | null
  description: string
}

/** Feeds the duel screen a saved game, frame by frame: nothing can be answered. */
export class ReplayTransport implements DuelTransport {
  readonly interactive = false
  private events: DuelEvents | null = null
  private frames: ReplayFrame[]
  private at = -1

  constructor(frames: ReplayFrame[]) {
    this.frames = frames
  }

  async connect(events: DuelEvents) {
    this.events = events
    events.stops({ myTurn: [], theirTurn: [], autoPassOwnSpells: true, skipWhenNothingToDo: true })
    if (this.at >= 0) this.emit()
    return () => { this.events = null }
  }

  seek(index: number) {
    this.at = Math.max(0, Math.min(this.frames.length - 1, index))
    this.emit()
  }

  private emit() {
    const frame = this.frames[this.at]
    if (!frame || !this.events) return
    this.events.view(frame.view)
    this.events.log(frame.lines)
    this.events.prompt(null)
  }

  answer() { return Promise.resolve() }
  setStops() { return Promise.resolve() }
  setPassMode() { return Promise.resolve() }
  requestStop() { return Promise.resolve() }
  concede() { return Promise.resolve() }
  setRevealAll() { return Promise.resolve() }
  undo() { return Promise.resolve(false) }
  redo() { return Promise.resolve(false) }
  reorder() { return Promise.resolve(false) }
  submitDeck() { return Promise.resolve(null) }
  leave() { return Promise.resolve() }
  reportBug(): Promise<never> { return Promise.reject(new Error('A replay has no live game to report on.')) }
}

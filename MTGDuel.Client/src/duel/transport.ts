import * as signalR from '@microsoft/signalr'
import type { AssistantState, BugReportInput, BugReportSaved, DeckEntry, LogLine, MatchStatus, ObjectView, PassMode, PromptAnswer, PromptView, SeatView, StopSettings } from './types'

/** What the duel screen hears from a game. */
export interface DuelEvents {
  view(view: SeatView): void
  prompt(prompt: PromptView | null): void
  log(lines: LogLine[]): void
  status(status: MatchStatus): void
  stops(stops: StopSettings): void
  /** Debug: the assistant's chat, whenever it changes. */
  assistant?(state: AssistantState): void
}

/**
 * How the duel screen talks to a game: the live server over SignalR, or a recorded game being replayed. The screen
 * only knows this interface, so the larger game can mount it with whatever transport it has.
 */
export interface DuelTransport {
  /** Starts delivering events; returns a function that stops. */
  connect(events: DuelEvents): Promise<() => void>
  readonly interactive: boolean
  answer(answer: PromptAnswer): Promise<void>
  setStops(stops: StopSettings): Promise<void>
  /** Passing ahead from the turn on the screen: one already over is not carried into the next. */
  setPassMode(mode: PassMode, turn: number): Promise<void>
  /** Fast mode: the next priority is this seat's, whatever its stops say. */
  requestStop(): Promise<void>
  concede(): Promise<void>
  setRevealAll(on: boolean): Promise<void>
  /** Debug: back to before this seat's last action; false when there's nothing to take back. */
  undo(): Promise<boolean>
  /** Debug: puts back what the last undo took back, while this seat hasn't answered anything since; false when there's nothing. */
  redo(): Promise<boolean>
  /** Back to where this seat's triggers were put on the stack in the default order, to order them; false when too late. */
  reorder(): Promise<boolean>
  /** In a larger game's duel: has a bot sit in for the player, or get up again. */
  autoplay?(on: boolean): Promise<boolean>
  /** How long (ms) each move is shown while a bot sits in: at 0 the bots play as fast as they think. */
  setAutoplayPause?(pause: number): Promise<boolean>
  /** For whoever works on a larger game: ends the game being played as won or lost. */
  endAs?(won: boolean): Promise<boolean>
  submitDeck(main: DeckEntry[], side: DeckEntry[]): Promise<string | null>
  leave(): Promise<void>
  /** Leaves with the match kept to go on with later; false when it's over. Missing where there's none to keep. */
  saveAndLeave?(): Promise<boolean>
  /** The game over: the seat's library from the top, for looking at what would have been drawn. Missing in a replay. */
  nextCards?(): Promise<ObjectView[]>
  /** Saves a bug report bound to the game's state as it is now (debug matches). */
  reportBug(input: BugReportInput): Promise<BugReportSaved>
  /** Debug: asks the assistant, with what the screen attached; false while it's still answering. Missing where there's no live server. */
  assistantSend?(text: string, context: string[]): Promise<boolean>
  assistantStop?(): Promise<void>
  assistantReset?(): Promise<void>
  assistantPlaytest?(mode: 'play' | 'pause' | 'stop'): Promise<void>
  assistantModel?(model: string): Promise<void>
  assistantCheckIns?(on: boolean): Promise<void>
}

/** The live server: one hub connection, joined to one seat of one match. */
export class SignalRTransport implements DuelTransport {
  readonly interactive: boolean = true
  private connection: signalR.HubConnection
  private matchId: string
  private seat: number

  constructor(connection: signalR.HubConnection, matchId: string, seat: number) {
    this.connection = connection
    this.matchId = matchId
    this.seat = seat
  }

  async connect(events: DuelEvents) {
    const names = ['view', 'prompt', 'log', 'status', 'stops', 'assistant'] as const
    for (const name of names) if (events[name]) this.connection.on(name, events[name] as (...args: unknown[]) => void)
    const rejoin = () => this.connection.invoke('JoinSeat', this.matchId, this.seat), again = reconnections(this.connection)
    again.add(rejoin)
    await rejoin()
    return () => {
      again.delete(rejoin)
      for (const name of names) this.connection.off(name)
      void this.connection.invoke('LeaveSeat', this.matchId, this.seat).catch(() => {})
    }
  }

  answer(answer: PromptAnswer) { return this.connection.invoke('Answer', this.matchId, this.seat, answer) }
  setStops(stops: StopSettings) { return this.connection.invoke('SetStops', this.matchId, this.seat, stops) }
  setPassMode(mode: PassMode, turn: number) { return this.connection.invoke('SetPassMode', this.matchId, this.seat, mode, turn) }
  requestStop() { return this.connection.invoke('RequestStop', this.matchId, this.seat) }
  concede() { return this.connection.invoke('Concede', this.matchId, this.seat) }
  setRevealAll(on: boolean) { return this.connection.invoke('SetRevealAll', this.matchId, this.seat, on) }
  undo() { return this.connection.invoke<boolean>('Undo', this.matchId, this.seat) }
  redo() { return this.connection.invoke<boolean>('Redo', this.matchId, this.seat) }
  reorder() { return this.connection.invoke<boolean>('Reorder', this.matchId, this.seat) }
  autoplay(on: boolean) { return this.connection.invoke<boolean>('Autoplay', this.matchId, this.seat, on) }
  setAutoplayPause(pause: number) { return this.connection.invoke<boolean>('SetAutoplayPause', this.matchId, this.seat, pause) }
  endAs(won: boolean) { return this.connection.invoke<boolean>('EndAs', this.matchId, this.seat, won) }
  submitDeck(main: DeckEntry[], side: DeckEntry[]) { return this.connection.invoke<string | null>('SubmitDeck', this.matchId, this.seat, main, side) }
  leave() { return this.connection.invoke('LeaveMatch', this.matchId) }
  nextCards() { return this.connection.invoke<ObjectView[]>('NextCards', this.matchId, this.seat) }
  saveAndLeave() { return this.connection.invoke<boolean>('SaveAndLeave', this.matchId) }
  reportBug(input: BugReportInput) { return this.connection.invoke<BugReportSaved>('ReportBug', this.matchId, this.seat, input) }
  assistantSend(text: string, context: string[]) { return this.connection.invoke<boolean>('AssistantSend', this.matchId, this.seat, text, context) }
  assistantStop() { return this.connection.invoke('AssistantStop', this.matchId, this.seat) }
  assistantReset() { return this.connection.invoke('AssistantReset', this.matchId, this.seat) }
  assistantPlaytest(mode: 'play' | 'pause' | 'stop') { return this.connection.invoke('AssistantPlaytest', this.matchId, this.seat, mode) }
  assistantModel(model: string) { return this.connection.invoke('AssistantModel', this.matchId, this.seat, model) }
  assistantCheckIns(on: boolean) { return this.connection.invoke('AssistantCheckIns', this.matchId, this.seat, on) }
}

/**
 * Watching a seat of a live match without playing it (the playtest dashboard's Watch): its view, prompts and log arrive
 * as for the player, but nothing is sent back - no answers, stops, undo or leaving (leaving would end the match).
 */
export class WatchTransport extends SignalRTransport {
  override readonly interactive = false
  override answer() { return Promise.resolve() }
  override setStops() { return Promise.resolve() }
  override setPassMode() { return Promise.resolve() }
  override requestStop() { return Promise.resolve() }
  override concede() { return Promise.resolve() }
  override setRevealAll() { return Promise.resolve() }
  override undo() { return Promise.resolve(false) }
  override redo() { return Promise.resolve(false) }
  override reorder() { return Promise.resolve(false) }
  override autoplay() { return Promise.resolve(false) }
  override setAutoplayPause() { return Promise.resolve(false) }
  override endAs() { return Promise.resolve(false) }
  override submitDeck() { return Promise.resolve(null) }
  override leave() { return Promise.resolve() }
  override reportBug(): Promise<never> { return Promise.reject(new Error('Watching only.')) }
}

const waiting = new WeakMap<signalR.HubConnection, Set<() => unknown>>()
/** What is to be done when a connection has come back, for as long as it is in here: the connection itself never lets go of anyone it is to tell, and would sit down again at every table there has been. */
function reconnections(connection: signalR.HubConnection): Set<() => unknown> {
  let all = waiting.get(connection)
  if (!all) {
    const those = all = new Set()
    waiting.set(connection, those)
    connection.onreconnected(() => { for (const f of those) f() })
  }
  return all
}

let shared: Promise<signalR.HubConnection> | null = null

/** The page's one connection to the duel hub, started on first use and reconnecting on its own. */
export function hubConnection(): Promise<signalR.HubConnection> {
  // One that couldn't be made is tried again by whoever asks next.
  shared ??= (async () => {
    const connection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/duel')
      // For as long as it takes: left to itself it gives up within a minute, and a server that is built anew is away for longer.
      .withAutomaticReconnect({ nextRetryDelayInMilliseconds: ({ previousRetryCount: n }) => Math.min(5000, n * 1000) })
      .configureLogging(signalR.LogLevel.Warning)
      .build()
    await connection.start()
    return connection
  })().catch((e) => { shared = null; throw e })
  return shared
}

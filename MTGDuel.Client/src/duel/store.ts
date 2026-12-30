import { createContext, useContext } from 'react'
import { AUTO_PAUSES, notch, USUAL_SPEED } from './autospeed.ts'
import { createStore, useStore, type StoreApi } from 'zustand'
import { sortingOf } from './sorting.ts'
import { suggestedDivision, unassigned, type Division } from './damage.ts'
import type { DuelTransport } from './transport'
import type {
  ActionOption, AssistantState, BlockOption, LogLine, MatchStatus, ObjectView, PassMode, PlayerView, PromptView, SeatView, StopSettings, Step, TargetView,
} from './types'

/** What the screen is doing apart from the game: what's selected for the prompt, what's hovered, what's open. */
export interface UiState {
  /** Targets picked so far (targets and bottom prompts). */
  selected: TargetView[]
  /** Creatures declared as attackers so far. */
  attackers: number[]
  /** What each attacker attacks, where it isn't the player (a planeswalker, a battle); and the attacker waiting for one. */
  attackAt: Record<number, TargetView>
  attacker: number | null
  /** Blocks declared so far, and the blocker picked waiting for its attacker. */
  blocks: BlockOption[]
  blocker: number | null
  /** Why the block just tried can't be. */
  refused: string | null
  /** The number picked for a "number" prompt (null: the one it began with). */
  number: number | null
  /** A card's actions to choose from, when it has more than one. */
  menu: { object: number; x: number; y: number } | null
  /** The card under the pointer (an object), or a card by name (from the log, a decklist); face: which half of it to show. */
  hover: { object?: number; cardName?: string; face?: string } | null
  /** The card an option under the pointer is about: it stays lit while every other card steps back. */
  focus: number | null
  /** A zone opened for browsing. */
  zone: { player: number; zone: 'Graveyard' | 'Exile' | 'Library' | 'Hand' } | null
  /** The card shown large in place while both mouse buttons are held on it (MTGO's left+right click). */
  big: { object?: number; cardName?: string; x: number; y: number } | null
  showLog: boolean
  /** The yes/no question's "Remember this choice" box. */
  remember: boolean
  /** A creature's damage as divided so far among those it fights (null but for a "divide" prompt). */
  division: Division | null
}

export interface DuelState {
  view: SeatView | null
  prompt: PromptView | null
  log: LogLine[]
  status: MatchStatus | null
  stops: StopSettings | null
  passMode: PassMode
  /** The turn the pass mode was set on: it lasts until the turn changes, as on the server. */
  passTurn: number
  /** Fast mode: Ctrl was pressed while the game went on; the next priority is the player's. */
  stopRequested: boolean
  /** Permanents that just entered, flashing for a moment (the game goes on meanwhile). */
  entered: number[]
  ui: UiState
  error: string | null
  /** The playmats' brightness, percent (100: as drawn); kept in this browser. */
  matBrightness: number
  /** Screen preferences kept in this browser. */
  prefs: Prefs
  /** What Ctrl+Y puts back, latest last: a land Ctrl+Z untapped, or (debug) a rewind. Emptied by any other answer. */
  redo: Redo[]
  /** Views as they came, each with the last log line it followed: hovering a log line shows the game as it was then. */
  views: { last: number; view: SeatView }[]
  /** The view shown instead of the live one while a log line is hovered, and that line. */
  snap: { view: SeatView; line: LogLine } | null
  /** The log line under the pointer, whether or not the game has moved on since: its step is marked, its targets pointed at. */
  logLine: LogLine | null
  /** The stack item under the pointer: its targets are pointed at. */
  stackHover: number | null
  /** Debug: the assistant's chat (null until first used), whether its pane is pulled out, and what's attached to the next question. */
  assistant: AssistantState | null
  assistantOpen: boolean
  /** The width the player's battlefield draws its cards at (the card size setting, as far as it fits): dialogs of cards match it. */
  fieldCardWidth: number
  asking: string[]
  /** Yes/no questions the player answered with "Remember this choice": asked again in this match, answered for them. */
  remembered: Remembered[]
}

/** A remembered answer to a yes/no question ("You may: At the beginning of your upkeep, you may mill a card."). */
export interface Remembered { text: string; yes: boolean }

/** The view to draw: a hovered log line's moment, else the game as it is. */
export const shown = (s: DuelState) => s.snap?.view ?? s.view

const KEPT_VIEWS = 400
/** A little longer than the flash itself (duel.css, card-entered). */
const ENTERED_MS = 800

const freshUi = (ui?: UiState): UiState => ({
  selected: [], attackers: [], attackAt: {}, attacker: null, blocks: [], blocker: null, refused: null, number: null, menu: null, focus: null,
  hover: ui?.hover ?? null, zone: ui?.zone ?? null, showLog: ui?.showLog ?? true, big: ui?.big ?? null, remember: false, division: null,
})

/**
 * One duel screen's state and what the player can do in it. Created per screen (so a page can hold more than one)
 * and reached through {@link DuelContext}.
 */
export function createDuelStore(transport: DuelTransport) {
  const store = createStore<DuelState>(() => ({
    view: null, prompt: null, log: [], status: null, stops: null, passMode: 'None', passTurn: 0, stopRequested: false, entered: [], ui: freshUi(), error: null,
    matBrightness: Number(localStorage.getItem(MAT_BRIGHTNESS)) || 100,
    prefs: loadPrefs(), redo: [],
    views: [], snap: null, logLine: null, stackHover: null,
    fieldCardWidth: 0, assistant: null, assistantOpen: localStorage.getItem(ASSISTANT_OPEN) === '1', asking: [], remembered: [],
  }))
  const set = store.setState
  const get = store.getState
  const ui = (patch: Partial<UiState>) => set((s) => ({ ui: { ...s.ui, ...patch } }))

  const act = async (work: () => Promise<unknown>) => {
    try {
      await work()
    } catch (e) {
      set({ error: e instanceof Error ? e.message : String(e) })
    }
  }

  // A spell to cast once the land played for it is on the battlefield (a "Play Plains, then cast …" option): at the next
  // priority, its cast is chosen (or its menu opened, when it has several).
  let castAfterLand: number | null = null
  // Lands tapped by hand, in order: what Ctrl+Z untaps is put back by Ctrl+Y the same way (the color it was tapped for).
  let tappedByHand: { object: number; text: string }[] = []
  // Ctrl held at the click (or key) that answers: the player keeps priority over what they cast or activate.
  let ctrlHeld = false
  if (typeof window !== 'undefined') {
    const note = (e: MouseEvent | KeyboardEvent) => { ctrlHeld = e.ctrlKey || e.metaKey }
    for (const type of ['pointerdown', 'pointerup', 'click', 'keydown', 'keyup'] as const) window.addEventListener(type, note, true)
    window.addEventListener('blur', () => { ctrlHeld = false })
  }
  const answer = (patch: Omit<Parameters<DuelTransport['answer']>[0], 'seq'>, keepRedo = false) => {
    const prompt = get().prompt
    if (!prompt || !transport.interactive) return
    set({ prompt: null, ui: freshUi(get().ui), ...(keepRedo ? {} : { redo: [] }) })
    void act(() => transport.answer({ seq: prompt.seq, ...patch, ...(ctrlHeld ? { hold: true } : {}) }))
  }

  const actions = {
    transport,
    connect: () => transport.connect({
      view: (view) => {
        const entered = view.entered ?? []
        if (entered.length > 0) window.setTimeout(() => set((s) => ({ entered: s.entered.filter((x) => !entered.includes(x)) })), ENTERED_MS)
        set((s) => ({
          view,
          ...(entered.length > 0 ? { entered: [...s.entered, ...entered] } : {}),
          // The remembered answers are the match's, kept in this browser.
          ...(s.view?.matchId !== view.matchId && transport.interactive ? { remembered: loadRemembered(view.matchId) } : {}),
          passMode: s.passMode !== 'None' && view.turn !== s.passTurn && (s.passMode !== 'UntilMyTurn' || view.activePlayer === view.viewer) ? 'None' : s.passMode,
          views: [...s.views.slice(-(KEPT_VIEWS - 1)), { last: s.log.length ? s.log[s.log.length - 1].index : -1, view }],
        }))
      },
      prompt: (prompt) => {
        set({ prompt, ...(prompt?.kind === 'action' ? { stopRequested: false } : {}), ui: { ...freshUi(get().ui), division: prompt?.kind === 'divide' ? suggestedDivision(prompt.shares ?? []) : null, blocks: prompt?.declared ?? [] } })
        if (castAfterLand != null && prompt?.kind === 'action') {
          const card = castAfterLand
          castAfterLand = null
          const casts = (prompt.actions ?? []).filter((x) => x.object === card && x.kind === 'cast' && !x.viaLand && !x.disabled)
          if (casts.length === 1) { actions.choose(casts[0]); return }
          if (casts.length > 1) { ui({ menu: { object: card, x: window.innerWidth / 2, y: window.innerHeight * 0.6 } }); return }
        }
        // A question the player said to remember is answered as they answered it.
        const known = prompt?.kind === 'yesno' ? get().remembered.find((x) => x.text === prompt.text) : undefined
        if (known) answer({ yes: known.yes })
      },
      // The whole log sent again (from where the old one starts, or before) is a new game, the same one taken back
      // (Ctrl+Z), or a reconnect: the views kept for the old log's lines may no longer match it.
      log: (lines) => set((s) => (lines.length > 0 && s.log.length > 0 && lines[0].index <= s.log[0].index
        ? { log: mergeLog(s.log, lines), views: [], snap: null }
        : { log: mergeLog(s.log, lines) })),
      status: (status) => set({ status }),
      assistant: (assistant) => set({ assistant }),
      // The player's stops are kept in this browser: a new match starts with the ones they set last.
      stops: (stops) => {
        const saved = transport.interactive ? loadStops() : null
        if (saved && JSON.stringify(saved) !== JSON.stringify(stops)) {
          set({ stops: saved })
          void act(() => transport.setStops(saved))
        } else set({ stops })
      },
    }),

    /** Debug: pulls the assistant's pane out or puts it away (remembered in this browser). */
    openAssistant: (open: boolean) => {
      localStorage.setItem(ASSISTANT_OPEN, open ? '1' : '0')
      set({ assistantOpen: open })
    },
    /** Debug: attaches something on the screen (a log line) to the next question for the assistant, opening its pane. */
    askAbout: (text: string) => set((s) => ({ assistantOpen: true, asking: s.asking.includes(text) ? s.asking : [...s.asking, text] })),
    unask: (text: string) => set((s) => ({ asking: s.asking.filter((x) => x !== text) })),
    /** Debug: sends a question to the assistant with what's attached; false when it's still answering (nothing is sent). */
    assistantSend: async (text: string) => {
      if (!transport.assistantSend) return false
      try {
        const sent = await transport.assistantSend(text, get().asking)
        if (sent) set({ asking: [] })
        return sent
      } catch (e) {
        set({ error: e instanceof Error ? e.message : String(e) })
        return false
      }
    },
    assistantStop: () => void act(() => transport.assistantStop?.() ?? Promise.resolve()),
    assistantReset: () => void act(() => transport.assistantReset?.() ?? Promise.resolve()),
    assistantPlaytest: (mode: 'play' | 'pause' | 'stop') => void act(() => transport.assistantPlaytest?.(mode) ?? Promise.resolve()),
    assistantModel: (model: string) => void act(() => transport.assistantModel?.(model) ?? Promise.resolve()),
    assistantCheckIns: (on: boolean) => void act(() => transport.assistantCheckIns?.(on) ?? Promise.resolve()),
    hover: (hover: UiState['hover']) => ui({ hover }),
    hoverStack: (id: number | null) => set({ stackHover: id }),
    showBig: (big: UiState['big']) => ui({ big }),
    /** Hovering a log line: the first view sent after it (the game just after it happened); null shows the game as it is. */
    snapTo: (line: LogLine | null) => {
      const { views, view } = get()
      const at = line ? views.find((x) => x.last >= line.index) : undefined
      set({ snap: line && at && at.view !== view ? { view: at.view, line } : null, logLine: line })
    },
    /**
     * Shift held: the last spell or ability put on the stack (a trigger only where it targeted), shown as it was then,
     * with arrows to its targets, as hovering its log line does; let go, the game as it is.
     */
    showLastPlay: (on: boolean) => {
      if (!on) { if (get().logLine) actions.snapTo(null); return }
      const log = get().log
      for (let i = log.length - 1; i >= 0; i--) {
        const line = log[i]
        if (line.kind === 'cast' || line.kind === 'activate' || (line.kind === 'trigger' && line.targets?.length)) { actions.snapTo(line); return }
      }
    },
    setMatBrightness: (percent: number) => {
      set({ matBrightness: percent })
      localStorage.setItem(MAT_BRIGHTNESS, String(percent))
    },
    openZone: (zone: UiState['zone']) => ui({ zone }),
    toggleLog: () => ui({ showLog: !get().ui.showLog }),
    /** Puts a card's menu away; whether one was open. */
    closeMenu: () => {
      const open = !!get().ui.menu
      ui({ menu: null, focus: null })
      return open
    },
    /** Closes a card's menu or an open zone; whether there was one. */
    closeOverlays: () => {
      const { menu, zone } = get().ui
      if (menu || zone) ui({ menu: null, zone: null })
      return !!(menu || zone)
    },
    clearError: () => set({ error: null }),

    /** Priority: one of the listed actions. */
    choose: (option: ActionOption, keepRedo = false) => {
      if (option.disabled || option.index < 0) return
      ui({ focus: null })
      if (option.kind === 'mana' && option.object != null) tappedByHand = [...tappedByHand, { object: option.object, text: option.text }]
      castAfterLand = option.viaLand && option.object != null ? option.object : null
      answer({ index: option.index }, keepRedo)
    },
    /** Pointing at an option: its card stays lit, the rest step back; a half of a two-halved card is previewed. */
    focusOption: (option: ActionOption | null) => {
      if (!option || option.object == null) { ui({ focus: null }); return }
      ui({ focus: option.object, hover: { object: option.object, face: option.face ?? undefined } })
    },
    /**
     * Ctrl+Z: untap the land tapped by hand most recently, its mana leaving the pool; with none, in a debug match, take
     * the game back to before the player's last action (whatever the bot did since is undone too). In a larger game's duel
     * that is one step, which the prompt says there is, and there is no putting it back.
     */
    undoTap: () => {
      const untaps = get().prompt?.actions?.filter((x) => x.kind === 'untap') ?? []
      const untap = untaps[untaps.length - 1]
      if (untap) {
        const at = tappedByHand.map((x) => x.object).lastIndexOf(untap.object ?? -1)
        const tap = at >= 0 ? tappedByHand[at] : null
        if (at >= 0) tappedByHand = tappedByHand.filter((_, i) => i !== at)
        const redo = get().redo
        actions.choose(untap, true)
        if (tap) set({ redo: [...redo, { kind: 'tap', ...tap }] })
      } else if (get().status?.debug) {
        const redo = get().redo
        void act(async () => { if (await transport.undo()) set({ redo: [...redo, { kind: 'rewind' }] }) })
      } else if (get().prompt?.undo) void act(() => transport.undo())
    },
    /** In a larger game's duel: a bot sits in for the player, and goes as fast as was set last, or gets up again. */
    autoplay: (on: boolean) => void act(async () => {
      if (on) await transport.setAutoplayPause?.(AUTO_PAUSES[notch(get().prefs.autoSpeed)])
      await transport.autoplay?.(on)
    }),
    /** How fast it goes while the bot sits in, from now on and in the duels to come. */
    setAutoSpeed: (at: number) => {
      actions.setPrefs({ autoSpeed: notch(at) })
      void act(() => transport.setAutoplayPause?.(AUTO_PAUSES[notch(at)]) ?? Promise.resolve())
    },
    /** Ctrl+Y: puts back what Ctrl+Z took back (a land tapped again for the same mana, or a rewound action), latest first. */
    redoTap: () => {
      const redo = get().redo
      const last = redo[redo.length - 1]
      if (!last) return
      const rest = redo.slice(0, -1)
      if (last.kind === 'tap') {
        const options = get().prompt?.actions?.filter((x) => x.kind === 'mana' && x.object === last.object) ?? []
        const option = options.find((x) => x.text === last.text) ?? options[0]
        if (!option) return
        actions.choose(option, true)
        set({ redo: rest })
      } else {
        void act(async () => { if (await transport.redo()) set({ redo: rest }) })
      }
    },
    pass: () => {
      const pass = get().prompt?.actions?.find((x) => x.kind === 'pass')
      if (pass) answer({ index: pass.index })
    },
    /**
     * F4 / F6: pass now and keep passing until the next turn, whoever's turn it is (F4 still stops for the opponent's spells;
     * F6 and the numpad's + for nothing, and attack with nothing); or, the numpad's -, until the player's own next turn. Attackers or blockers being declared are declared as they stand.
     */
    passUntil: (mode: PassMode) => {
      if (!transport.interactive) return
      const turn = get().view?.turn ?? 0
      set({ passMode: mode, passTurn: turn, stopRequested: false })
      void act(() => transport.setPassMode(mode, turn))
      const kind = get().prompt?.kind
      if ((mode === 'PassTurn' || mode === 'UntilMyTurn') && (kind === 'attackers' || kind === 'blockers')) actions.submit()
      else actions.pass()
    },
    /** Ctrl, in fast mode, while the game goes on without the player: they get the next priority, and passing ahead ends. */
    requestStop: () => {
      const { prompt, stops, status } = get()
      if (prompt || !stops?.fastMode || status?.phase !== 'playing' || !transport.interactive) return
      set({ stopRequested: true, passMode: 'None' })
      void act(() => transport.requestStop())
    },

    /** A click on an object, read by what the prompt is asking. */
    clickObject: (object: ObjectView, at?: { x: number; y: number }) => {
      const { prompt, ui: current } = get()
      if (!prompt) return
      switch (prompt.kind) {
        case 'action': {
          const options = (prompt.actions ?? []).filter((x) => x.object === object.id)
          const open = options.filter((x) => !x.disabled)
          // A two-halved card always shows both halves (one that can't be cast, dimmed); otherwise one option is taken at once.
          if (open.length === 1 && options.length === 1) actions.choose(open[0])
          else if (options.length > 1) ui({ menu: { object: object.id, x: at?.x ?? 200, y: at?.y ?? 200 } })
          break
        }
        case 'targets':
        case 'bottom':
          actions.toggleTarget({ object: object.id })
          break
        case 'attackers': {
          // With a planeswalker or battle to attack, the creature just declared waits for what it attacks (the player
          // unless one is clicked); clicked again, it's taken back.
          const several = (prompt.defenders?.length ?? 0) > 1
          if (prompt.attackers?.includes(object.id)) {
            if (current.attackers.includes(object.id)) {
              const { [object.id]: _, ...rest } = current.attackAt
              ui({ attackers: current.attackers.filter((x) => x !== object.id), attackAt: rest, attacker: null })
            } else ui({ attackers: [...current.attackers, object.id], attacker: several ? object.id : null })
          } else if (current.attacker !== null && prompt.defenders?.some((x) => x.object === object.id))
            ui({ attackAt: { ...current.attackAt, [current.attacker]: { object: object.id } }, attacker: null })
          break
        }
        case 'blockers': {
          const legal = prompt.blocks ?? []
          if (current.refused) ui({ refused: null })
          if (legal.some((x) => x.blocker === object.id)) {
            // A blocker already assigned is taken back; otherwise it waits for an attacker.
            const assigned = current.blocks.filter((x) => x.blocker === object.id)
            if (assigned.length > 0) ui({ blocks: current.blocks.filter((x) => x.blocker !== object.id), blocker: null })
            else ui({ blocker: current.blocker === object.id ? null : object.id })
          } else if (current.blocker !== null && legal.some((x) => x.blocker === current.blocker && x.attacker === object.id)) {
            ui({ blocks: [...current.blocks, { blocker: current.blocker, attacker: object.id }], blocker: null })
          } else {
            const why = prompt.refusals?.find((x) => (x.blocker === object.id && (x.attacker == null || current.blocker === null)) || (x.blocker === current.blocker && x.attacker === object.id))?.why
            if (why) ui({ refused: why })
          }
          break
        }
      }
    },

    /** "Change stack resolution order": back to where the triggers were ordered by default, to order them by hand. */
    reorder: () => void act(() => transport.reorder()),

    clickPlayer: (player: PlayerView) => {
      const { prompt, ui: current } = get()
      if (prompt?.kind === 'targets') actions.toggleTarget({ player: player.id })
      // The attacker waiting for what it attacks: the player, after all.
      if (prompt?.kind === 'attackers' && current.attacker !== null) {
        const { [current.attacker]: _, ...rest } = current.attackAt
        ui({ attackAt: rest, attacker: null })
      }
    },

    toggleTarget: (target: TargetView) => {
      const { prompt, ui: current } = get()
      if (!prompt?.candidates?.some((x) => sameTarget(x, target))) return
      const selected = current.selected.some((x) => sameTarget(x, target))
        ? current.selected.filter((x) => !sameTarget(x, target))
        : [...current.selected, target]
      // Submit as soon as the selection reaches the maximum (including "up to" prompts), except for sorting prompts
      // (scry/surveil) where putting all cards away is still confirmed with Done.
      const auto = prompt.kind === 'targets' ? !sortingOf(prompt.text) : prompt.max === 1 && prompt.min === 1
      if (auto && prompt.max > 0 && selected.length === prompt.max) answer({ targets: selected })
      else if (selected.length <= prompt.max) ui({ selected })
    },

    /** Done: the prompt's selection as it stands. */
    submit: () => {
      const { prompt, ui: current } = get()
      if (!prompt) return
      switch (prompt.kind) {
        case 'targets':
        case 'bottom':
          if (current.selected.length >= prompt.min && current.selected.length <= prompt.max) answer({ targets: current.selected })
          break
        case 'attackers': {
          const defenders = prompt.defenders ?? []
          const attackAt = current.attackers.map((id) => (current.attackAt[id] ? defenders.findIndex((d) => sameTarget(d, current.attackAt[id])) : -1))
          answer(attackAt.some((x) => x >= 0) ? { objects: current.attackers, attackAt } : { objects: current.attackers })
          break
        }
        case 'blockers':
          answer({ blocks: current.blocks })
          break
        case 'action':
          actions.pass()
          break
        // The highlighted answer: keep the hand, yes; a lone choice, the one there is.
        case 'mulligan':
          answer({ yes: true })
          break
        case 'number':
          answer({ number: current.number ?? prompt.suggested ?? prompt.min })
          break
        case 'yesno':
          actions.yes(true, current.remember)
          break
        case 'choose':
          if ((prompt.choices ?? []).length === 1) answer({ index: 0 })
          break
        case 'divide':
          if (current.division && unassigned(current.division, prompt.max) === 0) answer({ amounts: current.division.amounts })
          break
        case 'unknown':
          answer({ index: 0 })
          break
      }
    },
    /** Declares the attackers or blockers as they stand, if that's what is asked; whether it was. */
    declare: () => {
      const kind = get().prompt?.kind
      if (kind !== 'attackers' && kind !== 'blockers') return false
      actions.submit()
      return true
    },
    /** "Attack with all": every creature that can attack, declared at once unless the player has asked to look first (the A key always declares). */
    attackWithAll: (declare = get().prefs.attackAllAtOnce) => {
      const prompt = get().prompt
      if (prompt?.kind !== 'attackers') return
      ui({ attackers: [...(prompt.attackers ?? [])], attacker: null })
      if (declare) actions.submit()
    },
    /** A mulligan, where the opening hand is being asked about; false when it isn't. */
    mulligan: () => {
      if (get().prompt?.kind !== 'mulligan') return false
      actions.yes(false)
      return true
    },
    /**
     * The A key: attack with every creature that can, declared at once; from the player's first main phase (or the
     * beginning of combat) too, going straight to that attack. Nothing there when none of their creatures could attack.
     * Whether there was an attack to make.
     */
    attackNow: () => {
      const { prompt, view } = get()
      if (prompt?.kind === 'attackers') { actions.attackWithAll(true); return true }
      if (prompt?.kind !== 'action' || !view || !canAttackFrom(view)) return false
      void act(() => transport.setPassMode('AttackWithAll', view.turn))
      actions.pass()
      return true
    },
    fieldCardWidth: (width: number) => { if (get().fieldCardWidth !== width) set({ fieldCardWidth: width }) },
    setPrefs: (patch: Partial<Prefs>) => {
      const prefs = { ...get().prefs, ...patch }
      set({ prefs })
      localStorage.setItem(PREFS, JSON.stringify(prefs))
    },
    /** Back out of the spell or ability whose targets or X are being chosen (where the game allows it). */
    cancel: () => {
      const prompt = get().prompt
      if ((prompt?.kind === 'targets' || prompt?.kind === 'number') && prompt.cancelable) answer({ cancel: true })
    },
    setNumber: (number: number) => ui({ number }),
    setRemember: (remember: boolean) => ui({ remember }),
    setDivision: (division: Division) => ui({ division }),
    yes: (yes: boolean, remember = get().ui.remember) => {
      const { prompt, view, remembered } = get()
      if (remember && prompt?.kind === 'yesno' && view) {
        const next = [...remembered.filter((x) => x.text !== prompt.text), { text: prompt.text, yes }]
        set({ remembered: next })
        saveRemembered(view.matchId, next)
      }
      answer({ yes })
    },
    /** Forgets a remembered answer: the question is asked again next time. */
    forget: (text: string) => {
      const next = get().remembered.filter((x) => x.text !== text)
      set({ remembered: next })
      const matchId = get().view?.matchId
      if (matchId) saveRemembered(matchId, next)
    },
    chooseIndex: (index: number) => answer({ index }),
    chooseName: (text: string) => answer({ index: 0, text }),

    toggleStop: (step: Step, mine: boolean) => {
      const stops = get().stops
      if (!stops) return
      const key = mine ? 'myTurn' : 'theirTurn'
      const next = { ...stops, [key]: stops[key].includes(step) ? stops[key].filter((x) => x !== step) : [...stops[key], step] }
      set({ stops: next })
      saveStops(next)
      void act(() => transport.setStops(next))
    },
    setStopOptions: (patch: Partial<StopSettings>) => {
      const stops = get().stops
      if (!stops) return
      const next = { ...stops, ...patch }
      set({ stops: next })
      saveStops(next)
      void act(() => transport.setStops(next))
    },
    setRevealAll: (on: boolean) => act(() => transport.setRevealAll(on)),
    concede: () => act(() => transport.concede()),
  }
  return { store, actions }
}

export type DuelStore = ReturnType<typeof createDuelStore>

export const DuelContext = createContext<DuelStore | null>(null)

export function useDuel<T>(selector: (state: DuelState) => T): T {
  const duel = useContext(DuelContext)
  if (!duel) throw new Error('useDuel outside a duel')
  return useStore(duel.store as StoreApi<DuelState>, selector)
}

export function useDuelActions() {
  const duel = useContext(DuelContext)
  if (!duel) throw new Error('useDuelActions outside a duel')
  return duel.actions
}

export const sameTarget = (a: TargetView, b: TargetView) =>
  (a.object ?? null) === (b.object ?? null) && (a.player ?? null) === (b.player ?? null) && (a.ability ?? null) === (b.ability ?? null)

/** Whether the viewer may still attack this turn: their first main phase or the beginning of combat, with a creature that looks able to. */
export function canAttackFrom(view: SeatView) {
  return view.activePlayer === view.viewer && (view.step === 'Main1' || view.step === 'BeginCombat')
    && view.objects.some((o) => o.zone === 'Battlefield' && o.controller === view.viewer && !!o.types?.includes('Creature') && !o.tapped && !o.sick && !o.phasedOut)
}

const STOPS = 'mtgduel.stops'
const MAT_BRIGHTNESS = 'mtgduel.matBrightness'
const ASSISTANT_OPEN = 'mtgduel.assistantOpen'
const PREFS = 'mtgduel.prefs'

/** Screen preferences: the largest a card on the battlefield is drawn (px; smaller where the rows wouldn't fit), whether "Attack with all" declares at once, and how fast it goes while a bot sits in for the player (a notch of AUTO_PAUSES). */
export interface Prefs { cardSize: number; attackAllAtOnce: boolean; autoSpeed: number }
export const DEFAULT_PREFS: Prefs = { cardSize: 170, attackAllAtOnce: true, autoSpeed: USUAL_SPEED }

export type Redo = { kind: 'tap'; object: number; text: string } | { kind: 'rewind' }

function loadPrefs(): Prefs {
  try {
    return { ...DEFAULT_PREFS, ...JSON.parse(localStorage.getItem(PREFS) ?? '{}') }
  } catch {
    return DEFAULT_PREFS
  }
}

/** The playmats' overlay for a brightness: black over them below 100%, white above. */
export function matOverlay(percent: number) {
  return percent < 100 ? `rgba(0, 0, 0, ${((100 - percent) / 100) * 0.9})` : percent > 100 ? `rgba(255, 255, 255, ${((percent - 100) / 100) * 0.35})` : 'transparent'
}

function loadStops(): StopSettings | null {
  try {
    const saved = JSON.parse(localStorage.getItem(STOPS) ?? 'null')
    return saved && Array.isArray(saved.myTurn) && Array.isArray(saved.theirTurn) ? saved : null
  } catch {
    return null
  }
}

const REMEMBERED = 'mtgduel.remembered.'

function loadRemembered(matchId: string): Remembered[] {
  try {
    const saved = JSON.parse(localStorage.getItem(REMEMBERED + matchId) ?? '[]')
    return Array.isArray(saved) ? saved.filter((x) => typeof x?.text === 'string' && typeof x?.yes === 'boolean') : []
  } catch {
    return []
  }
}

function saveRemembered(matchId: string, remembered: Remembered[]) {
  if (remembered.length === 0) localStorage.removeItem(REMEMBERED + matchId)
  else localStorage.setItem(REMEMBERED + matchId, JSON.stringify(remembered))
}

function saveStops(stops: StopSettings) {
  localStorage.setItem(STOPS, JSON.stringify(stops))
}

/** New log lines after the old, by index (a reconnect resends the whole log). */
function mergeLog(old: LogLine[], lines: LogLine[]) {
  if (lines.length === 0) return old
  const last = old.length > 0 ? old[old.length - 1].index : -1
  if (lines[0].index <= last) {
    // A fresh game (indexes start again) or a resend: keep what's newer.
    const first = lines[0].index
    return first === 0 || first < (old[0]?.index ?? 0) ? lines : [...old.filter((x) => x.index < first), ...lines]
  }
  return [...old, ...lines]
}

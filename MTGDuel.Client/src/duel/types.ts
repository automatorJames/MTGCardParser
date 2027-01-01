// The duel protocol, mirroring MTGDuel.Server/Views/Dtos.cs and Play/*.cs (JSON camelCase). Ids are the engine's:
// an object's id, a player's id (their place in this game's turn order; `seat` is the match's fixed seat).

export type Step =
  | 'Untap' | 'Upkeep' | 'Draw' | 'Main1' | 'BeginCombat' | 'DeclareAttackers' | 'DeclareBlockers'
  | 'CombatDamage' | 'EndCombat' | 'Main2' | 'End' | 'Cleanup'

export const STEPS: { step: Step; label: string }[] = [
  { step: 'Untap', label: 'Untap' },
  { step: 'Upkeep', label: 'Upkeep' },
  { step: 'Draw', label: 'Draw' },
  { step: 'Main1', label: 'Main' },
  { step: 'BeginCombat', label: 'Begin Combat' },
  { step: 'DeclareAttackers', label: 'Attack' },
  { step: 'DeclareBlockers', label: 'Block' },
  { step: 'CombatDamage', label: 'Damage' },
  { step: 'EndCombat', label: 'End Combat' },
  { step: 'Main2', label: 'Main' },
  { step: 'End', label: 'End' },
  { step: 'Cleanup', label: 'Cleanup' },
]

/** A step's name in words: DeclareBlockers → "Declare Blockers", Main1 → "Main 1". */
export const stepInWords = (step?: string | null) => (step ?? '').replace(/([a-z])([A-Z0-9])/g, '$1 $2')

export interface ManaView { w: number; u: number; b: number; r: number; g: number; c: number }
export interface ClockView { remainingMs: number; running: boolean }

export interface PlayerView {
  id: number
  seat: number
  name: string
  life: number
  poison: number
  energy: number
  citysBlessing?: boolean
  monarch?: boolean
  initiative?: boolean
  counters?: Record<string, number> | null
  libraryCount: number
  hand: number[]
  graveyard: number[]
  exile: number[]
  libraryKnown: number[]
  pool: ManaView
  landsPlayedThisTurn: number
  lost: boolean
  clock: ClockView | null
  /** Cards in exile this player may play now. */
  mayPlay?: MayPlayView[] | null
  /** The companion they revealed before the game, while it is still outside it. */
  companion?: number | null
}

/** A card in exile its player may play now: the permanent whose permission it is (while on the battlefield), and until when ("This turn"; null: no end). */
export interface MayPlayView { card: number; source: number | null; until: string | null }

export interface ObjectView {
  id: number
  zone: 'Library' | 'Hand' | 'Battlefield' | 'Graveyard' | 'Stack' | 'Exile' | 'Command' | 'Outside'
  owner: number
  controller: number
  hidden: boolean
  name?: string
  cardName?: string
  /** The printing whose art the owner's deck shows ("m10:146"); absent for the default art. */
  printing?: string | null
  backFace?: boolean
  faceDown?: boolean
  token?: boolean
  manaCost?: string
  supertypes?: string[]
  types?: string[]
  subtypes?: string[]
  colors?: string[]
  keywords?: string[]
  power?: number | null
  toughness?: number | null
  basePower?: number | null
  baseToughness?: number | null
  loyalty?: number | null
  counters?: Record<string, number> | null
  damage?: number
  tapped?: boolean
  sick?: boolean
  attacking?: boolean
  blocking?: number[] | null
  /** What an attacking creature attacks: a player, or a planeswalker or battle. */
  attackTarget?: TargetView | null
  attachedTo?: number | null
  attachedToPlayer?: number | null
  phasedOut?: boolean
  skipped?: string[] | null
  /** The cards this permanent exiled until it leaves the battlefield, still in exile: shown under it. */
  holding?: number[] | null
  /** A Room on the battlefield: whether its first door, then its second, is unlocked. */
  doors?: boolean[] | null
  /** What it can't do now, or must ("Can't attack", "Can't be blocked"): marked on the card. */
  limits?: string[] | null
  /** A copy of another card: the name of the card it really is. */
  copier?: string | null
  /** How many abilities a token has. */
  tokenAbilities?: number | null
  /** It has lost all its abilities: its text is greyed out. */
  lostAbilities?: boolean
  /** The ability words on it whose condition holds now ("Delirium"). */
  active?: string[] | null
  /** What adds to its power and toughness besides its counters, each source apart. */
  buffs?: BuffView[] | null
  /** An emblem's ability as printed (it has no card to look up). */
  text?: string | null
  /** A rule of the house: an emblem that is for both players, and named as the card it is. */
  house?: boolean | null
}

/** Power and toughness something gives a creature: "turn" ends, "attached" comes of an aura or equipment on it, "static" stands as long as its source does. */
export interface BuffView { kind: 'turn' | 'attached' | 'static'; from?: string | null; power: number; toughness: number }

export interface TargetView { object?: number | null; player?: number | null; ability?: number | null }

export interface StackItemView {
  id: number
  controller: number
  kind: 'Spell' | 'Activated' | 'Triggered'
  source: number | null
  sourceName: string | null
  cardName: string | null
  text: string
  targets: TargetView[]
  x: number
}

export interface SeatView {
  matchId: string
  gameNumber: number
  viewer: number
  turn: number
  activePlayer: number
  step: Step
  priorityPlayer: number
  players: PlayerView[]
  objects: ObjectView[]
  stack: StackItemView[]
  over: boolean
  winner: number | null
  revealAll: boolean
  /** Fast mode: the bot's permanents that just came in without a pause on their casting, pointed out as they enter. */
  entered?: number[] | null
}

export interface ActionOption {
  index: number
  kind: 'pass' | 'land' | 'cast' | 'activate' | 'mana' | 'untap' | 'other'
  object: number | null
  text: string
  maxX: number
  free: boolean
  alternative: number
  back: boolean
  abilityIndex: number
  /** A two-halved card's half this casts or plays, and that half's mana cost. */
  face?: string | null
  cost?: string | null
  /** A half that can't be cast now: shown, never chosen. */
  disabled?: boolean
  /** A spell castable once a land from the hand is played: the index plays the land, then the screen casts the spell. */
  viaLand?: boolean
}

export interface BlockOption { blocker: number; attacker: number }

export type PromptKind = 'action' | 'targets' | 'mulligan' | 'bottom' | 'attackers' | 'blockers' | 'yesno' | 'choose' | 'number' | 'divide' | 'unknown'

/** A creature damage may be assigned to: the least that is lethal to it, and what is suggested for it. */
export interface DamageShare { object: number; lethal: number; suggested: number }

export interface PromptView {
  seq: number
  player: number
  kind: PromptKind
  text: string
  actions?: ActionOption[] | null
  candidates?: TargetView[] | null
  min: number
  max: number
  suggested?: number | null
  source?: number | null
  attackers?: number[] | null
  defenders?: TargetView[] | null
  blocks?: BlockOption[] | null
  choices?: string[] | null
  /** Targets or the X for a spell being cast or an ability being activated: the player may back out. */
  cancelable?: boolean
  /** "Name a nonland card": any card's name may be typed (answer.text); the choices are only the names seen. */
  anyName?: string | null
  /** A trigger ordering choice: each choice's source, to show the cards. */
  choiceObjects?: number[] | null
  /** "divide": the creatures the source's damage (max of it) is divided among. */
  shares?: DamageShare[] | null
  /** Triggers were put on the stack in the default order and haven't begun to resolve: the order may be changed. */
  reorder?: boolean
  /** In a larger game's duel: there is a step to take back. */
  undo?: boolean
  /** "blockers", asked again: why the blocks declared aren't allowed, and which they were. */
  warning?: string | null
  declared?: BlockOption[] | null
  /** "blockers": why the blocks not among blocks can't be (with no attacker: why that creature can block nothing). */
  refusals?: { blocker: number; attacker?: number | null; why: string }[] | null
}

export interface PromptAnswer {
  seq: number
  index?: number
  targets?: TargetView[]
  objects?: number[]
  blocks?: BlockOption[]
  yes?: boolean
  number?: number
  /** Back out of a cancelable targets or number prompt. */
  cancel?: boolean
  /** A card name typed for a prompt that takes any (anyName). */
  text?: string
  /** Attackers: for each of objects, the index in the prompt's defenders it attacks (-1: the player). */
  attackAt?: number[]
  /** "divide": the damage for each of the prompt's shares, in their order. */
  amounts?: number[]
  /** Ctrl was held: priority is kept over what this casts or activates. */
  hold?: boolean
}

export interface LogLine {
  index: number
  turn: number
  kind: string
  text: string
  objects?: number[] | null
  /** The step it happened in ("Main1", "DeclareBlockers"). */
  step?: string | null
  /** What the spell or ability it tells of targets. */
  targets?: TargetView[] | null
  /** The card names in its text. */
  cards?: string[] | null
}

export interface DeckEntry { name: string; count: number }

export interface SeatStatus {
  index: number
  name: string
  human: boolean
  bot: string | null
  deckId: string
  archetype: string
  main: DeckEntry[]
  sideboard: DeckEntry[]
  submitted: boolean
  /** The nonland cards of this seat's deck the other has seen in the match, each once; from the second game on. */
  seen?: string[] | null
}

export interface GameResult { gameNumber: number; winnerSeat: number | null; reason: string; turns: number; logPath: string }

export interface MatchStatus {
  id: string
  phase: 'starting' | 'playing' | 'sideboarding' | 'over' | 'error'
  gameNumber: number
  bestOf: number
  score: number[]
  seats: SeatStatus[]
  games: GameResult[]
  error: string | null
  /** Playtesting: the log keeps the whole state, and the screen offers bug reports. */
  debug?: boolean
  /** What a larger game offers at the table: one step back, bug reports, and a bot to sit in, which it does now or not. Null for a duel on its own. */
  aids?: { autoplay: boolean; /** How long (ms) each move is shown while a bot sits in; not there: as usual. */ pause?: number | null } | null
}

/** A bug report as the player writes it; `client` is what the screen knew (hovered card, selection, prompt). */
export interface BugReportInput { title: string; description: string; category: string; client: unknown }
export interface BugReportSaved { file: string; logCopy: string | null }

/**
 * One thing in the debug assistant's chat: what the player said, what the agent answered (Markdown), a tool it called
 * (tool, a few words of what for, and its result once back), an error, or a note from the server.
 */
export interface AssistantEntry {
  kind: 'person' | 'agent' | 'tool' | 'error' | 'note'
  text: string
  streaming?: boolean
  tool?: string | null
  result?: string | null
  failed?: boolean
}

/** The debug assistant's chat, as the server sends it whenever it changes. */
/** `playtest`: off, playing (the assistant plays this seat), or paused. `queued`: messages waiting for it to stop. */
export interface AssistantState { running: boolean; entries: AssistantEntry[]; costUsd: number; model: string; playtest?: 'off' | 'playing' | 'paused'; queued?: number; checkIns?: boolean }

export interface StopSettings {
  myTurn: Step[]
  theirTurn: Step[]
  autoPassOwnSpells: boolean
  skipWhenNothingToDo: boolean
  /**
   * Don't hold the screen on the bot's permanent spells that target nothing, and hold on its other spells and abilities
   * only {@link stackPauseMs} (where the player could respond, their prompt stops anyway).
   */
  noStackPauses?: boolean
  stackPauseMs?: number
  /** Only the steps marked on the phase bar stop, and what the player asks for with Ctrl. */
  fastMode?: boolean
}

export type PassMode = 'None' | 'UntilNextTurn' | 'PassTurn' | 'AttackWithAll' | 'UntilMyTurn'

/** A card's catalog entry (tools/sync_card_art.py's catalog.json), with `key`, its name there. */
export interface CardFace {
  name: string
  manaCost: string
  typeLine: string
  oracleText: string
  flavorText?: string | null
  power?: string | null
  toughness?: string | null
  loyalty?: string | null
  defense?: string | null
  colors: string[]
  artist?: string | null
  art?: string | null
  scan?: string | null
}

export interface CardEntry {
  key: string
  scryfallId: string
  set: string
  setName: string
  collectorNumber: string
  released: string
  rarity: string
  layout: string
  frame: string
  borderColor: string
  colors: string[]
  colorIdentity: string[]
  typeLine: string
  faces: CardFace[]
}

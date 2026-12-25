import type { ObjectView, SeatView } from '@duel/duel'

// What whoever sits across makes of the game. It goes by what lies open on the table, and by nothing else: of its own hand not even
// how many cards are in it, so that no face it pulls can tell the player anything.

export interface Side { life: number; /** What its creatures could strike for. */ power: number; /** Its permanents but for lands, by id, and how much each is thought of. */ board: Map<number, number> }
export interface Glimpse {
  game: number
  turn: number
  them: Side
  you: Side
  /** Whether it is the creature's turn, and whether the game waits for it. */
  turnIsTheirs: boolean
  awaited: boolean
  /** The last thing put on the stack that hasn't resolved. */
  top: { id: number; theirs: boolean; big: boolean } | null
  /** What the player attacks it with, in all, and it the player. */
  coming: number
  going: number
  over: boolean
  won: boolean | null
}

const value = (o: ObjectView) => (o.types?.includes('Creature') ? (o.power ?? 0) + (o.toughness ?? 0) + 1 : 3)
/** What a card costs to cast, all of it. */
export const cost = (mana: string | undefined): number => [...(mana ?? '').matchAll(/\{([^}]+)\}/g)].reduce((n, [, x]) => n + (/^\d+$/.test(x) ? Number(x) : x === 'X' ? 0 : 1), 0)

/** asked: whether something is being asked of the player just now, by which the game waits for them whoever has priority. */
export function glimpse(v: SeatView, asked = false): Glimpse {
  const you = v.players.find(p => p.id === v.viewer) ?? v.players[0], them = v.players.find(p => p !== you)!
  const down = v.objects.filter(o => o.zone === 'Battlefield' && !o.phasedOut)
  const side = (id: number, life: number): Side => {
    const own = down.filter(o => o.controller === id)
    return { life, power: own.reduce((n, o) => n + (o.types?.includes('Creature') ? Math.max(0, o.power ?? 0) : 0), 0), board: new Map(own.filter(o => !o.types?.includes('Land') || o.types.includes('Creature')).map(o => [o.id, value(o)])) }
  }
  const striking = (id: number) => down.filter(o => o.attacking && o.controller === id).reduce((n, o) => n + Math.max(0, o.power ?? 0), 0)
  const last = v.stack.at(-1), card = last && v.objects.find(o => o.id === last.source)
  return {
    game: v.gameNumber, turn: v.turn, them: side(them.id, them.life), you: side(you.id, you.life),
    turnIsTheirs: v.activePlayer === them.id, awaited: !v.over && !asked && v.priorityPlayer === them.id,
    top: last ? { id: last.id, theirs: last.controller === them.id, big: last.kind === 'Spell' && (cost(card?.manaCost) >= 5 || (card?.power ?? 0) >= 5) } : null,
    coming: striking(you.id), going: striking(them.id), over: v.over, won: v.over && v.winner != null ? v.winner === them.id : null,
  }
}

/** What has just happened, as far as it cares. much is how badly, from 0 to 1 and over. */
export type News = { what: 'hurt' | 'healed' | 'struck' | 'lost' | 'felled' | 'cast' | 'watch' | 'danger' | 'attack' | 'turn' | 'won' | 'beaten' | 'drawn'; much: number }

/** What is new between two looks at the table, the weightiest first. start is the life it began with. */
export function news(was: Glimpse, now: Glimpse, start: number): News[] {
  const all: News[] = []
  if (now.over && !was.over) return [{ what: now.won === null ? 'drawn' : now.won ? 'won' : 'beaten', much: 1 }]
  if (now.over) return all
  const gone = (a: Side, b: Side) => Math.max(0, ...[...a.board].filter(([id]) => !b.board.has(id)).map(([, n]) => n))
  const hurt = was.them.life - now.them.life, struck = was.you.life - now.you.life, lost = gone(was.them, now.them), felled = gone(was.you, now.you)
  if (hurt > 0) all.push({ what: 'hurt', much: hurt / Math.max(1, start) })
  if (struck > 0) all.push({ what: 'struck', much: struck / Math.max(1, was.you.life) })
  if (lost > 0) all.push({ what: 'lost', much: lost / 10 })
  if (felled > 0) all.push({ what: 'felled', much: felled / 10 })
  if (now.top && now.top.id !== was.top?.id) all.push({ what: now.top.theirs ? 'cast' : 'watch', much: now.top.big ? 1 : 0 })
  if (now.coming > was.coming) all.push({ what: 'danger', much: now.coming / Math.max(1, now.them.life) })
  if (now.going > was.going) all.push({ what: 'attack', much: now.going / Math.max(1, now.you.life) })
  if (hurt < 0) all.push({ what: 'healed', much: -hurt / Math.max(1, start) })
  if (now.turnIsTheirs && !was.turnIsTheirs) all.push({ what: 'turn', much: 0 })
  return all
}

/** How it holds itself while nothing happens. */
export type Bearing = 'easy' | 'proud' | 'worried' | 'beaten'
export function bearing(g: Glimpse, start: number, yours: number): Bearing {
  const { them, you } = g
  if (g.over) return g.won ? 'proud' : g.won === false ? 'beaten' : 'easy'
  if (them.life <= Math.max(2, start * 0.25) && you.life > them.life) return 'beaten'
  if (them.life <= start * 0.55 && you.life > them.life || you.power - them.power >= Math.max(4, them.life * 0.7)) return 'worried'
  if (you.life <= yours * 0.45 && them.life > you.life || them.power - you.power >= Math.max(5, you.life * 0.8)) return 'proud'
  return 'easy'
}

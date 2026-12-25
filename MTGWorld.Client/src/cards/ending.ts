import type { SeatView } from '@duel/duel'

/** How a duel ended, as one would tell it. foe begins with a capital, for it begins the sentence as often as not. */
export function how(won: boolean | null, foe: string, turns: number, view: Pick<SeatView, 'viewer' | 'players'> | null): string {
  const on = turns ? ` on turn ${turns}` : '', me = view?.players.find(p => p.id === view.viewer), them = view?.players.find(p => p.id !== view.viewer)
  if (won === null) return `You both went down${on}.`
  const loser = won ? them : me
  const why = !loser ? '' : loser.life <= 0 ? 'life' : (loser.poison ?? 0) >= 10 ? 'poison' : loser.libraryCount === 0 ? 'cards' : ''
  if (why === 'poison') return won ? `The poison got ${foe}${on}.` : `The poison got you${on}.`
  if (why) return won ? `${foe} ran out of ${why}${on}.` : `You ran out of ${why}${on}.`
  return won ? `${foe} had enough${on}.` : `It was over${on}.`
}

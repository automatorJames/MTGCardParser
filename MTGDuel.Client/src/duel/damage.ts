import type { DamageShare } from './types'

/**
 * How a creature's damage is divided among the creatures it fights, as the player sets it out: the prompt's shares (by
 * their place in it) in the order they're shown, and the damage for each share (by its place in the prompt).
 */
export interface Division { order: number[]; amounts: number[] }

const sum = (xs: number[]) => xs.reduce((n, x) => n + x, 0)

/** Lethal damage to each in the order before the next has any; what's left goes to the first that can't be killed (the last, if all can). */
export function fillInOrder(total: number, lethal: number[], order: number[]): number[] {
  const amounts = lethal.map(() => 0)
  let left = total
  order.forEach((share, i) => {
    amounts[share] = i === order.length - 1 ? left : Math.min(left, lethal[share])
    left -= amounts[share]
  })
  return amounts
}

/** The division as suggested, those it kills first: an order that comes to the same, wherever there is one. */
export function suggestedDivision(shares: DamageShare[]): Division {
  const kills = (i: number) => (shares[i].suggested >= shares[i].lethal ? 1 : 0)
  const order = shares.map((_, i) => i).sort((a, b) => kills(b) - kills(a) || shares[b].suggested - shares[a].suggested || a - b)
  return { order, amounts: shares.map((x) => x.suggested) }
}

/** The one at a place in the order moved to another, and the damage given out in the new order. */
export function moveTo(division: Division, shares: DamageShare[], total: number, from: number, to: number): Division {
  const at = Math.max(0, Math.min(division.order.length - 1, to))
  if (at === from) return division
  const order = [...division.order]
  order.splice(at, 0, ...order.splice(from, 1))
  return { order, amounts: fillInOrder(total, shares.map((x) => x.lethal), order) }
}

export const unassigned = (division: Division, total: number) => total - sum(division.amounts)

/** A point more or less for one share: never less than none, nor more than there is. */
export function adjust(division: Division, total: number, share: number, by: 1 | -1): Division {
  if (by > 0 ? unassigned(division, total) <= 0 : division.amounts[share] <= 0) return division
  return { ...division, amounts: division.amounts.map((n, i) => (i === share ? n + by : n)) }
}

/** Which of the places' middles is nearest a point: where a dragged card would go. */
export function nearest(places: { x: number; y: number }[], x: number, y: number): number {
  let best = 0
  places.forEach((p, i) => {
    if ((p.x - x) ** 2 + (p.y - y) ** 2 < (places[best].x - x) ** 2 + (places[best].y - y) ** 2) best = i
  })
  return best
}

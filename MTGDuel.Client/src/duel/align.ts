/** A card in a row: where it lies and how wide it is; with `wanted`, a blocker, and where it should lie to stand opposite its attacker. */
export interface Placed {
  left: number
  width: number
  wanted?: number
}

/**
 * Where each card of a row goes so blockers stand opposite their attackers and no card covers another: the blockers
 * first, as near as they can to where they're wanted, then the others where they already lie or in the free space nearest
 * to it. When the row is too full for that, all of them move up in the order they'd stand, still side by side.
 */
export function makeRoom(cards: Placed[], from: number, to: number, gap: number): number[] {
  const at = cards.map((c) => c.wanted ?? c.left)
  const blockers = cards.map((_, i) => i).filter((i) => cards[i].wanted !== undefined)
  if (blockers.length === 0) return at
  spread(blockers, cards, at, from, to, gap)
  const settled = [...blockers]
  // Those that can stay where they are do, so they aren't pushed off by one that has to move.
  const others = cards.map((_, i) => i).filter((i) => cards[i].wanted === undefined)
  const clear = (i: number, left: number) => settled.every((j) => left + cards[i].width + gap <= at[j] + 0.5 || at[j] + cards[j].width + gap <= left + 0.5)
  const moving = others.filter((i) => { if (!clear(i, at[i])) return true; settled.push(i); return false })
  for (const i of moving) {
    const spots = settled.flatMap((j) => [at[j] - gap - cards[i].width, at[j] + cards[j].width + gap])
      .filter((x) => x >= from - 0.5 && x + cards[i].width <= to + 0.5 && clear(i, x))
      .sort((a, b) => Math.abs(a - cards[i].left) - Math.abs(b - cards[i].left))
    if (spots.length === 0) {
      const all = cards.map((c) => c.wanted ?? c.left)
      spread(cards.map((_, k) => k), cards, all, from, to, gap)
      return all
    }
    at[i] = spots[0]
    settled.push(i)
  }
  return at
}

/** Moves these cards apart until none covers another, in the order of their middles, and keeps them within the row where they fit. */
function spread(which: number[], cards: Placed[], at: number[], from: number, to: number, gap: number) {
  const order = [...which].sort((a, b) => at[a] + cards[a].width / 2 - (at[b] + cards[b].width / 2) || a - b)
  let least = from
  for (const i of order) {
    at[i] = Math.max(at[i], least)
    least = at[i] + cards[i].width + gap
  }
  let most = to
  for (const i of [...order].reverse()) {
    at[i] = Math.min(at[i], most - cards[i].width)
    most = at[i] - gap
  }
}

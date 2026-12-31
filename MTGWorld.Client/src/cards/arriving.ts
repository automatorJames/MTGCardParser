import type { Copy } from './world.ts'

// What is said of a card that comes to the player out in the world, or goes: one plain sentence, and it names the card.

/** Something for the player to see arrive. line: what happened, where whoever hands it over knows better than the card itself does. */
export interface Coming { n: number; card: string; coins: number; copy?: number | null; line?: string; /** Whom it was with, where that is somebody the player has just met. */ at?: { x: number; y: number } | null; /** The chest it was in. */ chest?: string }

/** What happened, by how the copy came and from whom, as the game's server has it written on the copy. */
export function arrived(card: string, copy: Pick<Copy, 'how' | 'from'> | undefined): string {
  const from = copy?.from ?? '', cat = /^under (.+), who was lying on it$/.exec(from), broken = /^(.+), which had to be broken for it$/.exec(from)
  if (copy?.how === 'won') return `You won ${card}${from ? ` from ${from}` : ''}.`
  if (copy?.how !== 'found' || !from) return `You found ${card}.`
  if (cat) return `${cat[1]} was lying on a card: ${card}.`
  if (broken) return `You found ${card} in ${broken[1]}.`
  if (from === 'the bird itself, by way of a feather') return `You found ${card} under the feather.`
  if (from === 'a courier') return `The courier dropped ${card}.`
  if (from === 'a hole you dug yourself') return `You dug up ${card}.`
  if (from === 'the water, off a jetty') return `You fished ${card} out of the water.`
  if (from === 'a well, which insisted') return `The well gave you ${card}.`
  if (from === 'a ring of singing stones') return `You found ${card} under one of the singing stones.`
  if (from === 'the Society of Eighteen Sights') return `The Society of Eighteen Sights gives you ${card}.`
  if (from === 'the dark') return `You found ${card} in the dark.`
  return `You found ${card} in ${from}.`
}

/** What is left of the row once another chest gives up what was in it: nobody who opens several waits for the last one's cards to go by. */
export const aside = (all: Coming[], chest: string): Coming[] => (all.some(x => x.chest && x.chest !== chest) ? all.filter(x => !x.chest || x.chest === chest) : all)

/** Puts one more in the row. A card that somebody has more to say of, as that it had been wished for, is still shown only once. */
export function queue(row: Coming[], one: Coming): Coming[] {
  const all = one.chest ? aside(row, one.chest) : row
  const i = all.findIndex(x => x.card === one.card && !x.line !== !one.line)
  return i < 0 ? [...all, one] : all.map((x, k) => (k === i ? { ...x, line: x.line ?? one.line, coins: x.coins + one.coins } : x))
}

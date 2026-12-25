import { paintSwag, SWAG, type SwagKind } from '../../art/swag/index.ts'
import { temperOf } from '../../cards/copies/Temper.tsx'
import { things, urlOf } from '../../cards/copies/Worn.tsx'
import { load, save } from '../../cards/state.ts'
import { current, type Copy } from '../../cards/world.ts'
import { hash2 } from '../../world/rng.ts'

// What the player lays out when they sit down: a mat, what is on the backs of their cards, a box and a die. Which of what they
// have it is, the page keeps (state, under 'swag'); that they have it, the server says (parts.things).

export type Laid = Partial<Record<Exclude<SwagKind, 'sleeves'>, string>>
export const owns = (key: string): number => things().swag.find(s => s.key === key)?.count ?? 0
export const pictureOf = (kind: SwagKind, key: string): string => urlOf(`${kind}/${key}`, () => paintSwag(kind, key))
export const laid = (): Laid => { const all = load<Laid>('swag') ?? {}; return Object.fromEntries(Object.entries(all).filter(([, key]) => key && owns(key))) }
export const lay = (kind: keyof Laid, key: string | undefined) => save('swag', { ...load<Laid>('swag'), [kind]: key }, true)

/** The copies the carried deck is played with, by name, the best first, as the server picks them. */
export function carried(): Map<string, Copy[]> {
  const player = current(), deck = player?.decks.find(d => d.id === player.deckId), out = new Map<string, Copy[]>()
  for (const e of deck ? [...deck.main, ...deck.sideboard] : []) {
    const there = player!.cards.find(c => c.name === e.name)?.copies.filter(c => !c.stored && (c.wear < 50 || c.sleeve > 0)) ?? []
    out.set(e.name, there.slice(0, (out.get(e.name)?.length ?? 0) + e.count))
  }
  return out
}
/** The painted sleeve most of the deck is in, if it is in any. */
export function sleevesOn(): string | undefined {
  const n = new Map<number, number>()
  for (const c of [...carried().values()].flat()) n.set(c.sleeve, (n.get(c.sleeve) ?? 0) + 1)
  const kind = [...n].sort((a, b) => b[1] - a[1])[0]?.[0] ?? 0
  return kind > 3 ? SWAG.sleeves[kind - 4]?.key : undefined
}

/** What the player's side of the table is dressed with. A back is always seen: without one of their own it is the plain one. */
export function myDress() {
  const on = laid(), sleeve = sleevesOn()
  return { mat: on.mats && pictureOf('mats', on.mats), back: sleeve ? pictureOf('sleeves', sleeve) : on.backs ? pictureOf('backs', on.backs) : undefined, box: on.boxes && pictureOf('boxes', on.boxes), die: on.dice && pictureOf('dice', on.dice) }
}

/** What someone met on the road has with them: the same things for the same creature, and a mat only for whoever takes it seriously. */
export function theirDress(foe: string, strength = 2) {
  const seed = [...foe].reduce((n, c) => (n * 31 + c.charCodeAt(0)) | 0, 7), one = (kind: SwagKind, n: number, some = SWAG[kind]) => pictureOf(kind, some[Math.floor(hash2(seed, n) * some.length)].key)
  return { mat: strength >= 4 ? one('mats', 1, SWAG.mats.filter(m => m.from !== 'guardian')) : undefined, back: one('backs', 2, SWAG.backs.filter(m => m.from !== 'guardian')), box: strength >= 3 ? one('boxes', 3) : undefined, die: hash2(seed, 4) < 0.6 ? one('dice', 5) : undefined }
}
export { temperOf }

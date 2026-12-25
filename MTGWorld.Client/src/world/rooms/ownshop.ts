import type { Site } from '../area.ts'
import type { Sim } from '../sim.ts'
import { CASES } from '../ownshop/types.ts'
import { GUARDS } from '../ownshop/words.ts'
import { ownShopOf } from '../systems/ownshop.ts'
import { type Furniture, furnished } from './plan.ts'

// The shop of the player's own. What stands in it changes (render/insides/ownshop.ts); where it stands doesn't.

export const OWN = 'own shop', SIZE = [13, 10] as const
/** Behind the counter, where the player stands to serve; before it, where a customer does; and where the case is that somebody looks at first. */
export const BEHIND = { x0: 6.9, y0: 2, x1: 11.1, y1: 4 }, BEFORE = { x: 7.5, y: 5.6 }, DOOR = { x: 6.5, y: 8.5 }
export const caseAt = (n: number) => ({ x: 2.5 + n * 3, y: 2.6 })

const see = (tab: string) => (sim: Sim) => { sim.wants.push({ kind: 'open', screen: 'ownshop', with: { tab } }) }
const shop = (sim: Sim) => ownShopOf(sim).shop
const has = (guard: keyof typeof GUARDS) => (sim: Sim) => !!shop(sim)?.guards.includes(guard)
/** Says one of a few things, by whether the shop has something, in turn. */
const says = (when: (sim: Sim) => boolean, yes: string[], no: string[]) => (sim: Sim, s: Site) => { s.lines = when(sim) ? yes : no; const n = sim.told.get(s) ?? 0; sim.told.set(s, n + 1); sim.speech = { of: s, text: s.lines[n % s.lines.length], left: 1.8 + s.lines[n % s.lines.length].length * 0.055 } }
const guard = (key: keyof typeof GUARDS, yes: string[]) => { const there = has(key), talk = says(there, yes, []); return { lines: [], act: (sim: Sim, s: Site) => (there(sim) ? talk(sim, s) : see('looks')(sim)), prompt: (sim: Sim) => (there(sim) ? undefined : `Think about ${GUARDS[key].name.toLowerCase()}`) } }

const FURNITURE: Furniture[] = [
  { piece: 'own counter', at: [8.5, 4.5], on: [7, 4, 9, 4], use: {
    name: 'Your Counter', from: [9.1, 3.4], reach: 1.75, tall: 1.5, lines: [],
    act: sim => { if (ownShopOf(sim).waiting(sim)) sim.wants.push({ kind: 'open', screen: 'owncaller' }); else see('shelves')(sim) },
    prompt: sim => { const c = ownShopOf(sim).waiting(sim); return c ? `Serve ${c.creature ? `the ${c.creature}` : 'the customer'}` : 'See to the shop' },
  } },
  ...Array.from({ length: CASES }, (_, n): Furniture => ({
    piece: `own case ${n}`, at: [2.5 + n * 3, 1.35], on: [1 + n * 3, 1, 3 + n * 3, 1],
    use: { name: 'Shelf', from: [2.5 + n * 3, 2.5], reach: 1.6, tall: 2, lines: [], act: sim => see((shop(sim)?.cases ?? 1) > n ? 'shelves' : 'looks')(sim), prompt: sim => ((shop(sim)?.cases ?? 1) > n ? 'Arrange the shelves' : 'Think about another shelf') },
  })),
  { piece: 'own window', at: [11, 1.2], on: [10, 1, 11, 1], use: { name: 'The Window', from: [11, 2.5], reach: 1.5, tall: 2.2, ...guard('lock', ['A lock the size of a ham. The window has never felt so important.', 'It shuts now. It didn\u2019t like it, but it shuts.']) } },
  { piece: 'own norbert', at: [11.45, 4.45], on: [11, 4, 11, 4], use: { name: 'Norbert', from: [11.4, 3.4], reach: 1.5, tall: 2.1, lines: [
    'Norbert is a hat stand. He minds the shop while you are out.', 'You tell Norbert he is doing well. Norbert stands a little straighter, or always did.', 'Somebody has left a scarf on him. It suits him.', 'Best employee you\u2019ve ever had. Never late. Never anything.'] } },
  { piece: 'own basket', at: [1.5, 7.5], on: [1, 7, 1, 7], use: { name: 'A Basket', from: [2.6, 7.4], reach: 1.45, tall: 1.1, ...guard('dog', ['She lifts one ear, and lets you go.', 'She has half a trouser leg, and is keeping it.', 'You scratch her behind the good ear. The back leg goes by itself.']) } },
  { piece: 'own cushion', at: [11, 7.5], on: [10, 7, 11, 7], use: { name: 'A Large Cushion', from: [9.5, 7.2], reach: 1.9, tall: 1.5, ...guard('dragon', ['It snores. The price tags flutter.', 'It mutters in its sleep. It seems to be counting.', 'You do not poke it. You think about it, and you do not.']) } },
  { piece: 'own bin', at: [3, 5.1], on: [2, 5, 3, 5], use: { name: 'Bargain Bin', from: [2.9, 6.2], reach: 1.4, tall: 1.2, lines: ['\u201cEverything a coin.\u201d There are nine Forests and a glove.', 'Someone has been through it and put everything back in order. Alarming.', 'The glove is gone. So it goes.'] } },
]

export const ownShop = furnished({
  name: OWN, size: [...SIZE], furniture: FURNITURE,
  lamps: [{ x: 3.4, y: 3.2, up: 2.1 }, { x: 8.6, y: 3, up: 2.1 }, { x: 6.5, y: 7, up: 2.2, strong: 6 }],
  title: sim => shop(sim)?.name ?? 'Your Shop',
})

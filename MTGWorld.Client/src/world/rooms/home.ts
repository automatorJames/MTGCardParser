import type { Area } from '../area.ts'
import { familyOf } from '../first/family.ts'
import type { Sim } from '../sim.ts'
import { furnished, type Furniture } from './plan.ts'

// The one room of the player's parents (map/home.ts). It has everything a house has to have, and nothing else.

const it = (piece: string, at: [number, number], on: Furniture['on'], name: string, from: [number, number], reach: number, tall: number, lines: string[], more: Partial<NonNullable<Furniture['use']>> = {}): Furniture => ({ piece, at, on, use: { name, from, reach, tall, lines, ...more } })

/** Where the player stands as a new game begins, where their mother is always to be found, and where their father stops when he has come in. */
export const HOME_SPOTS = { player: { x: 3.4, y: 4.7 }, mother: { x: 3.1, y: 2.5 }, father: { x: 4.6, y: 4.6 } }

export const home = furnished({
  name: 'home', size: [9, 8], title: () => 'Home',
  furniture: [
    it('poor stove', [1.7, 1.4], [1, 1, 2, 1], 'Stove', [1.8, 2.7], 1.5, 1.6, ['It\u2019s only warm on one side.', 'Turnip soup. It was turnip soup yesterday, too.', 'There are three sticks left for tonight.']),
    it('poor bed', [6.9, 2.1], [6, 1, 7, 2], 'Your Parents\u2019 Bed', [5.6, 2.4], 1.8, 1.3, ['One leg is missing, so it stands on a brick.', 'It creaks when you only look at it.']),
    it('poor cot', [1.6, 4.9], [1, 4, 1, 5], 'Your Bed', [2.7, 4.9], 1.4, 1, [], { act: (sim: Sim) => { sim.wants.push({ kind: 'open', screen: 'ownbed' }) }, prompt: () => 'Go to bed' }),
    it('poor table', [5.4, 3.75], [5, 3, 6, 4], 'Table', [4.6, 5.3], 1.7, 1.2, ['It used to be a door. The handle is still on it.', 'Three plates, and no two of them match.']),
    it('leak', [7.4, 5.2], [7, 5, 7, 5], 'Bucket', [6.5, 5.5], 1.3, 0.9, ['Drip. The roof leaks just here. The bucket is nearly full.', 'Drip. Your father says he\u2019ll mend the roof on his day off. He hasn\u2019t got one.']),
    it('poor sacks', [7.4, 6.5], [7, 6, 7, 6], 'Sacks', [6.5, 6.4], 1.3, 1, ['Half a sack of turnips, and a sack that used to have turnips in it.']),
    { piece: 'poor line', at: [3.4, 1.7], on: [0, 0, 0, 0] },
  ],
  lamps: [{ x: 1.9, y: 2.3, up: 0.7, strong: 9, color: 0xff9a50, far: 6 }, { x: 5.9, y: 3.7, up: 1.5, strong: 7, color: 0xffc070, far: 6 }, { x: 4.5, y: 6.2, up: 1.8, strong: 3, far: 5 }],
  finish(_: Sim, room: Area) { room.seed = 3 },
  people: sim => familyOf(sim),
})

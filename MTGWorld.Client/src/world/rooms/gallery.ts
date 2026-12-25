import { isHung, PAINTINGS } from '../paintings/canvas.ts'
import { dive } from '../systems/paintings.ts'
import { lookAt } from '../sim/places.ts'
import { type Furniture, furnished } from './plan.ts'

const HANGS = [3.5, 8.5, 13.5]
export const furniture: Furniture[] = [
  ...PAINTINGS.map((p, i): Furniture => ({
    piece: 'painting', at: [HANGS[i], 1.04], on: [Math.floor(HANGS[i]), 0, Math.floor(HANGS[i]), 0],
    use: { name: p.card, from: [HANGS[i], 2], reach: 1.55, tall: 2.5, lines: [p.plate], act: dive, prompt: sim => (isHung(sim, p) ? 'Jump into the painting' : 'Lift the cloth') },
  })),
  { piece: 'bench', at: [6, 5.4], on: [5, 5, 6, 5], use: { name: 'Bench', verb: 'Sit on', from: [6, 6.4], reach: 1.4, tall: 0.9, lines: ['From here, all three look as if they were looking at you.', 'Somebody has scratched into it: IT GOES ALL THE WAY IN.'] } },
  { piece: 'bench', at: [11, 5.4], on: [10, 5, 11, 5], use: { name: 'Bench', verb: 'Sit on', from: [11, 6.4], reach: 1.4, tall: 0.9, lines: ['It is warm. Whoever sat here got up very suddenly.', 'A good bench. It has seen art.'] } },
  { piece: 'please', at: [6, 1.5], on: [6, 1, 6, 1], use: { name: 'Sign', verb: 'Read', from: [6, 2.4], reach: 1.1, tall: 1.5, lines: ['PLEASE DO NOT JUMP INTO THE PAINTINGS.', 'Under that, smaller: IF YOU MUST, TAKE A RUN AT IT.'] } },
  { piece: 'attendant', at: [15.4, 4.4], on: [15, 4, 15, 4], use: { name: 'Attendant\u2019s Chair', verb: 'Look at', from: [14.4, 4.6], reach: 1.4, tall: 1.5, lines: ['A coat, a cap, and a cup of tea, still warm. A note: BACK IN FIVE MINUTES. HAVE GONE IN AFTER SOMEONE.', 'The tea is not getting any colder. That\u2019ll be the one in the middle.'], act: lookAt } },
  { piece: 'fern', at: [1.6, 7.4], on: [1, 7, 1, 7] },
]

/** A room of pictures, in one town of each land, with an attendant who isn't in. */
export const gallery = furnished({
  name: 'gallery', size: [17, 9], furniture,
  lamps: [...HANGS.map(x => ({ x, y: 2.4, up: 2.3, color: 0xffe2b0, strong: 7, far: 5 })), { x: 8.5, y: 6, up: 2.8, strong: 8, far: 10 }],
  finish(sim, room) {
    room.sites.filter(s => s.piece === 'painting').forEach((s, i) => { s.which = i; if (!isHung(sim, PAINTINGS[i])) s.name = 'A Covered Painting' })
  },
  title: () => 'The Gallery',
})

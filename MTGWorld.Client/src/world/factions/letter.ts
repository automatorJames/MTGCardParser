import type { Sim } from '../sim.ts'
import { linksOf } from '../systems/links.ts'
import { inWords } from '../systems/territories.ts'
import { fill } from './words.ts'

// What a town in trouble writes: who it is, where, how long they can hold out, what it is worth to help, and what if nobody does.

const OPENINGS = [
  'The {foe} has sat down in front of our gate and won\u2019t be moved. We\u2019ve tried asking. We\u2019ve tried soup.',
  'It\u2019s about the {foe}. It came to our gate this morning with a deck and a folding chair. It says that if nobody beats it in a duel, the town is its own.',
  'Nobody can get to the bakery. The {foe} is in front of the gate and challenges everyone to a duel, and none of us is any good.',
]
const CLOSINGS = ['Please bring your deck. We\u2019ve only got one between us, and it\u2019s mostly lands.', 'We\u2019d go out ourselves, only it\u2019s raining. It will be raining tomorrow as well.', 'Please excuse the handwriting. The clerk is under the table.']
const POINTS = ['east', 'south-east', 'south', 'south-west', 'west', 'north-west', 'north', 'north-east']

/** Its key, which is the threat's; and the town, by its site. */
export interface TownLetter { key: string; town: string; at: { x: number; y: number }; region: number; lines: string[]; closing: string }

export function letterOf(sim: Sim): TownLetter | null {
  const { threat, towns } = linksOf(sim), town = threat && sim.world.sites.find(s => s.id === threat.town)
  if (!threat || !town || sim.beaten.has(threat.key)) return null
  const n = threat.town + threat.due, left = threat.due - sim.day, friend = towns.has(town.id), p = sim.trail[0]?.by ?? sim.player
  const way = POINTS[(Math.round(Math.atan2(town.y - p.y, town.x - p.x) / (Math.PI / 4)) + 8) % 8]
  return {
    key: threat.key, town: town.name, at: { x: town.x, y: town.y }, region: town.region, closing: CLOSINGS[n % CLOSINGS.length],
    lines: [
      OPENINGS[n % OPENINGS.length],
      `We\u2019re to the ${way} of you, and can hold out for ${left <= 1 ? 'one more day' : `${inWords(left)} days`}. Beat it in a duel, and it goes.`,
      friend ? 'You\u2019re a friend of ours, and that is worth a life to you in every duel on the road. If it stays, we\u2019ll have to be friends with it instead.' : 'Whoever helps us is a friend for good, and that is worth one more life in every duel on the road. If you can\u2019t come, we\u2019ll manage somehow, and nobody will be cross.',
    ].map(l => fill(l, { foe: threat.name })),
  }
}

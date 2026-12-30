import { between } from '../day.ts'
import type { SightsSystem } from '../systems/sights.ts'
import type { Doing } from './sights.ts'

/** How many pushes one after another the sundial puts up with. It forgets one in so many seconds. */
const PATIENCE = 3
export const FORGETS = 45

/** Leans on the hand of the sundial, and the day goes on by three hours. Whoever keeps at it is thrown off, and then it is midnight. */
export function leanOn(d: Doing) {
  const me = d.sim.system<SightsSystem>('sights')
  if (++me.hurry > PATIENCE) {
    me.hurry = 0
    d.noise('dialback')
    d.fly({ ...d.land(Math.PI / 2, 4.6), high: 2.6, long: 1.1 })
    d.say('You pushed the hand once too often. It swings back and throws you off, and out of spite it makes it midnight.', 'The sundial has had enough of being pushed. It pushes you, and it is suddenly the middle of the night.', 'The sundial throws you off, says something rude in Latin and puts out the sun.')
    d.later(1.2, () => { d.sim.time += between(d.sim.hour, 0) })
    return
  }
  d.noise('dial')
  d.sim.time += between(d.sim.hour, d.sim.hour + 3)
  if (me.hurry > PATIENCE - 1) d.say('The hand of the sundial has begun to push back. Perhaps you should stop.', 'The sundial hums. It doesn\u2019t sound happy with you.', 'The hand goes round, but slowly. It has had nearly enough of you.')
  else d.say('Three hours go by. The sun looks embarrassed.', 'It is suddenly three hours later. You have probably missed lunch.', 'Three hours go by at once. Somewhere, somebody\u2019s bread burns.')
}

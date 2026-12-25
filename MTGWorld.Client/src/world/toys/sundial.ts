import { DAY } from '../day.ts'
import type { SightsSystem } from '../systems/sights.ts'
import type { Doing } from './sights.ts'

/** How many pushes one after another the sundial puts up with. It forgets one in so many seconds. */
const PATIENCE = 3
export const FORGETS = 45

/** Leans on the hand of the sundial, and the day goes on by three hours. Whoever keeps at it is thrown off, and finds out where all that time has gone. */
export function leanOn(d: Doing) {
  const me = d.sim.system<SightsSystem>('sights')
  if (++me.hurry > PATIENCE) {
    me.hurry = 0
    d.noise('dialback')
    d.fly({ ...d.land(Math.PI / 2, 4.6), high: 2.6, long: 1.1 })
    d.say('The hand comes round the other way, and all of that time lands on you at once.', 'It was waiting for that. It has had time to practice.', 'The sundial says, in Latin, that it is not a door.')
    d.later(1.2, () => d.sim.wants.push({ kind: 'ask', ask: 'beard' }))
    return
  }
  d.noise('dial')
  d.sim.time += DAY / 8
  if (me.hurry > PATIENCE - 1) d.say('The hand has begun to push back.', 'The stone hums. It isn\u2019t a happy hum.', 'It goes round, but it looks at you first.')
  else d.say('Three hours go by. The sun looks embarrassed.', 'It is suddenly later. You have missed something, probably lunch.', 'The day goes round a notch. Somewhere, bread burns.')
}

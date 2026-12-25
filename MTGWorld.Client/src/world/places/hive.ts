import { descend } from '../dungeons/door.ts'
import { OPENS } from '../dungeons/hive.ts'
import { say } from '../sim/places.ts'
import type { Place } from './place.ts'

const SHUT = ['It hums. You hum back. It stops.', 'Something in there is counting to one, over and over.', 'There is a lid on it, and the lid is breathing. Another time.', 'You knock once. A thousand of them knock once.']

/** The way down into the hive (dungeons/hive.ts), under a lid that opens once Stronghold is out. */
export const hive: Place = {
  kind: 'hive', tall: 2.4,
  enter(sim, s) { if (sim.released >= OPENS) descend(sim, s); else { sim.happenAt('lid', s); say(sim, s, SHUT[Math.floor(sim.random() * SHUT.length)]) } },
  prompt: (sim, s) => (sim.released >= OPENS ? `Enter ${s.name.replace(/^The /, 'the ')}` : 'Knock on the lid'),
  mark: { small: 3.5, large: 4, fill: '#a8552e', square: true },
}

import { descend } from '../dungeons/door.ts'
import { OPENS } from '../dungeons/hive.ts'
import { say } from '../sim/places.ts'
import type { Place } from './place.ts'

const SHUT = ['A hill with a lid on it. Something inside hums. The lid won\u2019t open yet.', 'You can\u2019t get in. Something under the lid is counting to one, over and over.', 'The lid is shut tight, and it\u2019s breathing. Come back when more sets are out.', 'You knock once. A thousand of them knock once.']

/** The way down into the hive (dungeons/hive.ts), under a lid that opens once Stronghold is out. */
export const hive: Place = {
  kind: 'hive', tall: 2.4,
  enter(sim, s) { if (sim.released >= OPENS) descend(sim, s); else { sim.happenAt('lid', s); say(sim, s, SHUT[Math.floor(sim.random() * SHUT.length)]) } },
  prompt: (sim, s) => (sim.released >= OPENS ? `Enter ${s.name.replace(/^The /, 'the ')}` : 'Knock on the lid'),
  mark: { small: 3.5, large: 4, fill: '#a8552e', square: true },
}
